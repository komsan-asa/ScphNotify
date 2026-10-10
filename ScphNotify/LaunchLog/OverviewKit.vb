Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Net
Imports System.Net.NetworkInformation
Imports System.Net.Sockets
Imports System.Runtime.InteropServices
Imports System.Runtime.Versioning
Imports System.Text
Imports System.Text.Encodings.Web
Imports System.Text.Json
Imports System.Text.Json.Serialization
Imports System.Threading
Imports System.Threading.Tasks

' ═══════════════════════════════════════════════════════════════════════════════════════════════
'  ชุดส่ง "ภาพรวมการทำงาน" เข้าตารางรวมของทุกระบบ (db_log_backup.autoupdate_launch_log)
'  — ตารางเดียวกับที่ LAB-Encode, SCPH-Connect-Notify และ eGFR-Monitor ส่ง และหน้า Automated-Testing ของ scph-app แสดง
'    (https://scph-app.moph.go.th/Automated-Testing)
'
'  ไฟล์นี้เหมือนกันทุกโปรแกรมในชุด (ต่างกันแค่ชื่อ namespace ราก) — แก้ที่หนึ่งแล้วคัดลอกไปทุกโปรแกรม
'  ไม่พึ่งชั้นฐานข้อมูลของโปรแกรม: ตัวเขียนจริงอยู่ที่ MySqlOverviewStore.vb (MySqlConnector) ซึ่งโปรแกรมส่งเข้ามาเป็น factory
'
'  หนึ่งแถวต่อหนึ่งเหตุการณ์ ด้วยคำของตารางนั้น:
'    start  เปิดโปรแกรม · check ทุกรอบการทำงาน (และหยุด/เริ่มใหม่ การตั้งค่าใช้ได้แล้ว) · stop ปิดโปรแกรม · error การตั้งค่าใช้ไม่ได้
'    status success / fail / skip · extra_json ขึ้นต้นด้วย entry_id เสมอ (กันแถวซ้ำตอนส่งซ้ำ) ตามด้วย session_id และยอดของรอบ
'
'  โปรแกรม "เขียนอย่างเดียว" — ไม่สร้างตารางรวม ไม่แก้โครงสร้าง ไม่แก้/ลบแถวของระบบใด
'  ต่อฐานข้อมูล log ไม่ได้ไม่กระทบงานหลัก: รายการเก็บไว้ในไฟล์ในเครื่อง (%LOCALAPPDATA%\<โปรแกรม>\runlog\overview-pending.jsonl)
'  แล้วส่งตามไปเมื่อต่อได้ (ลองใหม่ห่างขึ้นเรื่อย ๆ 30 วินาที → 10 นาที)
' ═══════════════════════════════════════════════════════════════════════════════════════════════
Namespace LaunchLog

#Region "  ล็อก  "

    ''' <summary>ล็อกของชุดนี้ — โปรแกรมตั้ง Sink ให้ชี้ไปที่ตัวล็อกของตัวเอง (level = "info" / "warn")</summary>
    Public NotInheritable Class OverviewLog
        Private Sub New()
        End Sub

        Public Shared Property Sink As Action(Of String, String) = Sub(level, message) System.Diagnostics.Debug.WriteLine("[overview:" & level & "] " & message)

        Public Shared Sub Info(message As String)
            Try
                Sink?.Invoke("info", message)
            Catch
            End Try
        End Sub

        Public Shared Sub Warn(message As String)
            Try
                Sink?.Invoke("warn", message)
            Catch
            End Try
        End Sub
    End Class

#End Region

#Region "  ค่าคงที่ของตาราง  "

    ''' <summary>คอลัมน์ event_type ของตารางรวม — ใช้คำของตารางนั้น ไม่เพิ่มคำใหม่</summary>
    Public NotInheritable Class OverviewEvent
        Private Sub New()
        End Sub
        Public Const Start As String = "start"
        Public Const Check As String = "check"
        Public Const [Stop] As String = "stop"
        Public Const [Error] As String = "error"

        Public Shared Function ThaiName(eventType As String) As String
            Select Case eventType
                Case Start : Return "เปิดโปรแกรม"
                Case Check : Return "รอบการทำงาน"
                Case [Stop] : Return "ปิดโปรแกรม"
                Case [Error] : Return "ข้อผิดพลาด"
                Case Else : Return If(eventType, "")
            End Select
        End Function
    End Class

    ''' <summary>คอลัมน์ status ของตารางรวม</summary>
    Public NotInheritable Class OverviewStatus
        Private Sub New()
        End Sub
        Public Const Success As String = "success"
        Public Const Fail As String = "fail"
        Public Const Skip As String = "skip"
    End Class

    ''' <summary>ค่า overview.mode: all = ทุกเหตุการณ์ · launch = เฉพาะเปิด/ปิดโปรแกรม ข้อผิดพลาด และรอบที่ล้มเหลว</summary>
    Public NotInheritable Class OverviewModeKind
        Private Sub New()
        End Sub
        Public Const All As String = "all"
        Public Const Launch As String = "launch"
    End Class

#End Region

