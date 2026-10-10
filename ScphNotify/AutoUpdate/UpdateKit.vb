Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Net.Http
Imports System.Net.Http.Headers
Imports System.Runtime.InteropServices
Imports System.Security.Cryptography
Imports System.Security.Cryptography.X509Certificates
Imports System.Text
Imports System.Text.Json
Imports System.Text.Json.Nodes
Imports System.Text.Json.Serialization
Imports System.Threading
Imports System.Threading.Tasks

' ═══════════════════════════════════════════════════════════════════════════════════════════════
'  ชุดอัพเดทออนไลน์กลางของทุกโปรแกรม (AutoUpdate kit) — ต้นฉบับอยู่ที่ D:\VB Code 2026\_shared\AutoUpdate\UpdateKit.vb
'  แก้ต้นฉบับที่เดียวแล้วรัน sh sync.sh เพื่อคัดลอกเข้าทุกโปรแกรม (ห้ามแก้สำเนาในโปรเจกต์)
'
'  ทำอะไร
'    1. อ่าน version.json จาก https://scph-app.moph.go.th/update-online/<App>/ (ถอยไป Z:\update-online\<App>\ เมื่อออนไลน์ไม่ได้)
'    2. รุ่นใหม่กว่าที่รันอยู่ → ดาวน์โหลดตัวติดตั้งลง %LOCALAPPDATA%\<App>\update\ แล้วตรวจขนาด + SHA-256
'    3. ผู้ใช้กดติดตั้ง (หรือรุ่นบังคับ) → ตรวจ hash ซ้ำ + ลายเซ็นโค้ด (เมื่อตั้ง thumbprint) → สคริปต์ PowerShell รอโปรแกรมปิด
'       → รันตัวติดตั้งแบบเงียบ → เปิดโปรแกรมใหม่ด้วยอาร์กิวเมนต์เดิม → เปิดมาแล้วโปรแกรมอ่าน state.json รายงานผล
'
'  ความปลอดภัยที่ฝังไว้ในโค้ด (ไม่ใช่ตัวเลือก)
'    - รับเฉพาะ https:// (ไม่มีช่องปิดการตรวจใบรับรอง) · ไฟล์ติดตั้งต้องอยู่โฟลเดอร์เดียวกับ version.json · ชื่อไฟล์ต้องเป็น .exe ไม่มี path
'    - ไม่ถอยรุ่น (เลขรุ่นต้องสูงกว่าที่รันอยู่) · ขนาดสูงสุด 300 MB · อาร์กิวเมนต์ของตัวติดตั้งฝังในโค้ด ไม่รับจากเซิร์ฟเวอร์
'    - ไม่แตะฐานข้อมูล ไม่ใช้ API key — version.json เป็นไฟล์สาธารณะ ความปลอดภัยของข้อมูลอยู่ที่ login HOSxP ในโปรแกรม
'
'  โปรแกรมที่ใช้ต้องมี: System.Text.Json (อยู่ใน .NET แล้ว) · ไม่ต้องมี NuGet เพิ่ม · ไม่พึ่งคลาสอื่นของโปรแกรม
' ═══════════════════════════════════════════════════════════════════════════════════════════════

