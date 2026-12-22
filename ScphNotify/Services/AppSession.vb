Imports System.Reflection

''' <summary>
''' สถานะกลางของโปรแกรม (แทน Module System_config / MySql_config ของเดิม)
''' </summary>
Public NotInheritable Class AppSession

    Private Sub New()
    End Sub

    Public Shared Property ComputerName As String = GetComputerName()
    Public Shared Property Repository As IHosRepository = New DemoHosRepository()
    Public Shared Property Monitor As PatientMonitor
    Public Shared Property Display As New DisplayPreferences()
    Public Shared Property LabYears As New List(Of Integer)
    Public Shared Property DmClinicCode As String = ""
    Public Shared Property HtClinicCode As String = ""

    ''' <summary>เกิดเมื่อเปลี่ยนฐานข้อมูล หรือบันทึกการตั้งค่าการแสดงผล</summary>
    Public Shared Event SettingsChanged As EventHandler

    Public Shared ReadOnly Property IsDemo As Boolean
        Get
            Return Repository IsNot Nothing AndAlso Repository.IsDemo
        End Get
    End Property

    Public Shared ReadOnly Property VersionText As String
        Get
            Dim v = Assembly.GetExecutingAssembly().GetName().Version
            Return $"v{v.Major}.{v.Minor}.{v.Build}"
        End Get
    End Property

    ''' <summary>ชื่อผู้พัฒนา (แสดงต่อท้ายเวอร์ชันบนหัวหน้าต่างและหน้าตั้งค่า)</summary>
    Public Const DeveloperText As String = "Developed by Komsan Asa"

    Private Shared _adminUser As HosUser

    ''' <summary>ผู้ดูแลระบบที่ล็อกอินอยู่ (Nothing = ยังไม่ได้ล็อกอิน)</summary>
    Public Shared Property AdminUser As HosUser
        Get
            Return _adminUser
        End Get
        Set(value As HosUser)
            _adminUser = value
            If value IsNot Nothing Then
                ' ล็อกอินสำเร็จ — เริ่มนับเวลาไม่ใช้งานใหม่ และลบเหตุผลการออกครั้งก่อน
                SignedOutByIdle = False
                AdminIdleTimer.NoteActivity()
            End If
        End Set
    End Property

    ''' <summary>ครั้งล่าสุดออกจากระบบเพราะหมดเวลาไม่ใช้งาน (ใช้บอกเหตุผลในหน้าตั้งค่า)</summary>
    Public Shared Property SignedOutByIdle As Boolean

    Public Shared ReadOnly Property IsAdminSignedIn As Boolean
        Get
            Return AdminUser IsNot Nothing AndAlso AdminUser.IsAdmin
        End Get
    End Property

    ''' <summary>ออกจากระบบผู้ดูแล (ซ่อนข้อมูลเซิร์ฟเวอร์อีกครั้ง)</summary>
    Public Shared Sub SignOutAdmin()
        SignOutAdmin(False)
    End Sub

    ''' <summary>ออกจากระบบผู้ดูแล พร้อมบอกว่าเป็นเพราะหมดเวลาไม่ใช้งานหรือไม่</summary>
    Public Shared Sub SignOutAdmin(becauseIdle As Boolean)
        If _adminUser Is Nothing Then Return
        _adminUser = Nothing
        SignedOutByIdle = becauseIdle
        RaiseEvent SettingsChanged(Nothing, EventArgs.Empty)
    End Sub

    ''' <summary>ข้อความหัวหน้าต่างแบบเดิม: [Connect server # db : name] — แสดงเฉพาะหลังล็อกอินผู้ดูแลระบบ</summary>
    Public Shared ReadOnly Property ConnectionTitle As String
        Get
            If IsDemo Then Return "[โหมดสาธิต]"
            If Not IsAdminSignedIn Then Return ""
            Dim db = AppConfig.Current.Database
            Return $"[Connect {db.Server} # db : {db.Database}]"
        End Get
    End Property

    ''' <summary>รายละเอียดการเชื่อมต่อสำหรับแถบด้านซ้าย — ซ่อนชื่อเซิร์ฟเวอร์ไว้จนกว่าจะล็อกอิน</summary>
    Public Shared ReadOnly Property ConnectionDetail As String
        Get
            If IsDemo OrElse IsAdminSignedIn Then Return Repository.Description
            Return "เชื่อมต่อฐานข้อมูลโรงพยาบาล"
        End Get
    End Property

    ''' <summary>ข้อความเวอร์ชัน + ผู้พัฒนา</summary>
    Public Shared ReadOnly Property VersionLine As String
        Get
            Dim built = BuildTimeText
            Return $"{VersionText}{If(built = "", "", $" ({built})")}  ·  {DeveloperText}"
        End Get
    End Property

    ''' <summary>
    ''' วันเวลาที่ build เวอร์ชันนี้ — ฝังไว้ตอน build ด้วย AssemblyMetadata "BuildTime" (ดู ScphNotify.vbproj)
    ''' ไม่มี (build แบบอื่น) = ใช้เวลาแก้ไขไฟล์ .dll ของโปรแกรมแทน
    ''' </summary>
    Public Shared ReadOnly Property BuildTime As Date?
        Get
            Try
                Dim asm = Assembly.GetExecutingAssembly()
                Dim meta = asm.GetCustomAttributes(Of AssemblyMetadataAttribute)().
                               FirstOrDefault(Function(a) a.Key = "BuildTime")
                Dim d As Date
                If meta IsNot Nothing AndAlso Date.TryParseExact(meta.Value, "yyyy-MM-ddTHH:mm:ss",
                        Globalization.CultureInfo.InvariantCulture, Globalization.DateTimeStyles.None, d) Then
                    ' เครื่องที่ build ตั้งปฏิทินไทย MSBuild ได้ปี พ.ศ. มา (เช่น 2569) — แปลงกลับเป็น ค.ศ. ก่อน ไม่งั้นบวก 543 ซ้ำเป็น 3112
                    If d.Year > 2400 Then d = d.AddYears(-543)
                    Return d
                End If
                If asm.Location <> "" Then Return IO.File.GetLastWriteTime(asm.Location)
            Catch
            End Try
            Return Nothing
        End Get
    End Property

    ''' <summary>เช่น "18 ธ.ค. 2569 15:53"</summary>
    Public Shared ReadOnly Property BuildTimeText As String
        Get
            Dim d = BuildTime
            Return If(d.HasValue, ThaiDate.MediumDate(d.Value) & " " & d.Value.ToString("HH:mm", Globalization.CultureInfo.InvariantCulture), "")
        End Get
    End Property

    Private Shared _icon As Icon

    Public Shared ReadOnly Property AppIcon As Icon
        Get
            If _icon Is Nothing Then
                Try
                    Using s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ScphNotify.ico")
                        If s IsNot Nothing Then _icon = New Icon(s)
                    End Using
                Catch
                End Try
                If _icon Is Nothing Then _icon = SystemIcons.Application
            End If
            Return _icon
        End Get
    End Property

    ''' <summary>
    ''' ชื่อเครื่องแบบเดียวกับที่ HOSxP บันทึกลง vn_lock.lock_computer / onlineuser.servername
    ''' = ชื่อ NetBIOS ของ Windows (ตัวพิมพ์ใหญ่ ยาวไม่เกิน 15 ตัว)
    ''' เดิมใช้ Dns.GetHostName() ซึ่งได้ชื่อเต็ม — เครื่องที่ชื่อยาวเกิน 15 ตัว (เช่น NB-Lenovo-Komsan → HOSxP เก็บเป็น NB-LENOVO-KOMSA)
    ''' จึงหาผู้ป่วยที่ล็อกไว้ไม่เจอ (แก้ 18 ธ.ค. 2569)
    ''' </summary>
    Private Shared Function GetComputerName() As String
        Dim name = Environment.MachineName
        If Not String.IsNullOrWhiteSpace(name) Then Return name
        Try
            Return Net.Dns.GetHostName()
        Catch
            Return ""
        End Try
    End Function

    Public Shared Sub Initialize(demo As Boolean)
        If demo Then
            Repository = New DemoHosRepository()
        Else
            Repository = New MySqlHosRepository(AppConfig.Current.Database)
        End If
        Monitor = New PatientMonitor(AppConfig.Current.RefreshSeconds)
    End Sub

    ''' <summary>ใช้หลังบันทึกค่าเชื่อมต่อฐานข้อมูลใหม่ (เดิมคือ NewCnnString)</summary>
    Public Shared Sub ReconnectDatabase()
        If Not IsDemo Then Repository = New MySqlHosRepository(AppConfig.Current.Database)
        Monitor?.Reset()
        RaiseEvent SettingsChanged(Nothing, EventArgs.Empty)
    End Sub

    Public Shared Sub NotifySettingsChanged()
        RaiseEvent SettingsChanged(Nothing, EventArgs.Empty)
    End Sub

    ''' <summary>ค่าที่โหลดครั้งเดียวต่อการเชื่อมต่อ: รหัสคลินิก DM/HT, ปีสำหรับ LAB, การตั้งค่าการแสดงผล</summary>
    Public Shared Async Function InitializeLookupsAsync() As Task
        Dim repo = Repository
        DmClinicCode = Await repo.GetClinicCodeAsync("dm_clinic_code")
        HtClinicCode = Await repo.GetClinicCodeAsync("ht_clinic_code")
        ' จับคู่รหัสของโรงพยาบาล (ไม่มีตาราง = ใช้ค่าเริ่มต้นทุกเรื่อง)
        Await CodeMappingService.LoadAsync()

        Try
            LabYears = Await repo.GetBuddhistYearsAsync()
        Catch
            LabYears = New List(Of Integer)
        End Try
        If LabYears.Count = 0 Then
            Dim y = Date.Today.Year + 543
            LabYears = Enumerable.Range(y - 9, 10).ToList()
        End If

        Await LoadDisplayPreferencesAsync()
    End Function

    Public Shared Async Function LoadDisplayPreferencesAsync() As Task
        Dim prefs As New DisplayPreferences()
        For Each key In DisplayPreferences.Keys
            Try
                Dim v = Await Repository.GetStorageValueAsync(ComputerName, DisplayPreferences.Section, key)
                prefs.SetValue(key, DisplayPreferences.ParseStored(v))
            Catch
                ' ไม่มีตาราง app_storage → ใช้ค่าเริ่มต้น (แสดงทั้งหมด)
            End Try
        Next
        Display = prefs
    End Function

    Public Shared Async Function SaveDisplayPreferencesAsync(prefs As DisplayPreferences) As Task
        For Each key In DisplayPreferences.Keys
            Await Repository.SaveStorageValueAsync(ComputerName, DisplayPreferences.Section, key, If(prefs.GetValue(key), "True", "False"))
        Next
        Display = prefs
        RaiseEvent SettingsChanged(Nothing, EventArgs.Empty)
    End Function

End Class