#Region "  การตั้งค่า  "

    ''' <summary>
    ''' การตั้งค่าการส่งภาพรวม — บันทึกในไฟล์ตั้งค่าของโปรแกรม (JSON หรือ XML ก็ได้ ทุกช่องเป็น property ธรรมดา)
    ''' รหัสผ่านเก็บแบบเข้ารหัสด้วย Windows DPAPI (ผูกกับบัญชี Windows ที่บันทึก) ไม่เก็บข้อความธรรมดา
    ''' ปิดไว้เป็นค่าเริ่มต้น — เปิดที่หน้าตั้งค่าหลังตั้งค่าการเชื่อมต่อแล้ว
    ''' </summary>
    Public Class OverviewConfig

        Public Const DefaultDatabase As String = "db_log_backup"
        Public Const DefaultTable As String = "autoupdate_launch_log"

        <JsonPropertyName("enabled")>
        Public Property Enabled As Boolean = False

        <JsonPropertyName("mode")>
        Public Property Mode As String = OverviewModeKind.All

        ''' <summary>เครื่องแม่ข่ายฐานข้อมูลที่เก็บ log (ว่าง = ยังไม่ได้ตั้งค่า)</summary>
        <JsonPropertyName("server")>
        Public Property Server As String = ""

        <JsonPropertyName("port")>
        Public Property Port As Integer = 3306

        <JsonPropertyName("database")>
        Public Property Database As String = DefaultDatabase

        <JsonPropertyName("user")>
        Public Property User As String = ""

        ''' <summary>รหัสผ่านที่เข้ารหัสด้วย DPAPI (ฐาน 64) — ใช้ OverviewSecrets.Unprotect ถอด</summary>
        <JsonPropertyName("passwordProtected")>
        Public Property PasswordProtected As String = ""

        <JsonPropertyName("connectTimeoutSeconds")>
        Public Property ConnectTimeoutSeconds As Integer = 10

        ''' <summary>ตารางรวมของทุกระบบ (หรือ ฐานข้อมูล.ตาราง) — ต้องมีอยู่แล้ว โปรแกรมไม่สร้างเอง</summary>
        <JsonPropertyName("table")>
        Public Property Table As String = DefaultTable

        ''' <summary>ชื่อโปรแกรมในคอลัมน์ app_name — ว่าง = ใช้ชื่อที่โปรแกรมกำหนด (แก้ได้ในไฟล์ตั้งค่าเท่านั้น)</summary>
        <JsonPropertyName("appName")>
        Public Property AppName As String = ""

        ''' <summary>รหัสสถานพยาบาล (คอลัมน์ hcode) — ว่าง = ไม่ใส่</summary>
        <JsonPropertyName("hcode")>
        Public Property Hcode As String = ""

        ''' <summary>หน่วยงาน/จุดบริการของเครื่องที่รันโปรแกรม (คอลัมน์ department) — ว่าง = ไม่ใส่</summary>
        <JsonPropertyName("department")>
        Public Property Department As String = ""

        ''' <summary>ตั้งค่าการเชื่อมต่อแล้ว (มีเครื่องแม่ข่ายและผู้ใช้)</summary>
        <JsonIgnore>
        <System.Xml.Serialization.XmlIgnore>
        Public ReadOnly Property IsConfigured As Boolean
            Get
                Return Not String.IsNullOrWhiteSpace(Server) AndAlso Not String.IsNullOrWhiteSpace(User)
            End Get
        End Property

        Public Sub Normalize()
            Server = If(Server, "").Trim()
            If Port <= 0 OrElse Port > 65535 Then Port = 3306
            Database = If(Database, "").Trim()
            If Database.Length = 0 Then Database = DefaultDatabase
            User = If(User, "").Trim()
            PasswordProtected = If(PasswordProtected, "").Trim()
            If ConnectTimeoutSeconds <= 0 Then ConnectTimeoutSeconds = 10
            Mode = If(Mode, "").Trim().ToLowerInvariant()
            If Mode <> OverviewModeKind.Launch Then Mode = OverviewModeKind.All
            Table = If(Table, "").Trim()
            If Table.Length = 0 Then Table = DefaultTable
            AppName = If(AppName, "").Trim()
            Hcode = If(Hcode, "").Trim()
            Department = If(Department, "").Trim()
        End Sub

        Public Function Clone() As OverviewConfig
            Return DirectCast(MemberwiseClone(), OverviewConfig)
        End Function

        ''' <summary>ค่าที่มีผลกับปลายทาง — เปลี่ยนเมื่อไรต้องสร้างตัวเขียนใหม่ (ไม่รวมรหัสผ่านตรง ๆ แต่รวมรูปเข้ารหัสของมัน)</summary>
        Public Function Signature() As String
            Return String.Join("|", Enabled.ToString(), Mode, Server, Port.ToString(CultureInfo.InvariantCulture), Database, User,
                               PasswordProtected, ConnectTimeoutSeconds.ToString(CultureInfo.InvariantCulture), Table, AppName, Hcode, Department)
        End Function

        ''' <summary>รหัสผ่านที่ถอดแล้ว (ว่าง = ไม่มี หรือถอดไม่ได้เพราะบันทึกด้วยบัญชี Windows อื่น)</summary>
        Public Function Password() As String
            Return OverviewSecrets.Unprotect(PasswordProtected)
        End Function

        Public Sub SetPassword(plain As String)
            PasswordProtected = OverviewSecrets.Protect(If(plain, ""))
        End Sub

        ''' <summary>ชื่อตารางถูกต้อง: a-z 0-9 _ และรูปแบบ ฐานข้อมูล.ตาราง</summary>
        Public Shared Function IsValidTableName(name As String) As Boolean
            Dim s = If(name, "").Trim()
            If s.Length = 0 OrElse s.Length > 130 Then Return False
            Dim parts = s.Split("."c)
            If parts.Length > 2 Then Return False
            ' ประกาศชนิดตัวแปรวนลูปให้ชัด — HpiPatient มี Db.P(name, value) ระดับโมดูล ถ้าเขียน For Each p ลอย ๆ VB จะไปจับฟังก์ชันนั้นแทน
            For Each part As String In parts
                If part.Length = 0 OrElse part.Length > 64 Then Return False
                For Each ch As Char In part
                    If Not (Char.IsLetterOrDigit(ch) OrElse ch = "_"c) OrElse AscW(ch) > 127 Then Return False
                Next
            Next
            Return True
        End Function

        ''' <summary>"192.168.1.20/db_log_backup · ตารางรวม autoupdate_launch_log" — ไม่มีชื่อผู้ใช้และรหัสผ่าน</summary>
        Public Function DescribeTarget() As String
            Dim s = If(String.IsNullOrWhiteSpace(Server), "(ยังไม่ได้ตั้งเครื่องแม่ข่าย)", Server.Trim())
            Dim p = If(Port <= 0 OrElse Port = 3306, "", ":" & Port.ToString(CultureInfo.InvariantCulture))
            Dim d = If(String.IsNullOrWhiteSpace(Database), DefaultDatabase, Database.Trim())
            Dim t = If(String.IsNullOrWhiteSpace(Table), DefaultTable, Table.Trim())
            Return s & p & "/" & d & " · ตารางรวม " & t
        End Function

    End Class

    ''' <summary>เข้ารหัสรหัสผ่านด้วย Windows DPAPI (ผูกกับบัญชี Windows ที่บันทึก) เรียก crypt32.dll ตรง ไม่ต้องใช้ NuGet</summary>
    Public NotInheritable Class OverviewSecrets
        Private Sub New()
        End Sub

        <StructLayout(LayoutKind.Sequential)>
        Private Structure DataBlob
            Public cbData As Integer
            Public pbData As IntPtr
        End Structure

        <DllImport("crypt32.dll", SetLastError:=True, CharSet:=CharSet.Unicode)>
        Private Shared Function CryptProtectData(ByRef pDataIn As DataBlob, szDataDescr As String, ByRef pOptionalEntropy As DataBlob,
                                                 pvReserved As IntPtr, pPromptStruct As IntPtr, dwFlags As Integer, ByRef pDataOut As DataBlob) As Boolean
        End Function

        <DllImport("crypt32.dll", SetLastError:=True, CharSet:=CharSet.Unicode)>
        Private Shared Function CryptUnprotectData(ByRef pDataIn As DataBlob, ppszDataDescr As IntPtr, ByRef pOptionalEntropy As DataBlob,
                                                   pvReserved As IntPtr, pPromptStruct As IntPtr, dwFlags As Integer, ByRef pDataOut As DataBlob) As Boolean
        End Function

        <DllImport("kernel32.dll")>
        Private Shared Function LocalFree(hMem As IntPtr) As IntPtr
        End Function

        Private Const CRYPTPROTECT_UI_FORBIDDEN As Integer = &H1
        Private Shared ReadOnly Entropy As Byte() = Encoding.ASCII.GetBytes("ScphOverview.v1")

        ''' <summary>ใช้แทน DPAPI เฉพาะในชุดทดสอบ (โปรแกรมจริงไม่ได้ตั้งค่านี้)</summary>
        Public Shared TestTransform As Func(Of Byte(), Boolean, Byte()) = Nothing

        Public Shared Function Protect(plainText As String) As String
            If String.IsNullOrEmpty(plainText) Then Return ""
            Dim data As Byte() = Encoding.UTF8.GetBytes(plainText)
            Try
                Return Convert.ToBase64String(Transform(data, True))
            Finally
                Array.Clear(data, 0, data.Length)
            End Try
        End Function

        ''' <summary>คืน "" ถ้าถอดรหัสไม่ได้ (เช่น เปิดด้วยบัญชี Windows อื่น)</summary>
        Public Shared Function Unprotect(protectedText As String) As String
            If String.IsNullOrEmpty(protectedText) Then Return ""
            Try
                Return Encoding.UTF8.GetString(Transform(Convert.FromBase64String(protectedText), False))
            Catch
                Return ""
            End Try
        End Function

        Private Shared Function Transform(data As Byte(), encrypt As Boolean) As Byte()
            If TestTransform IsNot Nothing Then Return TestTransform(data, encrypt)
            Dim input As New DataBlob With {.cbData = data.Length, .pbData = Marshal.AllocHGlobal(Math.Max(1, data.Length))}
            Dim extra As New DataBlob With {.cbData = Entropy.Length, .pbData = Marshal.AllocHGlobal(Entropy.Length)}
            Dim output As New DataBlob()
            Try
                Marshal.Copy(data, 0, input.pbData, data.Length)
                Marshal.Copy(Entropy, 0, extra.pbData, Entropy.Length)
                Dim ok As Boolean
                If encrypt Then
                    ok = CryptProtectData(input, "ScphOverview", extra, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, output)
                Else
                    ok = CryptUnprotectData(input, IntPtr.Zero, extra, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, output)
                End If
                If Not ok Then Throw New System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error())
                Dim result(output.cbData - 1) As Byte
                Marshal.Copy(output.pbData, result, 0, output.cbData)
                Return result
            Finally
                Marshal.Copy(New Byte(Math.Max(1, data.Length) - 1) {}, 0, input.pbData, Math.Max(1, data.Length))
                Marshal.FreeHGlobal(input.pbData)
                Marshal.FreeHGlobal(extra.pbData)
                If output.pbData <> IntPtr.Zero Then LocalFree(output.pbData)
            End Try
        End Function
    End Class

#End Region

#Region "  แถวของตารางรวม  "

    ''' <summary>
    ''' หนึ่งแถวในตารางรวมของทุกระบบ — หนึ่งเหตุการณ์
    ''' EntryId สร้างครั้งเดียวตอนเกิดเหตุการณ์ และอยู่ต้น extra_json เสมอ ส่งซ้ำกี่ครั้งก็เป็นแถวเดียว
    ''' ยอดของรอบเก็บเป็น Counters (ชื่อ → จำนวน) เพราะแต่ละโปรแกรมนับคนละอย่าง — ลง extra_json ตามชื่อที่โปรแกรมให้
    ''' </summary>
    Public Class OverviewEntry
        Public Property EntryId As String = Guid.NewGuid().ToString()
        Public Property SessionId As String = ""
        Public Property EventType As String = OverviewEvent.Check
        Public Property Status As String = OverviewStatus.Success
        ''' <summary>เหตุการณ์ของโปรแกรมที่ละเอียดกว่า event_type: start · round · pause · resume · config · stop · test</summary>
        Public Property Kind As String = ""
        Public Property RoundNo As Integer
        ''' <summary>timer = ถึงเวลาตามรอบ · manual = ผู้ใช้สั่งเอง · schedule = ตามเวลาที่ตั้ง (เหตุการณ์อื่น = ว่าง)</summary>
        Public Property RunBy As String = ""
        Public Property StartedAt As Date
        Public Property DurationMs As Integer
        Public Property Summary As String = ""
        Public Property ErrorMessage As String = ""
        Public Property Notes As String = ""
        Public Property Counters As Dictionary(Of String, Long) = New Dictionary(Of String, Long)(StringComparer.Ordinal)
        ''' <summary>ข้อมูลประกอบของโปรแกรม (ลง extra_json ทุกแถว) เช่น data_source, interval_seconds</summary>
        Public Property Details As Dictionary(Of String, String) = New Dictionary(Of String, String)(StringComparer.Ordinal)
        Public Property MachineName As String = ""
        Public Property WindowsUser As String = ""
        Public Property AppVersion As String = ""
    End Class

    ''' <summary>ข้อมูลที่ทุกแถวมีเหมือนกัน: เครื่อง ผู้ใช้ รุ่นโปรแกรม และข้อมูลประกอบของโปรแกรม</summary>
    Public NotInheritable Class OverviewContext
        Public Property SessionId As String = ""
        Public Property MachineName As String = ""
        Public Property WindowsUser As String = ""
        Public Property AppVersion As String = ""
        Public Property Details As Dictionary(Of String, String) = New Dictionary(Of String, String)(StringComparer.Ordinal)
    End Class

    ''' <summary>ผลของหนึ่งรอบการทำงานที่โปรแกรมส่งให้ตัวจด</summary>
    Public NotInheritable Class OverviewRound
        Public Property StartedAt As Date = Date.Now
        Public Property DurationMs As Integer
        ''' <summary>success / fail / skip</summary>
        Public Property Status As String = OverviewStatus.Success
        ''' <summary>สรุปบรรทัดเดียว เช่น "อ่าน 12 รายการ · แก้ 5"</summary>
        Public Property Summary As String = ""
        Public Property ErrorMessage As String = ""
        Public Property Notes As String = ""
        ''' <summary>timer · manual · schedule</summary>
        Public Property RunBy As String = OverviewBuilder.RunByTimer
        Public Property Counters As Dictionary(Of String, Long) = New Dictionary(Of String, Long)(StringComparer.Ordinal)

        Public Function Count(name As String, value As Long) As OverviewRound
            Counters(name) = value
            Return Me
        End Function
    End Class

    ''' <summary>สร้างแถวของตารางรวมจากเหตุการณ์ของโปรแกรม — คำนวณล้วน (ไม่แตะฐานข้อมูล)</summary>
    Public NotInheritable Class OverviewBuilder
        Private Sub New()
        End Sub

        Public Const KindStart As String = "start"
        Public Const KindRound As String = "round"
        Public Const KindPause As String = "pause"
        Public Const KindResume As String = "resume"
        Public Const KindConfig As String = "config"
        Public Const KindStop As String = "stop"
        Public Const KindTest As String = "test"

        Public Const RunByTimer As String = "timer"
        Public Const RunByManual As String = "manual"
        Public Const RunBySchedule As String = "schedule"

        ''' <summary>ค่าในคอลัมน์ source — เขียนตรงลงฐานข้อมูล (ไม่ผ่านเว็บ)</summary>
        Public Const SourceDb As String = "db"

        Private Shared ReadOnly JsonOpts As New JsonWriterOptions With {.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping}

        Public Shared Function NewEntry(eventType As String, kind As String, ctx As OverviewContext, at As Date) As OverviewEntry
            Dim c = If(ctx, New OverviewContext())
            Dim e As New OverviewEntry With {
                .EventType = eventType, .Kind = kind, .StartedAt = at,
                .SessionId = If(c.SessionId, ""), .MachineName = If(c.MachineName, ""),
                .WindowsUser = If(c.WindowsUser, ""), .AppVersion = If(c.AppVersion, "")
            }
            If c.Details IsNot Nothing Then
                For Each kv In c.Details
                    e.Details(kv.Key) = If(kv.Value, "")
                Next
            End If
            Return e
        End Function

        Public Shared Function ForRound(r As OverviewRound, ctx As OverviewContext, roundNo As Integer) As OverviewEntry
            Dim round = If(r, New OverviewRound())
            Dim e = NewEntry(OverviewEvent.Check, KindRound, ctx, If(round.StartedAt.Year < 2000, Date.Now, round.StartedAt))
            e.RoundNo = roundNo
            e.RunBy = If(String.IsNullOrWhiteSpace(round.RunBy), RunByTimer, round.RunBy)
            e.DurationMs = Math.Max(0, round.DurationMs)
            e.Status = If(round.Status = OverviewStatus.Fail OrElse round.Status = OverviewStatus.Skip, round.Status, OverviewStatus.Success)
            e.Summary = OneLine(round.Summary)
            e.ErrorMessage = OneLine(round.ErrorMessage)
            e.Notes = OneLine(round.Notes)
            If round.Counters IsNot Nothing Then
                For Each kv In round.Counters
                    e.Counters(kv.Key) = kv.Value
                Next
            End If
            Return e
        End Function

        ''' <summary>คอลัมน์ message: สรุปบรรทัดเดียว (รอบขึ้นต้นด้วยลำดับรอบ) ตามด้วยสาเหตุเมื่อไม่ปกติ</summary>
        Public Shared Function MessageOf(e As OverviewEntry) As String
            Dim text = OneLine(e.Summary)
            If e.Kind = KindRound Then
                Dim head = "รอบที่ " & e.RoundNo.ToString("#,0", CultureInfo.InvariantCulture) &
                           If(e.RunBy = RunByManual, " (ผู้ใช้สั่งเอง)", If(e.RunBy = RunBySchedule, " (ตามเวลาที่ตั้ง)", ""))
                text = If(text.Length = 0, head, head & " · " & text)
            End If
            Dim problem = OneLine(e.ErrorMessage)
            If problem.Length > 0 Then text = If(text.Length = 0, problem, text & " — " & problem)
            Return text
        End Function

        ''' <summary>คอลัมน์ duration_ms: เวลาที่ใช้ของรอบ (เหตุการณ์อื่นไม่มี = NULL)</summary>
        Public Shared Function DurationOf(e As OverviewEntry) As Integer?
            If e.Kind <> KindRound Then Return Nothing
            Return Math.Max(0, e.DurationMs)
        End Function

        ''' <summary>เหตุการณ์นี้ส่งเข้าตารางรวมไหม ตามค่า overview.mode</summary>
        Public Shared Function Accepts(e As OverviewEntry, mode As String) As Boolean
            If e Is Nothing Then Return False
            If e.Kind = KindTest Then Return False
            If String.Equals(If(mode, "").Trim(), OverviewModeKind.Launch, StringComparison.OrdinalIgnoreCase) Then
                Select Case e.Kind
                    Case KindStart, KindStop, KindConfig : Return True
                    Case KindRound : Return e.Status = OverviewStatus.Fail
                    Case Else : Return False
                End Select
            End If
            Return True
        End Function

        ''' <summary>คอลัมน์ extra_json — ขึ้นต้นด้วย entry_id เสมอ ตามด้วย session_id ชนิดเหตุการณ์ ผล ยอด และข้อมูลประกอบ</summary>
        Public Shared Function ExtraJson(e As OverviewEntry) As String
            Using ms As New MemoryStream()
                Using w As New Utf8JsonWriter(ms, JsonOpts)
                    w.WriteStartObject()
                    w.WriteString("entry_id", If(e.EntryId, ""))
                    w.WriteString("session_id", If(e.SessionId, ""))
                    w.WriteString("event", If(e.Kind, ""))
                    w.WriteString("status", If(e.Status, ""))
                    If e.Kind = KindRound Then
                        w.WriteNumber("round_no", e.RoundNo)
                        w.WriteString("run_by", If(e.RunBy, ""))
                    End If
                    If e.Kind = KindStop Then
                        w.WriteNumber("uptime_ms", Math.Max(0, e.DurationMs))
                        w.WriteNumber("rounds", e.RoundNo)
                    End If
                    If e.Counters IsNot Nothing Then
                        For Each kv In e.Counters
                            If kv.Key.Length > 0 Then w.WriteNumber(kv.Key, kv.Value)
                        Next
                    End If
                    If e.Details IsNot Nothing Then
                        For Each kv In e.Details
                            If kv.Key.Length > 0 Then w.WriteString(kv.Key, If(kv.Value, ""))
                        Next
                    End If
                    Dim notes = OneLine(e.Notes)
                    If notes.Length > 0 Then w.WriteString("notes", Cut(notes, 2000))
                    Dim problem = OneLine(e.ErrorMessage)
                    If problem.Length > 0 Then w.WriteString("error", Cut(problem, 2000))
                    w.WriteEndObject()
                End Using
                Return Encoding.UTF8.GetString(ms.ToArray())
            End Using
        End Function

        ''' <summary>extra_json ที่ไม่ยาวเกินคอลัมน์ — ยาวเกินเหลือเฉพาะส่วนหลัก (ยังเป็น JSON ที่ขึ้นต้นด้วย entry_id)</summary>
        Public Shared Function ExtraJson(e As OverviewEntry, maxLength As Integer) As String
            Dim full = ExtraJson(e)
            If maxLength <= 0 OrElse full.Length <= maxLength Then Return full
            Using ms As New MemoryStream()
                Using w As New Utf8JsonWriter(ms, JsonOpts)
                    w.WriteStartObject()
                    w.WriteString("entry_id", If(e.EntryId, ""))
                    w.WriteString("session_id", If(e.SessionId, ""))
                    w.WriteString("event", If(e.Kind, ""))
                    w.WriteString("status", If(e.Status, ""))
                    w.WriteBoolean("truncated", True)
                    w.WriteEndObject()
                End Using
                Dim small = Encoding.UTF8.GetString(ms.ToArray())
                Return If(small.Length <= maxLength, small, "")
            End Using
        End Function

        ''' <summary>อ่าน entry_id จากต้นข้อความของ extra_json (ว่าง = ไม่ใช่แถวที่โปรแกรมนี้เขียน)</summary>
        Public Shared Function EntryIdOf(extraJsonHead As String) As String
            Const marker As String = """entry_id"":"""
            Dim s = If(extraJsonHead, "")
            Dim i = s.IndexOf(marker, StringComparison.Ordinal)
            If i < 0 Then Return ""
            Dim start = i + marker.Length
            Dim finish = s.IndexOf(""""c, start)
            If finish <= start Then Return ""
            Return s.Substring(start, finish - start)
        End Function

        Public Shared Function StartedLateSummary(startedAt As Date, rounds As Integer) As String
            Return "เริ่มส่งภาพรวมเข้าตารางรวม · โปรแกรมเปิดอยู่ตั้งแต่ " & ThaiStamp(startedAt) &
                   " · ทำงานไปแล้ว " & rounds.ToString("#,0", CultureInfo.InvariantCulture) & " รอบ"
        End Function

        ''' <summary>ชื่อของค่า overview.mode สำหรับแสดงบนหน้าจอ</summary>
        Public Shared Function ModeName(mode As String) As String
            If String.Equals(If(mode, "").Trim(), OverviewModeKind.Launch, StringComparison.OrdinalIgnoreCase) Then
                Return "เฉพาะเปิด/ปิดโปรแกรม และข้อผิดพลาด"
            End If
            Return "ทุกเหตุการณ์ (เปิด/ปิดโปรแกรม · ทุกรอบ · หยุด/เริ่มใหม่)"
        End Function

        Private Shared ReadOnly ThaiMonths As String() = {"ม.ค.", "ก.พ.", "มี.ค.", "เม.ย.", "พ.ค.", "มิ.ย.", "ก.ค.", "ส.ค.", "ก.ย.", "ต.ค.", "พ.ย.", "ธ.ค."}

        ''' <summary>วันเวลาแบบไทยสั้น เช่น "9 ต.ค. 2569 08:30 น."</summary>
        Public Shared Function ThaiStamp(d As Date) As String
            Return d.Day.ToString(CultureInfo.InvariantCulture) & " " & ThaiMonths(d.Month - 1) & " " & (d.Year + 543).ToString(CultureInfo.InvariantCulture) &
                   " " & d.ToString("HH:mm", CultureInfo.InvariantCulture) & " น."
        End Function

        ''' <summary>ช่วงเวลาแบบอ่านง่าย เช่น "2 ชั่วโมง 5 นาที" หรือ "40 วินาที"</summary>
        Public Shared Function DurationText(span As TimeSpan) As String
            If span < TimeSpan.Zero Then span = TimeSpan.Zero
            If span.TotalMinutes < 1 Then Return CInt(Math.Floor(span.TotalSeconds)) & " วินาที"
            Dim parts As New List(Of String)()
            If span.Days > 0 Then parts.Add(span.Days & " วัน")
            If span.Hours > 0 Then parts.Add(span.Hours & " ชั่วโมง")
            If span.Minutes > 0 Then parts.Add(span.Minutes & " นาที")
            Return String.Join(" ", parts)
        End Function

        ''' <summary>ข้อความหลายบรรทัดเป็นบรรทัดเดียว คั่นด้วย " · "</summary>
        Public Shared Function OneLine(text As String) As String
            If String.IsNullOrEmpty(text) Then Return ""
            Dim parts = text.Split({vbCrLf, vbLf, vbCr}, StringSplitOptions.RemoveEmptyEntries).
                             Select(Function(p) p.Trim()).Where(Function(p) p.Length > 0)
            Return String.Join(" · ", parts)
        End Function

        ''' <summary>ตัดข้อความให้ไม่เกินความยาวของคอลัมน์ — ไม่ตัดกลางอักขระคู่ ตัดแล้วลงท้ายด้วย "…"</summary>
        Public Shared Function Cut(text As String, maxLength As Integer) As String
            Dim s = If(text, "")
            If maxLength <= 0 Then Return ""
            If s.Length <= maxLength Then Return s
            Dim keep = maxLength - 1
            If keep > 0 AndAlso Char.IsHighSurrogate(s(keep - 1)) Then keep -= 1
            Return s.Substring(0, Math.Max(0, keep)) & "…"
        End Function
    End Class

#End Region

#Region "  ปลายทาง  "

    ''' <summary>ปลายทางของภาพรวม — ตัวจริงคือ MySqlOverviewStore · ชุดทดสอบใช้ตัวปลอมในหน่วยความจำ</summary>
    Public Interface IOverviewStore
        ''' <summary>ปลายทางสำหรับแสดงบนหน้าจอ (ไม่มีรหัสผ่าน)</summary>
        ReadOnly Property Target As String
        ''' <summary>ตรวจตาราง/คอลัมน์ก่อนเขียนครั้งแรก — โยน exception เมื่อใช้ไม่ได้</summary>
        Function EnsureReadyAsync(ct As CancellationToken) As Task
        ''' <summary>เขียนหลายแถว คืนจำนวนที่เพิ่มจริง (ส่งซ้ำแล้วข้าม = ไม่นับ) — โยน exception เมื่อเขียนไม่ได้ทั้งชุด</summary>
        Function WriteAsync(entries As IReadOnlyList(Of OverviewEntry), ct As CancellationToken) As Task(Of Integer)
    End Interface

#End Region

#Region "  ข้อมูลเครื่อง  "

    ''' <summary>
    ''' ข้อมูลเครื่องที่รันโปรแกรม (ip_address · mac_address · os_version · exe_path)
    ''' IP และ MAC เป็นของการ์ดเครือข่ายที่ใช้ต่อไปยังเครื่องแม่ข่ายฐานข้อมูล (หาด้วยการ "ต่อ" UDP ซึ่งไม่ส่งข้อมูลออกไปจริง)
    ''' หาไม่ได้ก็ใช้การ์ดตัวแรกที่ใช้งานอยู่และมีเกตเวย์ · หาไม่ได้เลยเป็นค่าว่าง ไม่ทำให้การบันทึกล้ม
    ''' </summary>
    Public NotInheritable Class MachineIdentity
        Public Property Ip As String = ""
        Public Property MacAddress As String = ""
        Public Property OsVersion As String = ""
        Public Property ExePath As String = ""

        Public Shared Function Detect(server As String) As MachineIdentity
            Dim id As New MachineIdentity With {.OsVersion = OsText(), .ExePath = ExeText()}
            Try
                Dim local = LocalAddressFor(server)
                Dim nic As NetworkInterface = Nothing
                If local IsNot Nothing AndAlso Not IPAddress.IsLoopback(local) Then nic = InterfaceOf(local)
                If nic Is Nothing Then
                    nic = PrimaryInterface()
                    local = If(nic Is Nothing, Nothing, Ipv4Of(nic))
                End If
                If local IsNot Nothing AndAlso Not IPAddress.IsLoopback(local) Then id.Ip = local.ToString()
                If nic IsNot Nothing Then id.MacAddress = FormatMac(nic.GetPhysicalAddress().GetAddressBytes())
            Catch ex As Exception
            End Try
            Return id
        End Function

        Public Shared Function LocalAddressFor(server As String) As IPAddress
            Dim host = If(server, "").Trim()
            If host.Length = 0 Then Return Nothing
            Try
                Dim target As IPAddress = Nothing
                If Not IPAddress.TryParse(host, target) Then
                    Dim found = Dns.GetHostAddresses(host)
                    target = If(found.FirstOrDefault(Function(a) a.AddressFamily = AddressFamily.InterNetwork), found.FirstOrDefault())
                End If
                If target Is Nothing Then Return Nothing
                Using s As New Socket(target.AddressFamily, SocketType.Dgram, ProtocolType.Udp)
                    s.Connect(New IPEndPoint(target, 3306))
                    Return DirectCast(s.LocalEndPoint, IPEndPoint).Address
                End Using
            Catch ex As Exception
                Return Nothing
            End Try
        End Function

        Private Shared Function InterfaceOf(address As IPAddress) As NetworkInterface
            For Each nic In NetworkInterface.GetAllNetworkInterfaces()
                Try
                    If nic.GetIPProperties().UnicastAddresses.Any(Function(u) u.Address.Equals(address)) Then Return nic
                Catch ex As NetworkInformationException
                End Try
            Next
            Return Nothing
        End Function

        Private Shared Function PrimaryInterface() As NetworkInterface
            Dim candidates = NetworkInterface.GetAllNetworkInterfaces().
                Where(Function(n) n.OperationalStatus = OperationalStatus.Up AndAlso
                                  n.NetworkInterfaceType <> NetworkInterfaceType.Loopback AndAlso
                                  n.NetworkInterfaceType <> NetworkInterfaceType.Tunnel AndAlso
                                  Ipv4Of(n) IsNot Nothing).ToList()
            Dim withGateway = candidates.FirstOrDefault(Function(n) HasGateway(n))
            Return If(withGateway, candidates.FirstOrDefault())
        End Function

        Private Shared Function HasGateway(nic As NetworkInterface) As Boolean
            Try
                Return nic.GetIPProperties().GatewayAddresses.Any(Function(g) g.Address IsNot Nothing AndAlso Not g.Address.Equals(IPAddress.Any))
            Catch ex As Exception
                Return False
            End Try
        End Function

        Private Shared Function Ipv4Of(nic As NetworkInterface) As IPAddress
            Try
                For Each u As UnicastIPAddressInformation In nic.GetIPProperties().UnicastAddresses
                    If u.Address.AddressFamily = AddressFamily.InterNetwork AndAlso Not IPAddress.IsLoopback(u.Address) Then Return u.Address
                Next
            Catch ex As Exception
            End Try
            Return Nothing
        End Function

        Public Shared Function FormatMac(bytes As Byte()) As String
            If bytes Is Nothing OrElse bytes.Length = 0 OrElse bytes.All(Function(b) b = 0) Then Return ""
            Return String.Join("-", bytes.Select(Function(b) b.ToString("X2", CultureInfo.InvariantCulture)))
        End Function

        Public Shared Function OsText() As String
            Try
                If OperatingSystem.IsWindows() Then
                    Dim text = WindowsProductText()
                    If text.Length > 0 Then Return text
                End If
            Catch ex As Exception
            End Try
            Return RuntimeInformation.OSDescription.Trim()
        End Function

        <SupportedOSPlatform("windows")>
        Private Shared Function WindowsProductText() As String
            Using key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey("SOFTWARE\Microsoft\Windows NT\CurrentVersion")
                If key Is Nothing Then Return ""
                Dim product = Convert.ToString(key.GetValue("ProductName", ""), CultureInfo.InvariantCulture).Trim()
                Dim display = Convert.ToString(key.GetValue("DisplayVersion", key.GetValue("ReleaseId", "")), CultureInfo.InvariantCulture).Trim()
                Dim build = Convert.ToString(key.GetValue("CurrentBuildNumber", ""), CultureInfo.InvariantCulture).Trim()
                Dim ubr = Convert.ToString(key.GetValue("UBR", ""), CultureInfo.InvariantCulture).Trim()
                If product.Length = 0 Then Return ""
                Dim buildNo As Integer
                If Integer.TryParse(build, buildNo) AndAlso buildNo >= 22000 AndAlso product.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase) Then
                    product = "Windows 11" & product.Substring("Windows 10".Length)
                End If
                Dim version = Environment.OSVersion.Version
                Dim number = version.Major & "." & version.Minor & "." & If(build.Length > 0, build, version.Build.ToString(CultureInfo.InvariantCulture)) &
                             If(ubr.Length > 0, "." & ubr, "")
                Return product & If(display.Length > 0, " " & display, "") & " (" & number & ")"
            End Using
        End Function

        Private Shared Function ExeText() As String
            Try
                Return If(Environment.ProcessPath, "")
            Catch ex As Exception
                Return ""
            End Try
        End Function
    End Class

#End Region

#Region "  ตัวเขียน (คิว + ไฟล์ค้างส่ง + เธรดเบื้องหลัง)  "

    ''' <summary>สถานะของตัวเขียน ณ ขณะหนึ่ง — ใช้แสดงบนหน้าตั้งค่า</summary>
    Public NotInheritable Class OverviewWriterStatus
        Public Property Enabled As Boolean
        Public Property Target As String = ""
        Public Property Problem As String = ""
        Public Property Pending As Integer
        Public Property Written As Integer
        Public Property Dropped As Integer
        Public Property LastSuccessAt As Date?
        Public Property LastErrorAt As Date?
        Public Property LastError As String = ""
        Public Property RetryAt As Date?

        Public ReadOnly Property HasProblem As Boolean
            Get
                Return Enabled AndAlso (Problem.Length > 0 OrElse LastError.Length > 0)
            End Get
        End Property
    End Class

    ''' <summary>
    ''' ตัวเขียนภาพรวมลงตารางรวม — ไม่ให้การบันทึกหน่วงหรือขัดงานหลักเด็ดขาด
    '''   • Add() คืนทันที: เข้าคิวในหน่วยความจำ + ต่อท้ายไฟล์ในเครื่อง แล้วปลุกเธรดเบื้องหลัง
    '''   • เธรดเบื้องหลังเขียนทีละไม่เกิน 50 แถว · ต่อฐานข้อมูลไม่ได้เก็บไว้ ลองใหม่ 30 วินาที → 10 นาที
    '''   • ค้างเกิน 10,000 รายการ ทิ้งรายการเก่าสุดก่อน
    ''' เรียก Add/Configure จากเธรดไหนก็ได้ · สถานะเปลี่ยนเมื่อไร Version เพิ่มขึ้น (หน้าจอคอยดูค่านี้)
    ''' </summary>
    Public NotInheritable Class OverviewWriter
        Implements IDisposable

        Public Const BatchSize As Integer = 50
        Public Const DefaultMaxPending As Integer = 10000

        Private Shared ReadOnly SpoolJson As New JsonSerializerOptions With {.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping}

        Private ReadOnly _gate As New Object()
        Private ReadOnly _pending As New List(Of OverviewEntry)()
        Private ReadOnly _spoolPath As String
        Private ReadOnly _maxPending As Integer
        Private ReadOnly _clock As Func(Of Date)
        Private ReadOnly _wake As New SemaphoreSlim(0, Integer.MaxValue)
        Private ReadOnly _stop As New CancellationTokenSource()

        Private _enabled As Boolean
        Private _store As IOverviewStore
        Private _problem As String = ""
        Private _storeReady As Boolean
        Private _spoolLoaded As Boolean
        Private _spoolProblemLogged As Boolean
        Private _overflowLogged As Boolean
        Private _worker As Task
        Private _retryAt As Date = Date.MinValue
        Private _failures As Integer
        Private _closing As Boolean
        Private _closeAttemptFailed As Boolean
        Private _disposed As Boolean
        Private _drained As TaskCompletionSource(Of Boolean)

        Private _written As Integer
        Private _dropped As Integer
        Private _lastSuccessAt As Date?
        Private _lastErrorAt As Date?
        Private _lastError As String = ""
        Private _loggedError As String = ""
        Private _version As Integer

        ''' <param name="spoolPath">ไฟล์เก็บรายการที่ยังไม่ได้เขียน — ว่าง = เก็บในหน่วยความจำอย่างเดียว (ชุดทดสอบ)</param>
        Public Sub New(spoolPath As String, Optional maxPending As Integer = DefaultMaxPending, Optional clock As Func(Of Date) = Nothing)
            _spoolPath = If(spoolPath, "").Trim()
            _maxPending = Math.Max(1, maxPending)
            _clock = If(clock, Function() Date.Now)
        End Sub

        ''' <summary>%LOCALAPPDATA%\&lt;dataFolderName&gt;\runlog\overview-pending.jsonl</summary>
        Public Shared Function DefaultSpoolPath(dataFolderName As String) As String
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), dataFolderName, "runlog", "overview-pending.jsonl")
        End Function

        Public ReadOnly Property SpoolPath As String
            Get
                Return _spoolPath
            End Get
        End Property

        Public Property Label As String = "ภาพรวมในตารางรวม"

        Public ReadOnly Property Version As Integer
            Get
                Return Volatile.Read(_version)
            End Get
        End Property

        Public Sub Configure(enabled As Boolean, store As IOverviewStore, Optional problem As String = "")
            Dim newStore = If(enabled, store, Nothing)
            Dim hasStore As Boolean
            SyncLock _gate
                If _disposed Then Return
                _enabled = enabled
                _problem = If(enabled AndAlso newStore Is Nothing, If(problem, ""), "")
                If Not ReferenceEquals(newStore, _store) Then
                    _store = newStore
                    _storeReady = False
                    _retryAt = Date.MinValue
                    _failures = 0
                    _lastError = ""
                    _loggedError = ""
                End If
                If enabled AndAlso Not _spoolLoaded Then LoadSpool()
                hasStore = _store IsNot Nothing
                Bump()
            End SyncLock
            If hasStore Then
                EnsureWorker()
                _wake.Release()
            End If
        End Sub

        Public Sub Add(entry As OverviewEntry)
            If entry Is Nothing Then Return
            Dim hasStore As Boolean
            SyncLock _gate
                If _disposed OrElse Not _enabled Then Return
                If Not _spoolLoaded Then LoadSpool()
                _pending.Add(entry)
                If TrimOverflow() Then
                    RewriteSpool()
                Else
                    AppendSpool(entry)
                End If
                hasStore = _store IsNot Nothing
                Bump()
            End SyncLock
            If hasStore Then
                EnsureWorker()
                _wake.Release()
            End If
        End Sub

        Public Sub RetryNow()
            Dim hasStore As Boolean
            SyncLock _gate
                If _disposed Then Return
                _retryAt = Date.MinValue
                _storeReady = False
                hasStore = _store IsNot Nothing
                Bump()
            End SyncLock
            If hasStore Then
                EnsureWorker()
                _wake.Release()
            End If
        End Sub

        Public Function Snapshot() As OverviewWriterStatus
            SyncLock _gate
                Return New OverviewWriterStatus With {
                    .Enabled = _enabled,
                    .Target = If(_store Is Nothing, "", _store.Target),
                    .Problem = _problem,
                    .Pending = _pending.Count,
                    .Written = _written,
                    .Dropped = _dropped,
                    .LastSuccessAt = _lastSuccessAt,
                    .LastErrorAt = _lastErrorAt,
                    .LastError = _lastError,
                    .RetryAt = If(_lastError.Length > 0 AndAlso _retryAt > Date.MinValue, _retryAt, CType(Nothing, Date?))
                }
            End SyncLock
        End Function

        Public Function PendingEntries() As List(Of OverviewEntry)
            SyncLock _gate
                Return New List(Of OverviewEntry)(_pending)
            End SyncLock
        End Function

        Private Sub Bump()
            _version += 1
        End Sub

        Private Function TrimOverflow() As Boolean
            Dim extra = _pending.Count - _maxPending
            If extra <= 0 Then
                _overflowLogged = False
                Return False
            End If
            _pending.RemoveRange(0, extra)
            _dropped += extra
            If Not _overflowLogged Then
                _overflowLogged = True
                OverviewLog.Warn(Label & "ค้างส่งเกิน " & _maxPending.ToString("#,0") & " รายการ — ทิ้งรายการเก่าสุด (ตรวจการเชื่อมต่อฐานข้อมูลที่เก็บ log ที่หน้าตั้งค่า)")
            End If
            Return True
        End Function

        Private Sub EnsureWorker()
            SyncLock _gate
                If _worker IsNot Nothing OrElse _disposed Then Return
                _worker = Task.Run(AddressOf RunAsync)
            End SyncLock
        End Sub

        Private Async Function RunAsync() As Task
            Dim token = _stop.Token
            While Not token.IsCancellationRequested
                Try
                    Await _wake.WaitAsync(NextWait(), token).ConfigureAwait(False)
                Catch ex As OperationCanceledException
                    Exit While
                End Try
                While _wake.Wait(0)
                End While
                Try
                    Await PumpAsync().ConfigureAwait(False)
                Catch ex As Exception
                    OverviewLog.Warn("ตัวเขียน" & Label & "ลงฐานข้อมูลผิดพลาด: " & ex.Message)
                End Try
            End While
        End Function

        Private Function NextWait() As TimeSpan
            SyncLock _gate
                If _store Is Nothing OrElse _pending.Count = 0 Then Return Timeout.InfiniteTimeSpan
                If ClosingAttemptDue() Then Return TimeSpan.Zero
                Dim wait = _retryAt - _clock()
                If wait <= TimeSpan.Zero Then Return TimeSpan.Zero
                Return If(wait > TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10), wait)
            End SyncLock
        End Function

        Public Shared Function RetryDelay(failures As Integer) As TimeSpan
            Select Case failures
                Case Is <= 1 : Return TimeSpan.FromSeconds(30)
                Case 2 : Return TimeSpan.FromMinutes(1)
                Case 3 : Return TimeSpan.FromMinutes(2)
                Case 4 : Return TimeSpan.FromMinutes(5)
                Case Else : Return TimeSpan.FromMinutes(10)
            End Select
        End Function

        Private Async Function PumpAsync() As Task(Of Boolean)
            Do
                Dim store As IOverviewStore
                Dim batch As List(Of OverviewEntry)
                Dim needReady As Boolean
                SyncLock _gate
                    store = _store
                    If _pending.Count = 0 Then
                        SignalDrained()
                        Return True
                    End If
                    If store Is Nothing Then
                        SignalDrained()
                        Return False
                    End If
                    If Not ClosingAttemptDue() AndAlso _clock() < _retryAt Then Return False
                    batch = _pending.GetRange(0, Math.Min(BatchSize, _pending.Count))
                    needReady = Not _storeReady
                End SyncLock

                Dim failure As Exception = Nothing
                Dim added = 0
                Try
                    If needReady Then Await store.EnsureReadyAsync(CancellationToken.None).ConfigureAwait(False)
                    added = Await store.WriteAsync(batch, CancellationToken.None).ConfigureAwait(False)
                Catch ex As Exception
                    failure = ex
                End Try

                Dim recovered = False
                Dim pendingNow As Integer
                Dim logError = False
                SyncLock _gate
                    If failure Is Nothing Then
                        If ReferenceEquals(store, _store) Then _storeReady = True
                        For Each e In batch
                            _pending.Remove(e)
                        Next
                        RewriteSpool()
                        recovered = _failures > 0
                        _written += Math.Max(0, added)
                        _lastSuccessAt = _clock()
                        _lastError = ""
                        _loggedError = ""
                        _failures = 0
                        _retryAt = Date.MinValue
                    Else
                        _failures += 1
                        _lastError = If(failure.Message, failure.GetType().Name)
                        _lastErrorAt = _clock()
                        _retryAt = _clock() + RetryDelay(_failures)
                        If ReferenceEquals(store, _store) Then _storeReady = False
                        logError = _lastError <> _loggedError
                        _loggedError = _lastError
                        If _closing Then _closeAttemptFailed = True
                        SignalDrained()
                    End If
                    pendingNow = _pending.Count
                    Bump()
                End SyncLock

                If failure IsNot Nothing Then
                    If logError Then
                        OverviewLog.Warn(Label & "ลงฐานข้อมูลไม่สำเร็จ (" & store.Target & "): " & failure.Message &
                                         " — เก็บไว้ในเครื่อง " & pendingNow.ToString("#,0") & " รายการ จะลองใหม่เป็นระยะ")
                    End If
                    Return False
                End If
                If recovered Then OverviewLog.Info(Label & "ลงฐานข้อมูลได้แล้ว (" & store.Target & ")")
            Loop
        End Function

        Private Function ClosingAttemptDue() As Boolean
            Return _closing AndAlso Not _closeAttemptFailed
        End Function

        Private Sub SignalDrained()
            Dim tcs = _drained
            If tcs IsNot Nothing Then tcs.TrySetResult(_pending.Count = 0)
        End Sub

        Private Sub LoadSpool()
            _spoolLoaded = True
            If _spoolPath.Length = 0 Then Return
            Try
                If Not File.Exists(_spoolPath) Then Return
                Dim known As New HashSet(Of String)(_pending.Select(Function(p) p.EntryId), StringComparer.Ordinal)
                Dim loaded As New List(Of OverviewEntry)()
                Dim broken = 0
                For Each line In File.ReadAllLines(_spoolPath, Encoding.UTF8)
                    If line.Trim().Length = 0 Then Continue For
                    Try
                        Dim e = JsonSerializer.Deserialize(Of OverviewEntry)(line, SpoolJson)
                        If e IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(e.EntryId) AndAlso known.Add(e.EntryId) Then loaded.Add(e)
                    Catch
                        broken += 1
                    End Try
                Next
                _pending.InsertRange(0, loaded)
                TrimOverflow()
                If loaded.Count > 0 Then
                    OverviewLog.Info("พบ" & Label & "ที่ยังไม่ได้ส่งเข้าฐานข้อมูล " & loaded.Count.ToString("#,0") & " รายการ (จากครั้งก่อน) — จะส่งตามไป")
                End If
                If broken > 0 Then OverviewLog.Warn("ข้ามบรรทัดที่อ่านไม่ได้ในไฟล์" & Label & "ที่ค้างส่ง " & broken & " บรรทัด")
                If broken > 0 OrElse _pending.Count <> loaded.Count Then RewriteSpool()
            Catch ex As Exception
                SpoolProblem("อ่าน", ex)
            End Try
        End Sub

        Private Sub AppendSpool(entry As OverviewEntry)
            If _spoolPath.Length = 0 Then Return
            Try
                Dim dir = Path.GetDirectoryName(_spoolPath)
                If Not String.IsNullOrEmpty(dir) Then Directory.CreateDirectory(dir)
                File.AppendAllText(_spoolPath, JsonSerializer.Serialize(entry, SpoolJson) & vbLf, New UTF8Encoding(False))
                _spoolProblemLogged = False
            Catch ex As Exception
                SpoolProblem("เขียน", ex)
            End Try
        End Sub

        Private Sub RewriteSpool()
            If _spoolPath.Length = 0 Then Return
            Try
                If _pending.Count = 0 Then
                    If File.Exists(_spoolPath) Then File.Delete(_spoolPath)
                    Return
                End If
                Dim dir = Path.GetDirectoryName(_spoolPath)
                If Not String.IsNullOrEmpty(dir) Then Directory.CreateDirectory(dir)
                Dim sb As New StringBuilder()
                For Each e In _pending
                    sb.Append(JsonSerializer.Serialize(e, SpoolJson)).Append(vbLf)
                Next
                Dim tmp = _spoolPath & ".tmp"
                File.WriteAllText(tmp, sb.ToString(), New UTF8Encoding(False))
                File.Move(tmp, _spoolPath, True)
                _spoolProblemLogged = False
            Catch ex As Exception
                SpoolProblem("เขียน", ex)
            End Try
        End Sub

        Private Sub SpoolProblem(action As String, ex As Exception)
            If _spoolProblemLogged Then Return
            _spoolProblemLogged = True
            OverviewLog.Warn(action & "ไฟล์" & Label & "ที่ค้างส่งไม่ได้ (" & _spoolPath & "): " & ex.Message &
                             " — รายการที่ค้างอยู่ในหน่วยความจำ ปิดโปรแกรมก่อนส่งได้จะหาย")
        End Sub

        ''' <summary>ปิดโปรแกรม: พยายามเขียนรายการที่ค้างให้หมดภายในเวลาที่กำหนด — ไม่ทันก็อยู่ในไฟล์ในเครื่อง · คืน True เมื่อไม่มีรายการค้าง</summary>
        Public Function Close(timeout As TimeSpan) As Boolean
            Dim waitFor As Task(Of Boolean) = Nothing
            SyncLock _gate
                If _disposed Then Return _pending.Count = 0
                _closing = True
                If _pending.Count > 0 AndAlso _store IsNot Nothing AndAlso timeout > TimeSpan.Zero Then
                    _drained = New TaskCompletionSource(Of Boolean)(TaskCreationOptions.RunContinuationsAsynchronously)
                    waitFor = _drained.Task
                End If
            End SyncLock
            If waitFor IsNot Nothing Then
                EnsureWorker()
                _wake.Release()
                Try
                    waitFor.Wait(timeout)
                Catch
                End Try
            End If
            Dim empty As Boolean
            SyncLock _gate
                _disposed = True
                empty = _pending.Count = 0
                Bump()
            End SyncLock
            _stop.Cancel()
            Return empty
        End Function

        Public Sub Dispose() Implements IDisposable.Dispose
            Close(TimeSpan.Zero)
        End Sub
    End Class

#End Region

#Region "  ตัวจด (เหตุการณ์ของการเปิดโปรแกรมหนึ่งครั้ง)  "

    ''' <summary>
    ''' จดเหตุการณ์ของการเปิดโปรแกรมหนึ่งครั้ง — โปรแกรมเรียกตามจังหวะจริง (เรียกจากเธรดหน้าจอ)
    '''   start  เปิดโปรแกรม · check ทุกรอบ / หยุดชั่วคราว (skip) / เริ่มใหม่ / การตั้งค่าใช้ได้แล้ว · error ตั้งค่าใช้ไม่ได้ · stop ปิดโปรแกรม
    ''' Details = ข้อมูลประกอบที่ลงทุกแถว (โปรแกรมตั้ง เช่น data_source, interval_seconds)
    ''' </summary>
    Public NotInheritable Class OverviewRecorder

        Private ReadOnly _writer As OverviewWriter
        Private ReadOnly _clock As Func(Of Date)
        Private ReadOnly _totals As New Dictionary(Of String, Long)(StringComparer.Ordinal)

        Private _enabled As Boolean
        Private _mode As String = OverviewModeKind.All
        Private _started As Boolean
        Private _startedAt As Date
        Private _rounds As Integer
        Private _configValid As Boolean = True

        Public Sub New(writer As OverviewWriter, Optional clock As Func(Of Date) = Nothing)
            If writer Is Nothing Then Throw New ArgumentNullException(NameOf(writer))
            _writer = writer
            _clock = If(clock, Function() Date.Now)
        End Sub

        Public ReadOnly Property SessionId As String = Guid.NewGuid().ToString()
        Public Property MachineName As String = Environment.MachineName
        Public Property WindowsUser As String = Environment.UserName
        Public Property AppVersion As String = ""

        ''' <summary>ข้อมูลประกอบที่ลง extra_json ทุกแถว — โปรแกรมตั้งค่าใหม่ได้ตลอด (เช่น เมื่อเปลี่ยนการตั้งค่า)</summary>
        Public ReadOnly Property Details As New Dictionary(Of String, String)(StringComparer.Ordinal)

        Public ReadOnly Property Writer As OverviewWriter
            Get
                Return _writer
            End Get
        End Property

        Public ReadOnly Property IsEnabled As Boolean
            Get
                Return _enabled
            End Get
        End Property

        Public ReadOnly Property IsStarted As Boolean
            Get
                Return _started
            End Get
        End Property

        Public ReadOnly Property StartedAt As Date
            Get
                Return _startedAt
            End Get
        End Property

        Public ReadOnly Property Rounds As Integer
            Get
                Return _rounds
            End Get
        End Property

        ''' <summary>
        ''' เปิด/ปิดการส่ง และปลายทาง — เปิดระหว่างที่โปรแกรมเปิดอยู่: ส่งแถว "เปิดโปรแกรม" หนึ่งแถว (บอกว่าเปิดอยู่ตั้งแต่เมื่อไร)
        ''' </summary>
        Public Sub Configure(enabled As Boolean, store As IOverviewStore, mode As String, Optional problem As String = "")
            Dim turnedOn = enabled AndAlso Not _enabled
            _enabled = enabled
            _mode = If(String.IsNullOrWhiteSpace(mode), OverviewModeKind.All, mode.Trim().ToLowerInvariant())
            _writer.Configure(enabled, store, problem)
            If turnedOn AndAlso _started Then
                Dim e = OverviewBuilder.NewEntry(OverviewEvent.Start, OverviewBuilder.KindStart, Context(), _clock())
                e.Summary = OverviewBuilder.StartedLateSummary(_startedAt, _rounds)
                _writer.Add(e)
            End If
        End Sub

        Public Function Context() As OverviewContext
            Dim ctx As New OverviewContext With {
                .SessionId = SessionId, .MachineName = If(MachineName, ""), .WindowsUser = If(WindowsUser, ""), .AppVersion = If(AppVersion, "")
            }
            For Each kv In Details
                ctx.Details(kv.Key) = kv.Value
            Next
            Return ctx
        End Function

        ''' <summary>เปิดโปรแกรม — summary เช่น "เปิดโปรแกรม · ฐานข้อมูล HOSxP · ทุก 2 นาที · เริ่มทำงานอัตโนมัติ"</summary>
        ''' <param name="buildError">การตั้งค่าใช้ไม่ได้ (ว่าง = ใช้ได้)</param>
        Public Sub ProgramStarted(summary As String, Optional buildError As String = "")
            _started = True
            _startedAt = _clock()
            _configValid = String.IsNullOrEmpty(buildError)
            Dim e = OverviewBuilder.NewEntry(OverviewEvent.Start, OverviewBuilder.KindStart, Context(), _startedAt)
            e.Summary = If(String.IsNullOrWhiteSpace(summary), "เปิดโปรแกรม", summary)
            If Not _configValid Then
                e.Status = OverviewStatus.Fail
                e.ErrorMessage = "การตั้งค่าไม่ถูกต้อง — ยังไม่ทำงานจนกว่าจะแก้: " & OverviewBuilder.OneLine(buildError)
            End If
            Write(e)
        End Sub

        ''' <summary>จบหนึ่งรอบการทำงาน</summary>
        Public Sub RoundFinished(round As OverviewRound)
            If round Is Nothing Then Return
            _rounds += 1
            If round.Counters IsNot Nothing Then
                For Each kv In round.Counters
                    Dim v As Long = 0
                    _totals.TryGetValue(kv.Key, v)
                    _totals(kv.Key) = v + kv.Value
                Next
            End If
            Write(OverviewBuilder.ForRound(round, Context(), _rounds))
        End Sub

        ''' <summary>เริ่มการทำงานอัตโนมัติ (ผู้ใช้กดเริ่ม) — ตารางรวมเห็นเป็น check/success</summary>
        Public Sub AutoStarted(summary As String)
            If Not _started Then Return
            Dim e = OverviewBuilder.NewEntry(OverviewEvent.Check, OverviewBuilder.KindResume, Context(), _clock())
            e.Summary = If(String.IsNullOrWhiteSpace(summary), "เริ่มการทำงานอัตโนมัติ", summary)
            Write(e)
        End Sub

        ''' <summary>ผู้ใช้หยุดการทำงานอัตโนมัติชั่วคราว — ตารางรวมเห็นเป็น check/skip</summary>
        Public Sub AutoPaused(summary As String)
            If Not _started Then Return
            Dim e = OverviewBuilder.NewEntry(OverviewEvent.Check, OverviewBuilder.KindPause, Context(), _clock())
            e.Status = OverviewStatus.Skip
            e.Summary = If(String.IsNullOrWhiteSpace(summary), "หยุดการทำงานอัตโนมัติชั่วคราว — ไม่มีรอบการทำงานจนกว่าจะกดเริ่มใหม่", summary)
            Write(e)
        End Sub

        ''' <summary>ใช้การตั้งค่าชุดใหม่แล้ว — จดเฉพาะตอนเปลี่ยนระหว่าง "ใช้ได้" กับ "ใช้ไม่ได้"</summary>
        Public Sub ConfigApplied(buildError As String, Optional summaryWhenValid As String = "")
            Dim valid = String.IsNullOrEmpty(buildError)
            If valid = _configValid Then Return
            _configValid = valid
            If Not _started Then Return
            Dim e As OverviewEntry
            If valid Then
                e = OverviewBuilder.NewEntry(OverviewEvent.Check, OverviewBuilder.KindConfig, Context(), _clock())
                e.Summary = "การตั้งค่าใช้ได้แล้ว — กลับมาทำงาน" & If(String.IsNullOrWhiteSpace(summaryWhenValid), "", " · " & summaryWhenValid)
            Else
                e = OverviewBuilder.NewEntry(OverviewEvent.Error, OverviewBuilder.KindConfig, Context(), _clock())
                e.Status = OverviewStatus.Fail
                e.Summary = "การตั้งค่าไม่ถูกต้อง — หยุดทำงานจนกว่าจะแก้"
                e.ErrorMessage = OverviewBuilder.OneLine(buildError)
            End If
            Write(e)
        End Sub

        ''' <summary>เหตุการณ์อื่นของโปรแกรม (check) เช่น "กลับมาทำงานต่อ" — status success/fail/skip</summary>
        Public Sub Note(summary As String, Optional status As String = OverviewStatus.Success, Optional errorMessage As String = "")
            If Not _started Then Return
            Dim e = OverviewBuilder.NewEntry(OverviewEvent.Check, OverviewBuilder.KindConfig, Context(), _clock())
            e.Status = If(status = OverviewStatus.Fail OrElse status = OverviewStatus.Skip, status, OverviewStatus.Success)
            e.Summary = If(summary, "")
            e.ErrorMessage = OverviewBuilder.OneLine(errorMessage)
            Write(e)
        End Sub

        ''' <summary>ปิดโปรแกรม — เปิดไว้นานเท่าไร ทำงานกี่รอบ ยอดรวมของทุกรอบ</summary>
        ''' <param name="midRound">ปิดระหว่างที่รอบการทำงานยังไม่จบ</param>
        ''' <param name="extraSummary">ข้อความเพิ่มท้ายสรุป (ว่างได้)</param>
        Public Sub ProgramStopping(midRound As Boolean, Optional extraSummary As String = "")
            If Not _started Then Return
            Dim now = _clock()
            Dim e = OverviewBuilder.NewEntry(OverviewEvent.Stop, OverviewBuilder.KindStop, Context(), now)
            Dim span = now - _startedAt
            e.DurationMs = CInt(Math.Min(Integer.MaxValue, Math.Max(0, span.TotalMilliseconds)))
            e.RoundNo = _rounds
            For Each kv In _totals
                e.Counters(kv.Key) = kv.Value
            Next
            Dim parts As New List(Of String) From {
                "ปิดโปรแกรม",
                "เปิดไว้ตั้งแต่ " & OverviewBuilder.ThaiStamp(_startedAt) & " (" & OverviewBuilder.DurationText(span) & ")",
                "ทำงาน " & _rounds.ToString("#,0", CultureInfo.InvariantCulture) & " รอบ"
            }
            If Not String.IsNullOrWhiteSpace(extraSummary) Then parts.Add(extraSummary.Trim())
            e.Summary = String.Join(" · ", parts)
            If midRound Then e.Notes = "ปิดระหว่างรอบการทำงาน — รอบนั้นหยุดกลางคัน"
            Write(e)
        End Sub

        ''' <summary>แถวทดสอบจากปุ่ม "ทดสอบ" บนหน้าตั้งค่า (เขียนแล้วยกเลิก ไม่ผ่านคิวของตัวเขียน)</summary>
        Public Function TestEntry() As OverviewEntry
            Dim e = OverviewBuilder.NewEntry(OverviewEvent.Check, OverviewBuilder.KindTest, Context(), _clock())
            e.Summary = "ทดสอบการส่งภาพรวมจากหน้าตั้งค่า"
            Return e
        End Function

        Private Sub Write(e As OverviewEntry)
            If _enabled AndAlso OverviewBuilder.Accepts(e, _mode) Then _writer.Add(e)
        End Sub

        ''' <summary>ปิดโปรแกรม: ให้ตัวเขียนเขียนที่ค้างให้หมดภายใน timeout — คืน True เมื่อไม่มีรายการค้าง</summary>
        Public Function CloseWriter(timeout As TimeSpan) As Boolean
            Dim work = Task.Run(Function() _writer.Close(timeout))
            Try
                If work.Wait(timeout + TimeSpan.FromSeconds(1)) Then Return work.Result
            Catch ex As AggregateException
            End Try
            Return False
        End Function
    End Class

#End Region

#Region "  บริการรวม (ตัวจด + ตัวเขียน + การตั้งค่า)  "

    ''' <summary>
    ''' ประตูเดียวที่โปรแกรมใช้: สร้างครั้งเดียวตอนเปิดโปรแกรม แล้ว
    '''   Apply(cfg) ทุกครั้งที่การตั้งค่าเปลี่ยน · Recorder.ProgramStarted/RoundFinished/… ตามจังหวะ · Close() ตอนปิดโปรแกรม
    ''' storeFactory = Function(cfg) MySqlOverviewStore.FromConfig(cfg, defaultAppName) (ชุดทดสอบส่งตัวปลอม)
    ''' </summary>
    Public NotInheritable Class OverviewService
        Implements IDisposable

        Private ReadOnly _recorder As OverviewRecorder
        Private ReadOnly _storeFactory As Func(Of OverviewConfig, IOverviewStore)
        Private ReadOnly _defaultAppName As String
        Private _signature As String = ""
        Private _config As OverviewConfig = New OverviewConfig()
        Private _version As Integer = -1
        Private _closed As Boolean

        ''' <summary>ปิดโปรแกรม: รอส่งภาพรวมที่ค้างเข้าตารางรวมไม่เกินเท่านี้</summary>
        Public Shared ReadOnly CloseWait As TimeSpan = TimeSpan.FromSeconds(3)

        ''' <param name="defaultAppName">ชื่อในคอลัมน์ app_name เมื่อไฟล์ตั้งค่าไม่ได้กำหนด</param>
        ''' <param name="dataFolderName">โฟลเดอร์ใน %LOCALAPPDATA% ที่เก็บไฟล์ค้างส่ง</param>
        Public Sub New(defaultAppName As String, appVersion As String, dataFolderName As String,
                       storeFactory As Func(Of OverviewConfig, IOverviewStore), Optional writer As OverviewWriter = Nothing)
            _defaultAppName = If(defaultAppName, "").Trim()
            _storeFactory = storeFactory
            _recorder = New OverviewRecorder(If(writer, New OverviewWriter(OverviewWriter.DefaultSpoolPath(dataFolderName))))
            _recorder.AppVersion = If(appVersion, "")
        End Sub

        Public ReadOnly Property Recorder As OverviewRecorder
            Get
                Return _recorder
            End Get
        End Property

        Public ReadOnly Property DefaultAppName As String
            Get
                Return _defaultAppName
            End Get
        End Property

        ''' <summary>การตั้งค่าที่ใช้อยู่ (สำเนาล่าสุดที่ส่งเข้ามาทาง Apply)</summary>
        Public ReadOnly Property Config As OverviewConfig
            Get
                Return _config
            End Get
        End Property

        ''' <summary>ชื่อ app_name ที่ใช้จริง (จากไฟล์ตั้งค่า หรือค่าของโปรแกรม)</summary>
        Public ReadOnly Property AppName As String
            Get
                Return If(String.IsNullOrWhiteSpace(_config.AppName), _defaultAppName, _config.AppName.Trim())
            End Get
        End Property

        ''' <summary>ใช้การตั้งค่า — สร้างปลายทางใหม่เฉพาะเมื่อค่าที่เกี่ยวข้องเปลี่ยน</summary>
        Public Sub Apply(cfg As OverviewConfig)
            If _closed Then Return
            Dim ov = If(cfg, New OverviewConfig())
            ov.Normalize()
            _config = ov.Clone()
            Dim sig = ov.Signature()
            If String.Equals(sig, _signature, StringComparison.Ordinal) Then Return
            _signature = sig
            If Not ov.Enabled Then
                _recorder.Configure(False, Nothing, ov.Mode)
                Return
            End If
            Dim store As IOverviewStore = Nothing
            Dim problem = ""
            Try
                If _storeFactory Is Nothing Then Throw New InvalidOperationException("ไม่มีตัวเขียนตารางรวม")
                store = _storeFactory(ov)
                OverviewLog.Info("ส่งภาพรวมเข้าตารางรวม: " & ov.DescribeTarget() & " (" & OverviewBuilder.ModeName(ov.Mode) & ", app_name = " & AppName & ")")
            Catch ex As Exception
                OverviewLog.Warn("ตั้งค่าการส่งภาพรวมเข้าตารางรวมไม่ได้: " & ex.Message)
                problem = ex.Message
            End Try
            _recorder.Configure(True, store, ov.Mode, problem)
        End Sub

        Public Function Status() As OverviewWriterStatus
            Return _recorder.Writer.Snapshot()
        End Function

        ''' <summary>เลขรุ่นของสถานะ — เพิ่มเมื่อสถานะเปลี่ยน (หน้าจอดูทุกวินาที); คืน True เมื่อเปลี่ยนจากครั้งก่อนที่ถาม</summary>
        Public Function StatusChanged() As Boolean
            Dim v = _recorder.Writer.Version
            If v = _version Then Return False
            _version = v
            Return True
        End Function

        Public Sub RetryNow()
            _recorder.Writer.RetryNow()
        End Sub

        ''' <summary>ปิดโปรแกรม: จดแถวปิดแล้วรอส่งที่ค้างสักครู่ (ไม่ทันก็อยู่ในไฟล์ในเครื่อง)</summary>
        Public Sub Close(Optional midRound As Boolean = False, Optional extraSummary As String = "")
            If _closed Then Return
            _closed = True
            Try
                _recorder.ProgramStopping(midRound, extraSummary)
                If Not _recorder.CloseWriter(CloseWait) AndAlso _recorder.IsEnabled Then
                    OverviewLog.Info("ปิดโปรแกรมก่อนส่งภาพรวมเข้าตารางรวมครบ — ที่เหลือเก็บไว้ในเครื่อง จะส่งตามไปเมื่อเปิดโปรแกรมครั้งหน้า")
                End If
            Catch ex As Exception
                OverviewLog.Warn("ปิดตัวส่งภาพรวมไม่สมบูรณ์: " & ex.Message)
            End Try
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            Close()
        End Sub
    End Class

#End Region

End Namespace