Namespace AutoUpdate

    ''' <summary>ส่วน "update" ใน appsettings.json — ค่าเริ่มต้นใช้งานได้เลยโดยไม่ต้องตั้งค่า (ไฟล์ตั้งค่าใต้ Program Files ผู้ใช้ทั่วไปแก้ไม่ได้)</summary>
    Public Class UpdateConfig

        Public Const DefaultBaseUrl As String = "https://scph-app.moph.go.th/update-online/"
        Public Const DefaultFallbackFolder As String = "Z:\update-online"
        Public Const DefaultCheckEveryMinutes As Integer = 240
        Public Const MinCheckEveryMinutes As Integer = 15
        Public Const MaxCheckEveryMinutes As Integer = 10080

        ''' <summary>ปิด = ไม่ติดต่อเซิร์ฟเวอร์เลย (ตรวจเองจากหน้าตั้งค่าได้)</summary>
        <JsonPropertyName("enabled")>
        Public Property Enabled As Boolean = True

        ''' <summary>โฟลเดอร์หลักบนเว็บ — ต่อด้วย &lt;App&gt;/version.json · ต้องเป็น https เท่านั้น</summary>
        <JsonPropertyName("baseUrl")>
        Public Property BaseUrl As String = DefaultBaseUrl

        ''' <summary>โฟลเดอร์สำรอง (SMB) สำหรับเครื่องที่ออกอินเทอร์เน็ตไม่ได้ — ว่าง = ไม่ใช้</summary>
        <JsonPropertyName("fallbackFolder")>
        Public Property FallbackFolder As String = DefaultFallbackFolder

        ''' <summary>ตรวจทุกกี่นาที (ครั้งแรกหลังเปิดโปรแกรม 20 วินาที)</summary>
        <JsonPropertyName("checkEveryMinutes")>
        Public Property CheckEveryMinutes As Integer = DefaultCheckEveryMinutes

        ''' <summary>พบรุ่นใหม่แล้วดาวน์โหลดเบื้องหลังทันที (ปิด = ดาวน์โหลดเมื่อผู้ใช้กด)</summary>
        <JsonPropertyName("autoDownload")>
        Public Property AutoDownload As Boolean = True

        ''' <summary>
        ''' SHA-1 thumbprint ของใบรับรอง code-signing ที่ยอมรับ (ตัวพิมพ์ใหญ่ ไม่มีช่องว่าง)
        ''' ว่าง = ไม่ตรวจลายเซ็น ตรวจเฉพาะ SHA-256 จาก version.json · ตั้งแล้วตัวติดตั้งที่ไม่ได้เซ็นด้วยใบนี้จะถูกปฏิเสธ
        ''' </summary>
        <JsonPropertyName("trustedThumbprints")>
        Public Property TrustedThumbprints As New List(Of String)()

        Public Sub Normalize()
            If BaseUrl Is Nothing Then BaseUrl = ""
            BaseUrl = BaseUrl.Trim()
            If BaseUrl.Length = 0 Then BaseUrl = DefaultBaseUrl
            If Not BaseUrl.EndsWith("/", StringComparison.Ordinal) Then BaseUrl &= "/"
            If FallbackFolder Is Nothing Then FallbackFolder = ""
            FallbackFolder = FallbackFolder.Trim()
            If CheckEveryMinutes < MinCheckEveryMinutes Then CheckEveryMinutes = MinCheckEveryMinutes
            If CheckEveryMinutes > MaxCheckEveryMinutes Then CheckEveryMinutes = MaxCheckEveryMinutes
            If TrustedThumbprints Is Nothing Then TrustedThumbprints = New List(Of String)()
            TrustedThumbprints = TrustedThumbprints.
                Where(Function(t) t IsNot Nothing).
                Select(Function(t) New String(t.Where(Function(ch) Uri.IsHexDigit(ch)).ToArray()).ToUpperInvariant()).
                Where(Function(t) t.Length = 40).
                Distinct().ToList()
        End Sub

        ''' <summary>ที่อยู่ version.json บนเว็บ — "" เมื่อ baseUrl ไม่ใช่ https</summary>
        Public Function FeedUrl(appFolder As String) As String
            Dim b As Uri = Nothing
            If Not Uri.TryCreate(BaseUrl, UriKind.Absolute, b) OrElse b.Scheme <> Uri.UriSchemeHttps Then Return ""
            Return New Uri(b, Uri.EscapeDataString(appFolder) & "/" & UpdateManifest.FileName).AbsoluteUri
        End Function

        ''' <summary>ที่อยู่ version.json ในโฟลเดอร์สำรอง — "" เมื่อไม่ได้ตั้ง</summary>
        Public Function FallbackFeedPath(appFolder As String) As String
            If FallbackFolder.Length = 0 Then Return ""
            Return Path.Combine(FallbackFolder, appFolder, UpdateManifest.FileName)
        End Function

        Public Function Clone() As UpdateConfig
            Return New UpdateConfig With {
                .Enabled = Enabled, .BaseUrl = BaseUrl, .FallbackFolder = FallbackFolder,
                .CheckEveryMinutes = CheckEveryMinutes, .AutoDownload = AutoDownload,
                .TrustedThumbprints = New List(Of String)(TrustedThumbprints)
            }
        End Function

    End Class

    ''' <summary>ข้อมูลของโปรแกรมที่กำลังรัน — kit ไม่รู้จักคลาส AppInfo ของแต่ละโปรแกรม โปรแกรมส่งค่ามาเอง</summary>
    Public NotInheritable Class UpdateIdentity

        ''' <summary>ชื่อโฟลเดอร์บนเซิร์ฟเวอร์ = ชื่อโฟลเดอร์โปรเจกต์ (เช่น LabEncode, LrCertify-Auto-Update)</summary>
        Public Property AppFolder As String = ""

        ''' <summary>ชื่อที่แสดงต่อผู้ใช้</summary>
        Public Property ProductName As String = ""

        Public Property CurrentVersion As Version = New Version(0, 0, 0, 0)

        ''' <summary>โฟลเดอร์ข้อมูลของโปรแกรม (%LOCALAPPDATA%\&lt;App&gt;) — kit ใช้โฟลเดอร์ย่อย update\ ข้างใน</summary>
        Public Property DataFolder As String = ""

        ''' <summary>ไฟล์โปรแกรมที่จะเปิดใหม่หลังติดตั้ง (ค่าว่าง = Environment.ProcessPath)</summary>
        Public Property ExecutablePath As String = ""

        Public ReadOnly Property UpdateFolder As String
            Get
                Return Path.Combine(DataFolder, "update")
            End Get
        End Property

        Public Function Validate() As String
            If String.IsNullOrWhiteSpace(AppFolder) Then Return "ไม่ได้ระบุชื่อโฟลเดอร์ของโปรแกรมบนเซิร์ฟเวอร์ (AppFolder)"
            If AppFolder.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 OrElse AppFolder.Contains("/"c) Then Return "ชื่อโฟลเดอร์ของโปรแกรมมีอักขระที่ใช้ไม่ได้: " & AppFolder
            If String.IsNullOrWhiteSpace(DataFolder) Then Return "ไม่ได้ระบุโฟลเดอร์ข้อมูลของโปรแกรม (DataFolder)"
            Return ""
        End Function

    End Class

    ''' <summary>ไฟล์ประกาศรุ่น version.json — อ่านแบบไม่เชื่ออะไรทั้งนั้น ทุกช่องต้องผ่านการตรวจก่อนใช้</summary>
    Public NotInheritable Class UpdateManifest

        Public Const FileName As String = "version.json"

        ''' <summary>ขนาดตัวติดตั้งสูงสุดที่ยอมดาวน์โหลด — ชุดแจกของเราอยู่ที่ 40–60 MB</summary>
        Public Const MaxBytes As Long = 300L * 1024 * 1024

        Public Property App As String = ""
        Public Property Version As Version
        Public Property Build As String = ""
        Public Property InstallerFileName As String = ""
        Public Property Size As Long
        Public Property Sha256 As String = ""
        Public Property MinVersion As Version
        Public Property Notes As String = ""
        Public Property ReleasedAt As String = ""

        ''' <summary>ที่อยู่ version.json ที่อ่านได้จริง (https://… หรือ path ในโฟลเดอร์สำรอง) — ใช้หาตัวติดตั้งในโฟลเดอร์เดียวกัน</summary>
        Public Property Source As String = ""

        Public ReadOnly Property VersionText As String
            Get
                Return If(Version Is Nothing, "", UpdateVersions.Text(Version))
            End Get
        End Property

        ''' <summary>เลขรุ่นเต็ม 4 หลักสำหรับแสดงผล (1.1.1.0)</summary>
        Public ReadOnly Property FullVersionText As String
            Get
                Return If(Version Is Nothing, "", UpdateVersions.FullText(Version))
            End Get
        End Property

        Public ReadOnly Property IsFromWeb As Boolean
            Get
                Return Source.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            End Get
        End Property

        ''' <summary>รุ่นใหม่กว่าที่รันอยู่ (เท่ากันหรือต่ำกว่า = ไม่ทำอะไร ไม่ถอยรุ่น)</summary>
        Public Function IsNewerThan(current As Version) As Boolean
            Return Version IsNot Nothing AndAlso UpdateVersions.Normalize(Version) > UpdateVersions.Normalize(current)
        End Function

        ''' <summary>รุ่นที่รันอยู่ต่ำกว่า minVersion = ต้องติดตั้ง ไม่มีไว้ทีหลัง/ข้าม</summary>
        Public Function Forces(current As Version) As Boolean
            Return MinVersion IsNot Nothing AndAlso UpdateVersions.Normalize(MinVersion) > UpdateVersions.Normalize(current)
        End Function

        ''' <summary>ที่อยู่ตัวติดตั้ง — โฟลเดอร์เดียวกับ version.json เสมอ (เว็บ: URL · โฟลเดอร์สำรอง: path)</summary>
        Public Function InstallerLocation() As String
            If IsFromWeb Then
                Return New Uri(New Uri(Source), Uri.EscapeDataString(InstallerFileName)).AbsoluteUri
            End If
            Return Path.Combine(Path.GetDirectoryName(Source), InstallerFileName)
        End Function

        ''' <summary>อ่านและตรวจ — โยน FormatException พร้อมเหตุผลภาษาไทยเมื่อไฟล์ใช้ไม่ได้</summary>
        Public Shared Function Parse(json As String, source As String, expectedApp As String) As UpdateManifest
            Dim obj As JsonObject = Nothing
            Try
                obj = TryCast(JsonNode.Parse(json), JsonObject)
            Catch
            End Try
            ' ที่อยู่ที่ไม่มีไฟล์จริง เว็บบางตัวตอบหน้า HTML กลับมาพร้อม HTTP 200 จึงต้องดูเนื้อในด้วย
            If obj Is Nothing Then Throw New FormatException("ไฟล์ประกาศรุ่นไม่ใช่ JSON (อาจได้หน้าเว็บอื่นกลับมา)")

            Dim m As New UpdateManifest With {
                .App = Text(obj, "app"),
                .Build = Text(obj, "build"),
                .InstallerFileName = Text(obj, "file"),
                .Sha256 = Text(obj, "sha256").ToLowerInvariant(),
                .Notes = Text(obj, "notes"),
                .ReleasedAt = Text(obj, "releasedAt"),
                .Source = If(source, "")
            }

            Dim v As Version = Nothing
            Dim vt = Text(obj, "version")
            If vt.Length = 0 Then Throw New FormatException("ไฟล์ประกาศรุ่นไม่มีเลขรุ่น (version)")
            If Not System.Version.TryParse(vt, v) Then Throw New FormatException("เลขรุ่นในไฟล์ประกาศรุ่นผิดรูปแบบ: " & vt)
            m.Version = UpdateVersions.Normalize(v)

            Dim mt = Text(obj, "minVersion")
            If mt.Length > 0 Then
                Dim mv As Version = Nothing
                If Not System.Version.TryParse(mt, mv) Then Throw New FormatException("minVersion ในไฟล์ประกาศรุ่นผิดรูปแบบ: " & mt)
                m.MinVersion = UpdateVersions.Normalize(mv)
            End If

            If m.App.Length > 0 AndAlso Not String.IsNullOrEmpty(expectedApp) AndAlso
               Not String.Equals(m.App, expectedApp, StringComparison.OrdinalIgnoreCase) Then
                Throw New FormatException("ไฟล์ประกาศรุ่นเป็นของโปรแกรม " & m.App & " ไม่ใช่ " & expectedApp)
            End If

            ' ชื่อไฟล์: ชื่อเฉย ๆ ในโฟลเดอร์เดียวกัน ห้ามมี path ห้ามเป็นอย่างอื่นนอกจาก .exe
            Dim f = m.InstallerFileName
            If f.Length = 0 Then Throw New FormatException("ไฟล์ประกาศรุ่นไม่ได้บอกชื่อไฟล์ติดตั้ง (file)")
            If f.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 OrElse f.Contains("/"c) OrElse f.Contains("\"c) OrElse
               f.Contains(":"c) OrElse f.StartsWith(".", StringComparison.Ordinal) OrElse
               Not String.Equals(Path.GetFileName(f), f, StringComparison.Ordinal) Then
                Throw New FormatException("ชื่อไฟล์ติดตั้งในไฟล์ประกาศรุ่นใช้ไม่ได้: " & f)
            End If
            If Not f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) Then Throw New FormatException("ไฟล์ติดตั้งต้องเป็น .exe: " & f)

            Dim size As Long
            If Not Long.TryParse(Text(obj, "size"), NumberStyles.Integer, CultureInfo.InvariantCulture, size) OrElse size <= 0 Then
                Throw New FormatException("ไฟล์ประกาศรุ่นไม่ได้บอกขนาดไฟล์ติดตั้ง (size)")
            End If
            If size > MaxBytes Then Throw New FormatException("ไฟล์ติดตั้งใหญ่เกินที่ยอมรับ (" & (size \ 1048576) & " MB)")
            m.Size = size

            If m.Sha256.Length <> 64 OrElse Not m.Sha256.All(Function(ch) Uri.IsHexDigit(ch)) Then
                Throw New FormatException("ไฟล์ประกาศรุ่นไม่มี SHA-256 ของไฟล์ติดตั้ง หรือผิดรูปแบบ")
            End If
            Return m
        End Function

        Private Shared Function Text(node As JsonObject, key As String) As String
            Dim v = node(key)
            If v Is Nothing Then Return ""
            Dim val = TryCast(v, JsonValue)
            If val IsNot Nothing Then
                Dim s As String = Nothing
                If val.TryGetValue(Of String)(s) Then Return If(s, "").Trim()
            End If
            Return v.ToJsonString().Trim(""""c).Trim()
        End Function

        ''' <summary>สร้างข้อความ version.json (publish ใช้ · ชุดทดสอบใช้)</summary>
        Public Shared Function Compose(app As String, version As String, build As String, fileName As String, size As Long,
                                       sha256 As String, minVersion As String, notes As String, releasedAt As String) As String
            Dim o As New JsonObject()
            o("app") = app
            o("version") = version
            o("build") = build
            o("file") = fileName
            o("size") = size
            o("sha256") = sha256
            o("minVersion") = minVersion
            o("notes") = notes
            o("releasedAt") = releasedAt
            Return o.ToJsonString(New JsonSerializerOptions With {.WriteIndented = True, .Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping})
        End Function

    End Class

    ''' <summary>เทียบเลขรุ่นเป็นตัวเลขทีละส่วน — "1.10" ต้องมากกว่า "1.9" และ "1.0.0" ต้องเท่ากับ "1.0.0.0"</summary>
    Public NotInheritable Class UpdateVersions

        Private Sub New()
        End Sub

        Public Shared Function Normalize(v As Version) As Version
            If v Is Nothing Then Return New Version(0, 0, 0, 0)
            Return New Version(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision))
        End Function

        ''' <summary>เลขรุ่นแบบสั้น ตัดส่วนที่สี่เมื่อเป็น 0 (1.1.0.0 → 1.1.0) ตรงกับ &lt;Version&gt; ใน Directory.Build.props</summary>
        Public Shared Function Text(v As Version) As String
            Dim n = Normalize(v)
            Return If(n.Revision = 0, n.ToString(3), n.ToString(4))
        End Function

        ''' <summary>เลขรุ่นเต็ม 4 หลักเสมอ (1.1.1.0) — ใช้แสดงผลให้ตรงกับแถบหัวหน้าต่างของโปรแกรม</summary>
        Public Shared Function FullText(v As Version) As String
            Return Normalize(v).ToString(4)
        End Function

        Public Shared Function Parse(text1 As String) As Version
            Dim v As Version = Nothing
            If System.Version.TryParse(If(text1, "").Trim(), v) Then Return Normalize(v)
            Return Nothing
        End Function

    End Class

    ''' <summary>แหล่งอ่าน version.json และดาวน์โหลดตัวติดตั้ง — ชุดทดสอบส่งตัวปลอมเข้ามาแทน</summary>
    Public Interface IUpdateSource
        Function ReadManifestAsync(token As CancellationToken) As Task(Of UpdateManifest)
        Function DownloadAsync(manifest As UpdateManifest, targetPath As String, progress As Action(Of Long), token As CancellationToken) As Task
    End Interface

    ''' <summary>แหล่งจริง: เว็บ (https) ก่อน แล้วถอยไปโฟลเดอร์สำรอง (SMB) เมื่อเว็บติดต่อไม่ได้</summary>
    Public NotInheritable Class WebUpdateSource
        Implements IUpdateSource

        Public Const TimeoutSeconds As Integer = 20
        Public Const DownloadTimeoutMinutes As Integer = 20

        Private ReadOnly _cfg As UpdateConfig
        Private ReadOnly _id As UpdateIdentity
        Private Shared ReadOnly _client As HttpClient = BuildClient()

        Public Sub New(cfg As UpdateConfig, identity As UpdateIdentity)
            _cfg = cfg
            _id = identity
        End Sub

        Private Shared Function BuildClient() As HttpClient
            ' ไม่มี ServerCertificateCustomValidationCallback — ใบรับรองต้องถูกต้องตามมาตรฐานเท่านั้น
            Dim handler As New SocketsHttpHandler With {
                .AllowAutoRedirect = False,
                .ConnectTimeout = TimeSpan.FromSeconds(TimeoutSeconds),
                .PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            }
            Dim c As New HttpClient(handler) With {.Timeout = TimeSpan.FromMinutes(DownloadTimeoutMinutes)}
            c.DefaultRequestHeaders.UserAgent.ParseAdd("ScphAutoUpdate/1.0")
            Return c
        End Function

        ''' <summary>ที่อยู่ที่จะลองตามลำดับ — เว็บก่อน โฟลเดอร์สำรองเมื่อมีจริง</summary>
        Public Function Candidates() As List(Of String)
            Dim list As New List(Of String)()
            Dim web = _cfg.FeedUrl(_id.AppFolder)
            If web.Length > 0 Then list.Add(web)
            Dim fb = _cfg.FallbackFeedPath(_id.AppFolder)
            If fb.Length > 0 Then list.Add(fb)
            Return list
        End Function

        Public Async Function ReadManifestAsync(token As CancellationToken) As Task(Of UpdateManifest) Implements IUpdateSource.ReadManifestAsync
            Dim errors As New List(Of String)()
            Dim locations = Candidates()
            If locations.Count = 0 Then Throw New InvalidOperationException("ที่อยู่สำหรับตรวจรุ่นใหม่ไม่ถูกต้อง — baseUrl ต้องขึ้นต้นด้วย https://")
            For Each c In locations
                Try
                    Dim json As String
                    If c.StartsWith("https://", StringComparison.OrdinalIgnoreCase) Then
                        json = Await ReadWebAsync(c, token).ConfigureAwait(False)
                    Else
                        If Not File.Exists(c) Then Throw New FileNotFoundException("ไม่พบ " & c)
                        json = Await File.ReadAllTextAsync(c, token).ConfigureAwait(False)
                    End If
                    Return UpdateManifest.Parse(json, c, _id.AppFolder)
                Catch ex As OperationCanceledException When token.IsCancellationRequested
                    Throw
                Catch ex As Exception
                    errors.Add(Describe(c) & ": " & ex.Message)
                End Try
            Next
            Throw New InvalidOperationException(String.Join(Environment.NewLine, errors))
        End Function

        Private Shared Function Describe(location As String) As String
            Return If(location.StartsWith("https://", StringComparison.OrdinalIgnoreCase), "เว็บ", "โฟลเดอร์สำรอง")
        End Function

        Private Async Function ReadWebAsync(url As String, token As CancellationToken) As Task(Of String)
            Using timeout = CancellationTokenSource.CreateLinkedTokenSource(token)
                timeout.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds))
                Try
                    Using req As New HttpRequestMessage(HttpMethod.Get, url)
                        ' ไฟล์นี้เปลี่ยนทุกครั้งที่ปล่อยรุ่น ห้ามได้ของเก่าจาก cache ระหว่างทาง
                        req.Headers.CacheControl = New CacheControlHeaderValue() With {.NoCache = True}
                        Using resp = Await _client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(False)
                            If resp.StatusCode = Net.HttpStatusCode.NotFound Then Throw New InvalidOperationException("ไม่พบไฟล์ประกาศรุ่น (404)")
                            If Not resp.IsSuccessStatusCode Then Throw New InvalidOperationException("อ่านไฟล์ประกาศรุ่นไม่ได้ (HTTP " & CInt(resp.StatusCode) & ")")
                            If resp.Content.Headers.ContentLength.HasValue AndAlso resp.Content.Headers.ContentLength.Value > 65536 Then
                                Throw New InvalidOperationException("ไฟล์ประกาศรุ่นใหญ่ผิดปกติ")
                            End If
                            Return Await resp.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(False)
                        End Using
                    End Using
                Catch ex As OperationCanceledException When Not token.IsCancellationRequested
                    Throw New TimeoutException("ติดต่อเซิร์ฟเวอร์ไม่ได้ภายใน " & TimeoutSeconds & " วินาที")
                Catch ex As HttpRequestException
                    Throw New InvalidOperationException("ติดต่อเซิร์ฟเวอร์ไม่ได้: " & ex.Message)
                End Try
            End Using
        End Function

        Public Async Function DownloadAsync(manifest As UpdateManifest, targetPath As String, progress As Action(Of Long), token As CancellationToken) As Task Implements IUpdateSource.DownloadAsync
            Dim location = manifest.InstallerLocation()
            If manifest.IsFromWeb Then
                ' โฟลเดอร์เดียวกับ version.json บนเครื่องเดียวกันเท่านั้น (InstallerLocation สร้างจาก Source จึงเป็นเช่นนั้นเสมอ — ตรวจซ้ำกันพลาด)
                Dim src As New Uri(manifest.Source)
                Dim dst As New Uri(location)
                If dst.Scheme <> Uri.UriSchemeHttps OrElse Not String.Equals(dst.Host, src.Host, StringComparison.OrdinalIgnoreCase) Then
                    Throw New InvalidOperationException("ที่อยู่ไฟล์ติดตั้งไม่อยู่บนเซิร์ฟเวอร์เดียวกับไฟล์ประกาศรุ่น")
                End If
                Using resp = Await _client.GetAsync(location, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(False)
                    If Not resp.IsSuccessStatusCode Then Throw New InvalidOperationException("ดาวน์โหลดไฟล์ติดตั้งไม่ได้ (HTTP " & CInt(resp.StatusCode) & ")")
                    If resp.Content.Headers.ContentLength.HasValue AndAlso resp.Content.Headers.ContentLength.Value <> manifest.Size Then
                        Throw New InvalidOperationException("ขนาดไฟล์บนเซิร์ฟเวอร์ (" & resp.Content.Headers.ContentLength.Value & ") ไม่ตรงกับไฟล์ประกาศรุ่น (" & manifest.Size & ")")
                    End If
                    Using s = Await resp.Content.ReadAsStreamAsync(token).ConfigureAwait(False)
                        Await UpdateDownloader.CopyToFileAsync(s, targetPath, manifest, progress, token).ConfigureAwait(False)
                    End Using
                End Using
            Else
                If Not File.Exists(location) Then Throw New FileNotFoundException("ไม่พบไฟล์ติดตั้งในโฟลเดอร์สำรอง: " & location)
                Using s As New FileStream(location, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync:=True)
                    Await UpdateDownloader.CopyToFileAsync(s, targetPath, manifest, progress, token).ConfigureAwait(False)
                End Using
            End If
        End Function

    End Class

    ''' <summary>เขียนไฟล์ที่ดาวน์โหลดแบบปลอดภัย: ลง .part ก่อน คำนวณ SHA-256 ระหว่างทาง ครบแล้วค่อยสลับชื่อ</summary>
    Public NotInheritable Class UpdateDownloader

        Private Sub New()
        End Sub

        Public Shared Async Function CopyToFileAsync(source As Stream, targetPath As String, manifest As UpdateManifest,
                                                     progress As Action(Of Long), token As CancellationToken) As Task
            Dim dir = Path.GetDirectoryName(targetPath)
            If Not String.IsNullOrEmpty(dir) Then Directory.CreateDirectory(dir)
            Dim part = targetPath & ".part"
            Dim total As Long = 0
            Dim hash As String = ""
            Using sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256)
                Using out As New FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync:=True)
                    Dim buffer(81919) As Byte
                    While True
                        Dim n = Await source.ReadAsync(buffer.AsMemory(0, buffer.Length), token).ConfigureAwait(False)
                        If n <= 0 Then Exit While
                        total += n
                        If total > manifest.Size OrElse total > UpdateManifest.MaxBytes Then
                            Throw New InvalidOperationException("ไฟล์ที่ได้ใหญ่กว่าที่ไฟล์ประกาศรุ่นบอก — ยกเลิก")
                        End If
                        sha.AppendData(buffer, 0, n)
                        Await out.WriteAsync(buffer.AsMemory(0, n), token).ConfigureAwait(False)
                        If progress IsNot Nothing Then progress(total)
                    End While
                End Using
                hash = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant()
            End Using
            If total <> manifest.Size Then
                TryDelete(part)
                Throw New InvalidOperationException("ได้ไฟล์ไม่ครบ (" & total & " จาก " & manifest.Size & " ไบต์)")
            End If
            If hash <> manifest.Sha256 Then
                TryDelete(part)
                Throw New InvalidOperationException("SHA-256 ของไฟล์ที่ดาวน์โหลดไม่ตรงกับไฟล์ประกาศรุ่น — ไฟล์อาจถูกแก้ระหว่างทาง ไม่ใช้ไฟล์นี้")
            End If
            File.Move(part, targetPath, True)
        End Function

        Public Shared Sub TryDelete(path1 As String)
            Try
                If File.Exists(path1) Then File.Delete(path1)
            Catch
            End Try
        End Sub

    End Class

    ''' <summary>ตรวจไฟล์ติดตั้งก่อนรัน: ขนาด + SHA-256 เสมอ · ลายเซ็นโค้ดเมื่อตั้ง thumbprint ไว้</summary>
    Public NotInheritable Class UpdateVerifier

        Private Sub New()
        End Sub

        Public Shared Function Sha256Hex(path1 As String) As String
            Using fs As New FileStream(path1, FileMode.Open, FileAccess.Read, FileShare.Read, 81920)
                Using sha = SHA256.Create()
                    Return Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant()
                End Using
            End Using
        End Function

        ''' <summary>"" = ผ่าน · ไม่ผ่านคืนเหตุผล</summary>
        Public Shared Function CheckFile(path1 As String, manifest As UpdateManifest) As String
            If Not File.Exists(path1) Then Return "ไม่พบไฟล์ติดตั้งที่ดาวน์โหลดไว้"
            Dim len = New FileInfo(path1).Length
            If len <> manifest.Size Then Return "ขนาดไฟล์ติดตั้ง (" & len & ") ไม่ตรงกับไฟล์ประกาศรุ่น (" & manifest.Size & ")"
            Dim h = Sha256Hex(path1)
            If h <> manifest.Sha256 Then Return "SHA-256 ของไฟล์ติดตั้งไม่ตรงกับไฟล์ประกาศรุ่น — ไฟล์ถูกแก้หลังดาวน์โหลด"
            Return ""
        End Function

        ''' <summary>
        ''' ตรวจลายเซ็น Authenticode ด้วย WinVerifyTrust แล้วเทียบ thumbprint ของใบรับรองที่เซ็น
        ''' trusted ว่าง = ไม่ตรวจ ("") · นอก Windows = ไม่ตรวจ (ชุดทดสอบบน Linux)
        ''' </summary>
        Public Shared Function CheckSignature(path1 As String, trusted As IList(Of String)) As String
            If trusted Is Nothing OrElse trusted.Count = 0 Then Return ""
            If Not OperatingSystem.IsWindows() Then Return ""
            Try
                Dim rc = Authenticode.Verify(path1)
                If rc <> 0 Then Return "ไฟล์ติดตั้งไม่มีลายเซ็นโค้ดที่ถูกต้อง (WinVerifyTrust 0x" & rc.ToString("X8") & ")"
                Dim thumb As String = ""
                ' CreateFromSignedFile คือวิธีเดียวใน .NET ที่ดึงใบรับรองจากลายเซ็น Authenticode ของไฟล์ (X509CertificateLoader ไม่มีแบบนี้)
#Disable Warning SYSLIB0057
                Using cert As New X509Certificate2(X509Certificate.CreateFromSignedFile(path1))
#Enable Warning SYSLIB0057
                    thumb = cert.Thumbprint.ToUpperInvariant()
                End Using
                If Not trusted.Any(Function(t) String.Equals(t, thumb, StringComparison.OrdinalIgnoreCase)) Then
                    Return "ไฟล์ติดตั้งเซ็นด้วยใบรับรองที่ไม่ได้อยู่ในรายการที่ยอมรับ (" & thumb & ")"
                End If
                Return ""
            Catch ex As Exception
                Return "ตรวจลายเซ็นโค้ดไม่ได้: " & ex.Message
            End Try
        End Function

        ''' <summary>P/Invoke ของ WinVerifyTrust (wintrust.dll) — ตรวจแบบไม่ขึ้นหน้าต่าง ไม่ออกเน็ตไปดึง CRL</summary>
        Private NotInheritable Class Authenticode

            Private Sub New()
            End Sub

            <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
            Private Structure WINTRUST_FILE_INFO
                Public cbStruct As UInteger
                Public pcwszFilePath As IntPtr
                Public hFile As IntPtr
                Public pgKnownSubject As IntPtr
            End Structure

            <StructLayout(LayoutKind.Sequential)>
            Private Structure WINTRUST_DATA
                Public cbStruct As UInteger
                Public pPolicyCallbackData As IntPtr
                Public pSIPClientData As IntPtr
                Public dwUIChoice As UInteger
                Public fdwRevocationChecks As UInteger
                Public dwUnionChoice As UInteger
                Public pFile As IntPtr
                Public dwStateAction As UInteger
                Public hWVTStateData As IntPtr
                Public pwszURLReference As IntPtr
                Public dwProvFlags As UInteger
                Public dwUIContext As UInteger
                Public pSignatureSettings As IntPtr
            End Structure

            <DllImport("wintrust.dll", ExactSpelling:=True, SetLastError:=False)>
            Private Shared Function WinVerifyTrust(hwnd As IntPtr, ByRef pgActionID As Guid, pWVTData As IntPtr) As Integer
            End Function

            Private Shared ReadOnly ActionGenericVerifyV2 As New Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE")
            Private Const WTD_UI_NONE As UInteger = 2
            Private Const WTD_REVOKE_NONE As UInteger = 0
            Private Const WTD_CHOICE_FILE As UInteger = 1
            Private Const WTD_STATEACTION_IGNORE As UInteger = 0
            Private Const WTD_CACHE_ONLY_URL_RETRIEVAL As UInteger = &H1000UI

            Public Shared Function Verify(path1 As String) As Integer
                Dim pathPtr = Marshal.StringToCoTaskMemUni(Path.GetFullPath(path1))
                Dim filePtr = IntPtr.Zero
                Dim dataPtr = IntPtr.Zero
                Try
                    Dim fi As New WINTRUST_FILE_INFO With {
                        .cbStruct = CUInt(Marshal.SizeOf(Of WINTRUST_FILE_INFO)()),
                        .pcwszFilePath = pathPtr, .hFile = IntPtr.Zero, .pgKnownSubject = IntPtr.Zero
                    }
                    filePtr = Marshal.AllocCoTaskMem(Marshal.SizeOf(Of WINTRUST_FILE_INFO)())
                    Marshal.StructureToPtr(fi, filePtr, False)

                    Dim wd As New WINTRUST_DATA With {
                        .cbStruct = CUInt(Marshal.SizeOf(Of WINTRUST_DATA)()),
                        .dwUIChoice = WTD_UI_NONE,
                        .fdwRevocationChecks = WTD_REVOKE_NONE,
                        .dwUnionChoice = WTD_CHOICE_FILE,
                        .pFile = filePtr,
                        .dwStateAction = WTD_STATEACTION_IGNORE,
                        .dwProvFlags = WTD_CACHE_ONLY_URL_RETRIEVAL
                    }
                    dataPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf(Of WINTRUST_DATA)())
                    Marshal.StructureToPtr(wd, dataPtr, False)
                    Dim action = ActionGenericVerifyV2
                    Return WinVerifyTrust(IntPtr.Zero, action, dataPtr)
                Finally
                    If dataPtr <> IntPtr.Zero Then Marshal.FreeCoTaskMem(dataPtr)
                    If filePtr <> IntPtr.Zero Then Marshal.FreeCoTaskMem(filePtr)
                    Marshal.FreeCoTaskMem(pathPtr)
                End Try
            End Function

        End Class

    End Class

    ''' <summary>สถานะที่จำข้ามการเปิดโปรแกรม — %LOCALAPPDATA%\&lt;App&gt;\update\state.json (ของผู้ใช้ Windows คนนั้น)</summary>
    Public Class UpdateState

        <JsonPropertyName("lastCheckAt")>
        Public Property LastCheckAt As Date?

        <JsonPropertyName("lastResult")>
        Public Property LastResult As String = ""

        ''' <summary>รุ่นที่ผู้ใช้กด "ข้ามรุ่นนี้" — ไม่เด้งถามซ้ำ (รุ่นบังคับข้ามไม่ได้)</summary>
        <JsonPropertyName("skippedVersion")>
        Public Property SkippedVersion As String = ""

        ''' <summary>ไฟล์ติดตั้งที่ดาวน์โหลดครบและตรวจแล้ว (ชื่อไฟล์ในโฟลเดอร์ update) + รุ่น/hash ของมัน</summary>
        <JsonPropertyName("downloadedFile")>
        Public Property DownloadedFile As String = ""

        <JsonPropertyName("downloadedVersion")>
        Public Property DownloadedVersion As String = ""

        <JsonPropertyName("downloadedSha256")>
        Public Property DownloadedSha256 As String = ""

        ''' <summary>กำลังติดตั้งรุ่นนี้ (ตั้งก่อนปิดโปรแกรม) — เปิดมาใหม่ใช้ตัดสินว่าสำเร็จหรือไม่</summary>
        <JsonPropertyName("pendingVersion")>
        Public Property PendingVersion As String = ""

        <JsonPropertyName("pendingFromVersion")>
        Public Property PendingFromVersion As String = ""

        <JsonPropertyName("pendingStartedAt")>
        Public Property PendingStartedAt As Date?

        ''' <summary>ผลการติดตั้งครั้งล่าสุด (แสดงในหน้าตั้งค่า)</summary>
        <JsonPropertyName("lastApplyResult")>
        Public Property LastApplyResult As String = ""

        <JsonPropertyName("lastApplyAt")>
        Public Property LastApplyAt As Date?

        Private Shared ReadOnly Opts As New JsonSerializerOptions With {.WriteIndented = True, .PropertyNameCaseInsensitive = True}

        Public Shared Function Load(path1 As String) As UpdateState
            Try
                If File.Exists(path1) Then
                    Dim s = JsonSerializer.Deserialize(Of UpdateState)(File.ReadAllText(path1, Encoding.UTF8), Opts)
                    If s IsNot Nothing Then
                        s.Normalize()
                        Return s
                    End If
                End If
            Catch
                ' ไฟล์พัง = เริ่มใหม่ (ไม่มีอะไรสำคัญกว่าการตรวจซ้ำ)
            End Try
            Return New UpdateState()
        End Function

        Public Sub Normalize()
            If LastResult Is Nothing Then LastResult = ""
            If SkippedVersion Is Nothing Then SkippedVersion = ""
            If DownloadedFile Is Nothing Then DownloadedFile = ""
            If DownloadedVersion Is Nothing Then DownloadedVersion = ""
            If DownloadedSha256 Is Nothing Then DownloadedSha256 = ""
            If PendingVersion Is Nothing Then PendingVersion = ""
            If PendingFromVersion Is Nothing Then PendingFromVersion = ""
            If LastApplyResult Is Nothing Then LastApplyResult = ""
        End Sub

        Public Sub Save(path1 As String)
            Dim dir = Path.GetDirectoryName(path1)
            If Not String.IsNullOrEmpty(dir) Then Directory.CreateDirectory(dir)
            Dim tmp = path1 & ".tmp"
            File.WriteAllText(tmp, JsonSerializer.Serialize(Me, Opts), New UTF8Encoding(False))
            File.Move(tmp, path1, True)
        End Sub

    End Class

    Public Enum UpdatePhase
        ''' <summary>ปิดไว้ในการตั้งค่า</summary>
        Disabled
        ''' <summary>ยังไม่ได้ตรวจในรอบนี้</summary>
        Idle
        Checking
        UpToDate
        ''' <summary>พบรุ่นใหม่ ยังไม่ได้ดาวน์โหลด (หรือดาวน์โหลดไม่สำเร็จ)</summary>
        Available
        Downloading
        ''' <summary>ดาวน์โหลดครบ ตรวจ SHA-256 แล้ว พร้อมติดตั้ง</summary>
        Ready
        ''' <summary>สั่งติดตั้งแล้ว โปรแกรมกำลังจะปิด</summary>
        Applying
        ''' <summary>ตรวจ/ดาวน์โหลดไม่สำเร็จ (ดู Problem) — รอบถัดไปลองใหม่เอง</summary>
        Failed
    End Enum

    ''' <summary>ผลของการติดตั้งรอบก่อน อ่านตอนเปิดโปรแกรม</summary>
    Public NotInheritable Class UpdateOutcome
        Public Property Succeeded As Boolean
        Public Property FromVersion As String = ""
        Public Property ToVersion As String = ""
        Public Property Message As String = ""
        Public Property LogPath As String = ""
    End Class

    ''' <summary>
    ''' ตัวจัดการอัพเดทของโปรแกรมหนึ่งตัว — ไม่ผูกกับหน้าจอ เหตุการณ์ Changed อาจมาจากเธรดเบื้องหลัง
    ''' (ฝั่งหน้าจอต้อง BeginInvoke ก่อนแตะคอนโทรล — บทเรียนจากแถบย่อของ LrCertify)
    ''' </summary>
    Public NotInheritable Class UpdateService
        Implements IDisposable

        Public Const StateFileName As String = "state.json"
        Public Const ApplyLogFileName As String = "apply.log"
        Public Const SetupLogFileName As String = "setup.log"
        Public Const ScriptFileName As String = "apply-update.ps1"

        ''' <summary>ตรวจครั้งแรกหลังเปิดโปรแกรมกี่วินาที (ให้โปรแกรมเปิดเสร็จก่อน)</summary>
        Public Const FirstCheckDelaySeconds As Integer = 20

        Private _cfg As UpdateConfig
        Private ReadOnly _id As UpdateIdentity
        Private ReadOnly _source As IUpdateSource
        Private ReadOnly _statePath As String
        Private ReadOnly _gate As New SemaphoreSlim(1, 1)
        Private ReadOnly _startedAt As Date = Date.Now
        Private _state As UpdateState
        Private _phase As UpdatePhase
        Private _manifest As UpdateManifest
        Private _problem As String = ""
        Private _downloaded As Long
        Private _disposed As Boolean

        Public Event Changed As EventHandler

        ''' <summary>บันทึกล็อก — โปรแกรมผูกกับ AppLog ของตัวเอง (ไม่ผูก = เงียบ)</summary>
        Public Property Log As Action(Of String)

        ''' <param name="source">แหล่งข้อมูล (ชุดทดสอบส่งตัวปลอม) — ไม่ระบุ = เว็บ + โฟลเดอร์สำรอง</param>
        Public Sub New(cfg As UpdateConfig, identity As UpdateIdentity, Optional source As IUpdateSource = Nothing)
            If cfg Is Nothing Then cfg = New UpdateConfig()
            cfg.Normalize()
            _cfg = cfg
            _id = identity
            Dim problem = identity.Validate()
            If problem.Length > 0 Then Throw New ArgumentException(problem)
            _source = If(source, New WebUpdateSource(cfg, identity))
            _statePath = Path.Combine(identity.UpdateFolder, StateFileName)
            _state = UpdateState.Load(_statePath)
            _phase = If(cfg.Enabled, UpdatePhase.Idle, UpdatePhase.Disabled)
            RestoreDownloaded()
        End Sub

#Region "  สถานะ  "

        Public ReadOnly Property Phase As UpdatePhase
            Get
                Return _phase
            End Get
        End Property

        Public ReadOnly Property Manifest As UpdateManifest
            Get
                Return _manifest
            End Get
        End Property

        Public ReadOnly Property Problem As String
            Get
                Return _problem
            End Get
        End Property

        Public ReadOnly Property State As UpdateState
            Get
                Return _state
            End Get
        End Property

        Public ReadOnly Property Config As UpdateConfig
            Get
                Return _cfg
            End Get
        End Property

        Public ReadOnly Property Identity As UpdateIdentity
            Get
                Return _id
            End Get
        End Property

        ''' <summary>ไบต์ที่ดาวน์โหลดแล้ว (ระหว่าง Downloading)</summary>
        Public ReadOnly Property DownloadedBytes As Long
            Get
                Return _downloaded
            End Get
        End Property

        Public ReadOnly Property DownloadedPath As String
            Get
                If _manifest Is Nothing Then Return ""
                Return Path.Combine(_id.UpdateFolder, _manifest.InstallerFileName)
            End Get
        End Property

        ''' <summary>รุ่นที่พบบังคับติดตั้ง (minVersion สูงกว่าที่รันอยู่)</summary>
        Public ReadOnly Property IsForced As Boolean
            Get
                Return _manifest IsNot Nothing AndAlso _manifest.Forces(_id.CurrentVersion)
            End Get
        End Property

        ''' <summary>ผู้ใช้เคยกดข้ามรุ่นที่พบนี้ (รุ่นบังคับไม่นับ)</summary>
        Public ReadOnly Property IsSkipped As Boolean
            Get
                Return _manifest IsNot Nothing AndAlso Not IsForced AndAlso
                       String.Equals(_state.SkippedVersion, _manifest.VersionText, StringComparison.Ordinal)
            End Get
        End Property

        ''' <summary>มีรุ่นใหม่ที่ควรแจ้งผู้ใช้ (พบแล้ว ไม่ได้ข้าม)</summary>
        Public ReadOnly Property HasUpdate As Boolean
            Get
                Return (_phase = UpdatePhase.Available OrElse _phase = UpdatePhase.Downloading OrElse _phase = UpdatePhase.Ready) AndAlso Not IsSkipped
            End Get
        End Property

        ''' <summary>ข้อความสถานะบรรทัดเดียวสำหรับหน้าตั้งค่า/เมนู</summary>
        Public Function StatusText() As String
            Select Case _phase
                Case UpdatePhase.Disabled : Return "ปิดการตรวจรุ่นใหม่ไว้"
                Case UpdatePhase.Idle : Return "ยังไม่ได้ตรวจ"
                Case UpdatePhase.Checking : Return "กำลังตรวจรุ่นใหม่…"
                Case UpdatePhase.UpToDate : Return "เป็นรุ่นล่าสุดแล้ว (" & UpdateVersions.FullText(_id.CurrentVersion) & ")" & LastCheckSuffix()
                Case UpdatePhase.Available
                    Return "พบรุ่นใหม่ " & _manifest.FullVersionText & If(IsSkipped, " (ข้ามไว้)", "") & If(IsForced, " — ต้องติดตั้ง", "") & If(_problem.Length > 0, " · " & _problem, "")
                Case UpdatePhase.Downloading
                    Dim pct = If(_manifest Is Nothing OrElse _manifest.Size <= 0, 0, CInt(Math.Min(100, _downloaded * 100 \ _manifest.Size)))
                    Return "กำลังดาวน์โหลดรุ่น " & _manifest.FullVersionText & " … " & pct & "%"
                Case UpdatePhase.Ready : Return "รุ่น " & _manifest.FullVersionText & " ดาวน์โหลดแล้ว พร้อมติดตั้ง" & If(IsForced, " — ต้องติดตั้ง", "")
                Case UpdatePhase.Applying : Return "กำลังติดตั้งรุ่น " & _manifest.FullVersionText & " — โปรแกรมจะปิดและเปิดใหม่"
                Case UpdatePhase.Failed : Return "ตรวจรุ่นใหม่ไม่สำเร็จ — " & _problem & LastCheckSuffix()
            End Select
            Return ""
        End Function

        Private Function LastCheckSuffix() As String
            If Not _state.LastCheckAt.HasValue Then Return ""
            Return " · ตรวจล่าสุด " & _state.LastCheckAt.Value.ToString("d MMM HH:mm", New CultureInfo("th-TH"))
        End Function

        ''' <summary>ถึงเวลาตรวจรอบถัดไปหรือยัง — ครั้งแรก 20 วินาทีหลังเปิด จากนั้นทุก checkEveryMinutes นับจากการตรวจล่าสุด</summary>
        Public Function IsCheckDue(now As Date) As Boolean
            If Not _cfg.Enabled Then Return False
            If _phase = UpdatePhase.Checking OrElse _phase = UpdatePhase.Downloading OrElse _phase = UpdatePhase.Applying Then Return False
            If _phase = UpdatePhase.Ready Then Return False       ' มีของพร้อมแล้ว ไม่ต้องตรวจซ้ำจนกว่าจะติดตั้งหรือข้าม
            If (now - _startedAt).TotalSeconds < FirstCheckDelaySeconds Then Return False
            If Not _state.LastCheckAt.HasValue Then Return True
            If _phase = UpdatePhase.Idle Then Return True
            Return (now - _state.LastCheckAt.Value).TotalMinutes >= _cfg.CheckEveryMinutes
        End Function

        ''' <summary>ให้ตัวจับเวลาของโปรแกรมเรียกทุก ~1 นาที — ตรวจเองเมื่อถึงเวลา</summary>
        Public Async Function TickAsync(now As Date) As Task
            If IsCheckDue(now) Then Await CheckAsync(manual:=False).ConfigureAwait(False)
        End Function

        Public Sub ApplyConfig(cfg As UpdateConfig)
            If cfg Is Nothing Then Return
            cfg.Normalize()
            _cfg = cfg
            If Not cfg.Enabled Then
                If _phase <> UpdatePhase.Downloading AndAlso _phase <> UpdatePhase.Applying Then SetPhase(UpdatePhase.Disabled, "")
            ElseIf _phase = UpdatePhase.Disabled Then
                SetPhase(If(_manifest Is Nothing, UpdatePhase.Idle, If(File.Exists(DownloadedPath), UpdatePhase.Ready, UpdatePhase.Available)), "")
            End If
        End Sub

        Private Sub SetPhase(p As UpdatePhase, problem As String)
            _phase = p
            _problem = If(problem, "")
            OnChanged()
        End Sub

        Private Sub OnChanged()
            RaiseEvent Changed(Me, EventArgs.Empty)
        End Sub

        Private Sub Say(message As String)
            Dim l = Log
            If l IsNot Nothing Then
                Try
                    l("[อัพเดท] " & message)
                Catch
                End Try
            End If
        End Sub

        Private Sub SaveState()
            Try
                _state.Save(_statePath)
            Catch ex As Exception
                Say("บันทึก state.json ไม่ได้: " & ex.Message)
            End Try
        End Sub

#End Region

#Region "  ตรวจ / ดาวน์โหลด  "

        ''' <summary>
        ''' ตรวจรุ่นใหม่หนึ่งครั้ง — manual = ผู้ใช้กดเอง (ไม่สนว่าเคยข้ามรุ่นนี้) · คืน Phase หลังตรวจ (รวมดาวน์โหลดเมื่อ autoDownload)
        ''' เรียกซ้อนกันไม่ได้: ครั้งที่สองรอครั้งแรกจบแล้วคืนสถานะ
        ''' </summary>
        Public Async Function CheckAsync(manual As Boolean) As Task(Of UpdatePhase)
            If _disposed Then Return _phase
            If Not _cfg.Enabled AndAlso Not manual Then Return UpdatePhase.Disabled
            If Not Await _gate.WaitAsync(0).ConfigureAwait(False) Then
                Await _gate.WaitAsync().ConfigureAwait(False)
                _gate.Release()
                Return _phase
            End If
            Try
                If _phase = UpdatePhase.Applying Then Return _phase
                SetPhase(UpdatePhase.Checking, "")
                Dim m As UpdateManifest = Nothing
                Try
                    Using cts As New CancellationTokenSource(TimeSpan.FromSeconds(WebUpdateSource.TimeoutSeconds * 3))
                        m = Await _source.ReadManifestAsync(cts.Token).ConfigureAwait(False)
                    End Using
                Catch ex As Exception
                    _state.LastCheckAt = Date.Now
                    _state.LastResult = "ไม่สำเร็จ: " & ex.Message
                    SaveState()
                    Say("ตรวจรุ่นใหม่ไม่สำเร็จ: " & ex.Message.Replace(Environment.NewLine, " | "))
                    ' มีของที่ดาวน์โหลดไว้แล้ว ไม่ทิ้ง — แค่ตรวจรอบนี้ไม่ได้
                    If _manifest IsNot Nothing AndAlso File.Exists(DownloadedPath) Then
                        SetPhase(UpdatePhase.Ready, "")
                    Else
                        SetPhase(UpdatePhase.Failed, FirstLine(ex.Message))
                    End If
                    Return _phase
                End Try

                _state.LastCheckAt = Date.Now
                If Not m.IsNewerThan(_id.CurrentVersion) Then
                    _state.LastResult = "เป็นรุ่นล่าสุด (" & m.VersionText & ")"
                    SaveState()
                    _manifest = Nothing
                    Say("เป็นรุ่นล่าสุดแล้ว — เซิร์ฟเวอร์ " & m.VersionText & " · ที่รันอยู่ " & UpdateVersions.Text(_id.CurrentVersion))
                    CleanupDownloads(keep:="")
                    SetPhase(UpdatePhase.UpToDate, "")
                    Return _phase
                End If

                _manifest = m
                _state.LastResult = "พบรุ่นใหม่ " & m.VersionText
                If manual AndAlso Not m.Forces(_id.CurrentVersion) Then _state.SkippedVersion = ""   ' กดตรวจเอง = อยากเห็นอีกครั้ง
                SaveState()
                Say("พบรุ่นใหม่ " & m.VersionText & If(m.Forces(_id.CurrentVersion), " (บังคับติดตั้ง)", "") & " จาก " & m.Source)

                If HasVerifiedDownload(m) Then
                    SetPhase(UpdatePhase.Ready, "")
                    Return _phase
                End If
                SetPhase(UpdatePhase.Available, "")
                If _cfg.AutoDownload AndAlso Not IsSkipped Then
                    Await DownloadCoreAsync().ConfigureAwait(False)
                End If
                Return _phase
            Finally
                _gate.Release()
            End Try
        End Function

        ''' <summary>ดาวน์โหลดรุ่นที่พบ (ผู้ใช้กด หรือ autoDownload) — คืน True เมื่อพร้อมติดตั้ง</summary>
        Public Async Function DownloadAsync() As Task(Of Boolean)
            If _disposed OrElse _manifest Is Nothing Then Return False
            If _phase = UpdatePhase.Ready Then Return True
            Await _gate.WaitAsync().ConfigureAwait(False)
            Try
                If _phase = UpdatePhase.Ready Then Return True
                If _phase <> UpdatePhase.Available AndAlso _phase <> UpdatePhase.Failed Then Return False
                Return Await DownloadCoreAsync().ConfigureAwait(False)
            Finally
                _gate.Release()
            End Try
        End Function

        Private Async Function DownloadCoreAsync() As Task(Of Boolean)
            Dim m = _manifest
            Dim target = DownloadedPath
            _downloaded = 0
            SetPhase(UpdatePhase.Downloading, "")
            Say("เริ่มดาวน์โหลด " & m.InstallerFileName & " (" & (m.Size \ 1048576) & " MB) จาก " & m.InstallerLocation())
            Try
                CleanupDownloads(keep:=m.InstallerFileName)
                Using cts As New CancellationTokenSource(TimeSpan.FromMinutes(WebUpdateSource.DownloadTimeoutMinutes))
                    Dim lastRaise = Date.MinValue
                    Await _source.DownloadAsync(m, target,
                        Sub(n)
                            _downloaded = n
                            ' แจ้งความคืบหน้าไม่ถี่เกินครึ่งวินาที
                            If (Date.Now - lastRaise).TotalMilliseconds >= 500 Then
                                lastRaise = Date.Now
                                OnChanged()
                            End If
                        End Sub, cts.Token).ConfigureAwait(False)
                End Using
                _state.DownloadedFile = m.InstallerFileName
                _state.DownloadedVersion = m.VersionText
                _state.DownloadedSha256 = m.Sha256
                SaveState()
                Say("ดาวน์โหลดครบ ตรวจ SHA-256 ตรง — พร้อมติดตั้งรุ่น " & m.VersionText)
                SetPhase(UpdatePhase.Ready, "")
                Return True
            Catch ex As Exception
                UpdateDownloader.TryDelete(target & ".part")
                Say("ดาวน์โหลดไม่สำเร็จ: " & ex.Message)
                SetPhase(UpdatePhase.Available, FirstLine(ex.Message))
                Return False
            End Try
        End Function

        ''' <summary>เคยดาวน์โหลดรุ่นนี้ไว้แล้วและไฟล์ยังตรง hash — ไม่โหลดซ้ำ</summary>
        Private Function HasVerifiedDownload(m As UpdateManifest) As Boolean
            Dim p = Path.Combine(_id.UpdateFolder, m.InstallerFileName)
            If Not String.Equals(_state.DownloadedFile, m.InstallerFileName, StringComparison.OrdinalIgnoreCase) Then Return False
            If Not String.Equals(_state.DownloadedSha256, m.Sha256, StringComparison.OrdinalIgnoreCase) Then Return False
            If Not File.Exists(p) Then Return False
            Return UpdateVerifier.CheckFile(p, m).Length = 0
        End Function

        ''' <summary>เปิดโปรแกรมมา: ของที่ดาวน์โหลดค้างไว้ในรอบก่อนยังใช้ได้ไหม (ต้องใหม่กว่ารุ่นที่รันอยู่ — ติดตั้งไปแล้วก็ลบทิ้ง)</summary>
        Private Sub RestoreDownloaded()
            If _state.DownloadedFile.Length = 0 Then Return
            Dim v = UpdateVersions.Parse(_state.DownloadedVersion)
            Dim p = Path.Combine(_id.UpdateFolder, _state.DownloadedFile)
            If v Is Nothing OrElse v <= UpdateVersions.Normalize(_id.CurrentVersion) OrElse Not File.Exists(p) Then
                CleanupDownloads(keep:="")
                _state.DownloadedFile = ""
                _state.DownloadedVersion = ""
                _state.DownloadedSha256 = ""
                SaveState()
            End If
        End Sub

        ''' <summary>ลบไฟล์ติดตั้งเก่าในโฟลเดอร์ update ยกเว้นชื่อที่ระบุ (ไม่แตะ state/log/สคริปต์)</summary>
        Private Sub CleanupDownloads(keep As String)
            Try
                If Not Directory.Exists(_id.UpdateFolder) Then Return
                For Each f In Directory.GetFiles(_id.UpdateFolder)
                    Dim name = Path.GetFileName(f)
                    If Not (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) OrElse name.EndsWith(".part", StringComparison.OrdinalIgnoreCase)) Then Continue For
                    If keep.Length > 0 AndAlso String.Equals(name, keep, StringComparison.OrdinalIgnoreCase) Then Continue For
                    UpdateDownloader.TryDelete(f)
                Next
            Catch
            End Try
        End Sub

        Private Shared Function FirstLine(s As String) As String
            If String.IsNullOrEmpty(s) Then Return ""
            Dim i = s.IndexOfAny(New Char() {ControlChars.Cr, ControlChars.Lf})
            Return If(i < 0, s, s.Substring(0, i))
        End Function

#End Region

#Region "  ข้าม / ติดตั้ง  "

        ''' <summary>ข้ามรุ่นที่พบ (รุ่นบังคับข้ามไม่ได้ — คืน False)</summary>
        Public Function SkipThisVersion() As Boolean
            If _manifest Is Nothing OrElse IsForced Then Return False
            _state.SkippedVersion = _manifest.VersionText
            SaveState()
            Say("ผู้ใช้ข้ามรุ่น " & _manifest.VersionText)
            OnChanged()
            Return True
        End Function

        ''' <summary>
        ''' เริ่มติดตั้ง: ตรวจไฟล์ซ้ำ (hash + ลายเซ็น) → เขียนสคริปต์ → เปิด PowerShell ที่รอให้โปรแกรมนี้ปิด
        ''' คืน "" = เริ่มแล้ว ผู้เรียกต้องปิดโปรแกรมทันที · ไม่ว่าง = ปัญหา ยังไม่ได้ทำอะไร
        ''' </summary>
        ''' <param name="relaunchArgs">อาร์กิวเมนต์ที่จะใช้เปิดโปรแกรมใหม่ (เช่น --tray) — kit เติม --updated-from ให้เอง</param>
        Public Function BeginApply(relaunchArgs As IEnumerable(Of String)) As String
            If _manifest Is Nothing Then Return "ยังไม่พบรุ่นใหม่"
            If _phase <> UpdatePhase.Ready Then Return "ยังดาวน์โหลดไม่ครบ"
            Dim installer = DownloadedPath
            Dim problem = UpdateVerifier.CheckFile(installer, _manifest)
            If problem.Length = 0 Then problem = UpdateVerifier.CheckSignature(installer, _cfg.TrustedThumbprints)
            If problem.Length > 0 Then
                UpdateDownloader.TryDelete(installer)
                _state.DownloadedFile = ""
                _state.DownloadedSha256 = ""
                SaveState()
                Say("ไม่ติดตั้ง — " & problem)
                SetPhase(UpdatePhase.Available, problem)
                Return problem
            End If

            Dim exe = If(String.IsNullOrEmpty(_id.ExecutablePath), Environment.ProcessPath, _id.ExecutablePath)
            If String.IsNullOrEmpty(exe) Then Return "หาไฟล์โปรแกรมที่กำลังรันไม่พบ"

            Dim args As New List(Of String)()
            If relaunchArgs IsNot Nothing Then args.AddRange(relaunchArgs.Where(Function(a) Not String.IsNullOrWhiteSpace(a) AndAlso Not a.StartsWith("--updated-from", StringComparison.OrdinalIgnoreCase)))
            args.Add("--updated-from")
            args.Add(UpdateVersions.Text(_id.CurrentVersion))

            Dim folder = _id.UpdateFolder
            Dim script = Path.Combine(folder, ScriptFileName)
            Dim applyLog = Path.Combine(folder, ApplyLogFileName)
            Dim setupLog = Path.Combine(folder, SetupLogFileName)
            Try
                Directory.CreateDirectory(folder)
                UpdateDownloader.TryDelete(applyLog)
                UpdateDownloader.TryDelete(setupLog)
                File.WriteAllText(script, UpdateApplier.BuildScript(Environment.ProcessId, installer, setupLog, exe, args, applyLog), New UTF8Encoding(True))
            Catch ex As Exception
                Return "เขียนสคริปต์ติดตั้งไม่ได้: " & ex.Message
            End Try

            _state.PendingVersion = _manifest.VersionText
            _state.PendingFromVersion = UpdateVersions.Text(_id.CurrentVersion)
            _state.PendingStartedAt = Date.Now
            SaveState()

            problem = UpdateApplier.Launch(script, folder)
            If problem.Length > 0 Then
                _state.PendingVersion = ""
                _state.PendingFromVersion = ""
                _state.PendingStartedAt = Nothing
                SaveState()
                Say("เปิดตัวติดตั้งไม่ได้: " & problem)
                SetPhase(UpdatePhase.Ready, problem)
                Return problem
            End If
            Say("สั่งติดตั้งรุ่น " & _manifest.VersionText & " แล้ว — โปรแกรมจะปิดและเปิดใหม่เอง (บันทึกที่ " & applyLog & ")")
            SetPhase(UpdatePhase.Applying, "")
            Return ""
        End Function

        ''' <summary>
        ''' เรียกตอนเปิดโปรแกรม: รอบก่อนสั่งติดตั้งไว้หรือไม่ แล้วสำเร็จหรือไม่ (เทียบรุ่นที่รันอยู่กับรุ่นที่สั่งติดตั้ง)
        ''' คืน Nothing เมื่อไม่มีอะไรค้าง · สำเร็จ = ลบไฟล์ติดตั้งทิ้ง
        ''' </summary>
        Public Function ConsumeStartupOutcome() As UpdateOutcome
            If _state.PendingVersion.Length = 0 Then Return Nothing
            Dim pending = UpdateVersions.Parse(_state.PendingVersion)
            Dim result As New UpdateOutcome With {
                .FromVersion = _state.PendingFromVersion,
                .ToVersion = _state.PendingVersion,
                .LogPath = Path.Combine(_id.UpdateFolder, ApplyLogFileName)
            }
            Dim current = UpdateVersions.Normalize(_id.CurrentVersion)
            If pending IsNot Nothing AndAlso current >= pending Then
                result.Succeeded = True
                result.Message = "อัพเดทจากรุ่น " & UpdateVersions.FullText(UpdateVersions.Parse(result.FromVersion)) & " เป็นรุ่น " & UpdateVersions.FullText(current) & " เรียบร้อย"
                CleanupDownloads(keep:="")
                _state.DownloadedFile = ""
                _state.DownloadedVersion = ""
                _state.DownloadedSha256 = ""
            Else
                result.Succeeded = False
                result.Message = "ติดตั้งรุ่น " & UpdateVersions.FullText(pending) & " ไม่สำเร็จ — ยังเป็นรุ่น " & UpdateVersions.FullText(current) &
                                 If(ApplyLogHint(result.LogPath).Length > 0, " (" & ApplyLogHint(result.LogPath) & ")", "")
            End If
            _state.LastApplyResult = result.Message
            _state.LastApplyAt = Date.Now
            _state.PendingVersion = ""
            _state.PendingFromVersion = ""
            _state.PendingStartedAt = Nothing
            SaveState()
            Say(result.Message)
            Return result
        End Function

        ''' <summary>บรรทัดที่บอกสาเหตุใน apply.log (ถ้ามี) เช่น ผู้ใช้กดยกเลิก UAC</summary>
        Private Shared Function ApplyLogHint(logPath As String) As String
            Try
                If Not File.Exists(logPath) Then Return "ไม่มีบันทึกการติดตั้ง"
                Dim lines = File.ReadAllLines(logPath)
                Dim hit = lines.LastOrDefault(Function(l) l.Contains("installer exit") OrElse l.Contains("failed"))
                If hit Is Nothing Then Return ""
                If hit.Contains("canceled by the user", StringComparison.OrdinalIgnoreCase) Then Return "ผู้ใช้ยกเลิกหน้าต่างขอสิทธิ์ผู้ดูแลระบบ"
                Dim i = hit.IndexOf(" "c)
                Return If(i > 0 AndAlso hit.Length > i + 1, hit.Substring(i + 1), hit)
            Catch
                Return ""
            End Try
        End Function

#End Region

        Public Sub Dispose() Implements IDisposable.Dispose
            _disposed = True
        End Sub

    End Class

    ''' <summary>สคริปต์ PowerShell ที่รอโปรแกรมปิด (ไม่ปิดก็บังคับปิด) รันตัวติดตั้งแบบเงียบ แล้วเปิดโปรแกรมใหม่ — อาร์กิวเมนต์ของตัวติดตั้งฝังที่นี่ที่เดียว</summary>
    Public NotInheritable Class UpdateApplier

        Private Sub New()
        End Sub

        ''' <summary>อาร์กิวเมนต์ Inno Setup: เงียบทั้งหมด ไม่รีสตาร์ทเครื่อง เขียนล็อก — ไม่รับจากเซิร์ฟเวอร์</summary>
        Public Shared ReadOnly InstallerArguments As String() = {"/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/NOCANCEL"}

        ''' <summary>รอโปรแกรมเดิมปิดเองนานสุด (วินาที) — เลยเวลานี้สคริปต์บังคับปิดให้ (ผู้ใช้กำหนด 10 ต.ค. 2569) ตัวติดตั้งจะได้ไม่ติดไฟล์ที่ถูกล็อก</summary>
        Public Const WaitExitSeconds As Integer = 120

        Private Shared Function Q(s As String) As String
            Return "'" & If(s, "").Replace("'", "''") & "'"
        End Function

        Public Shared Function BuildScript(pid As Integer, installerPath As String, setupLogPath As String,
                                           exePath As String, exeArgs As IEnumerable(Of String), applyLogPath As String) As String
            Dim sb As New StringBuilder()
            sb.AppendLine("# สคริปต์ติดตั้งรุ่นใหม่ — สร้างโดยโปรแกรมเอง ทุกครั้งที่กดติดตั้ง (AutoUpdate kit)")
            sb.AppendLine("$ErrorActionPreference = 'Continue'")
            sb.AppendLine("$log = " & Q(applyLogPath))
            sb.AppendLine("function Log($m) { Add-Content -LiteralPath $log -Value ((Get-Date).ToString('yyyy-MM-dd HH:mm:ss') + ' ' + $m) -Encoding UTF8 }")
            sb.AppendLine("Log ('start — wait pid " & pid & "')")
            sb.AppendLine("try { Wait-Process -Id " & pid & " -Timeout " & WaitExitSeconds & " -ErrorAction SilentlyContinue } catch {}")
            ' บังคับปิด: โปรแกรมที่ยังค้างอยู่ (ปิดเองไม่ลง หรือรุ่นเดิมที่เปิดจากโฟลเดอร์อื่น) ปิดให้หมดก่อนติดตั้ง — ไม่งั้นไฟล์ .exe ถูกล็อก ติดตั้งทับไม่ได้
            ' (ตัวติดตั้งเองก็มีด่านเดียวกันใน close-running.iss — ตรงนี้ทำก่อนเพื่อให้ apply.log บอกได้ว่าปิดใครไป)
            Dim exeName = Path.GetFileNameWithoutExtension(exePath)
            sb.AppendLine("try {")
            sb.AppendLine("  Get-Process -Name " & Q(exeName) & " -ErrorAction SilentlyContinue | ForEach-Object {")
            sb.AppendLine("    Log ('force close pid ' + $_.Id + ' (' + $_.Path + ')')")
            sb.AppendLine("    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue")
            sb.AppendLine("  }")
            sb.AppendLine("} catch { Log ('force close failed: ' + $_.Exception.Message) }")
            sb.AppendLine("Start-Sleep -Seconds 2")
            sb.AppendLine("$code = -1")
            sb.AppendLine("try {")
            Dim installerArgs = InstallerArguments.Select(Function(a) Q(a)).ToList()
            installerArgs.Add(Q("/LOG=" & setupLogPath))
            sb.AppendLine("  $p = Start-Process -FilePath " & Q(installerPath) & " -ArgumentList @(" & String.Join(", ", installerArgs) & ") -PassThru -Wait")
            sb.AppendLine("  $code = $p.ExitCode")
            sb.AppendLine("  Log ('installer exit ' + $code)")
            sb.AppendLine("} catch { Log ('installer failed: ' + $_.Exception.Message) }")
            sb.AppendLine("Start-Sleep -Seconds 1")
            sb.AppendLine("try {")
            Dim argList = If(exeArgs, Enumerable.Empty(Of String)()).Select(Function(a) Q(a)).ToList()
            If argList.Count > 0 Then
                sb.AppendLine("  Start-Process -FilePath " & Q(exePath) & " -ArgumentList @(" & String.Join(", ", argList) & ")")
            Else
                sb.AppendLine("  Start-Process -FilePath " & Q(exePath))
            End If
            sb.AppendLine("  Log 'relaunched'")
            sb.AppendLine("} catch { Log ('relaunch failed: ' + $_.Exception.Message) }")
            sb.AppendLine("if ($code -eq 0) { try { Remove-Item -LiteralPath " & Q(installerPath) & " -Force -ErrorAction SilentlyContinue } catch {} }")
            sb.AppendLine("Log 'done'")
            Return sb.ToString()
        End Function

        ''' <summary>เปิด PowerShell แบบไม่มีหน้าต่าง แยกจากโปรแกรมนี้ — คืน "" เมื่อเปิดได้</summary>
        Public Shared Function Launch(scriptPath As String, workingFolder As String) As String
            Try
                Dim psi As New Diagnostics.ProcessStartInfo() With {
                    .FileName = "powershell.exe",
                    .Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File """ & scriptPath & """",
                    .UseShellExecute = False,
                    .CreateNoWindow = True,
                    .WorkingDirectory = workingFolder
                }
                Using p = Diagnostics.Process.Start(psi)
                    If p Is Nothing Then Return "เปิด PowerShell ไม่ได้"
                End Using
                Return ""
            Catch ex As Exception
                Return "เปิด PowerShell ไม่ได้: " & ex.Message
            End Try
        End Function

    End Class

End Namespace
