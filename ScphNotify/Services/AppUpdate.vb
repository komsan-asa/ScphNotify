Imports System.IO
Imports System.Reflection
Imports ScphNotify.AutoUpdate

''' <summary>
''' อัพเดทออนไลน์ของโปรแกรมนี้ (AutoUpdate kit — ต้นฉบับ D:\VB Code 2026\_shared\AutoUpdate แก้ที่นั่นแล้ว sh sync.sh)
''' สร้างครั้งเดียวตอนเปิดโปรแกรม แถบสถานะ (NotifierWidget.Update.vb) และหน้าสถานะ/ตั้งค่า (UpdateStatusDialog) เรียกผ่านที่นี่
''' (แบบเดียวกับ GraviSafeX Modules\AppUpdate.vb — โปรแกรมโปรเจกต์เดียว ไม่มีชั้น Core/UI แยก)
'''
''' โฟลเดอร์บนเซิร์ฟเวอร์ = ชื่อโฟลเดอร์โปรเจกต์: https://scph-app.moph.go.th/update-online/ScphNotify/version.json
''' ไฟล์ที่ดาวน์โหลดและ state.json อยู่ %LOCALAPPDATA%\ScphNotify\update\ (โฟลเดอร์เดียวกับ settings.json ของผู้ใช้)
''' </summary>
Public NotInheritable Class AppUpdate

    Private Sub New()
    End Sub

    ''' <summary>ชื่อโฟลเดอร์ของโปรแกรมบนเซิร์ฟเวอร์อัพเดท (update-online/&lt;ชื่อนี้&gt;/) = ชื่อโฟลเดอร์โปรเจกต์</summary>
    Public Const UpdateFolderName As String = "ScphNotify"

    ''' <summary>ชื่อที่แสดงในกล่อง "มีรุ่นใหม่" และ balloon</summary>
    Public Const ProductName As String = "SCPH Notify"

    Private Shared _service As UpdateService

    ''' <summary>ตัวจัดการอัพเดท — Nothing ก่อนเรียก Init (หรือสร้างไม่สำเร็จ ดู update.log)</summary>
    Public Shared ReadOnly Property Service As UpdateService
        Get
            Return _service
        End Get
    End Property

    ''' <summary>แหล่งข้อมูลแทนเว็บ (ชุดทดสอบตั้งเป็นแหล่งออฟไลน์ก่อนเปิดหน้าจอ) — Nothing = เว็บ + โฟลเดอร์สำรองตามปกติ</summary>
    Public Shared Property DefaultUpdateSource As IUpdateSource

    ''' <summary>โฟลเดอร์ข้อมูลของโปรแกรม (%LOCALAPPDATA%\ScphNotify) — kit ใช้โฟลเดอร์ย่อย update\ ข้างใน</summary>
    Public Shared ReadOnly Property DataFolder As String
        Get
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), UpdateFolderName)
        End Get
    End Property

    ''' <summary>ข้อมูลของโปรแกรมนี้สำหรับ kit — รุ่นจาก assembly (ตั้งที่ &lt;Version&gt; ใน .vbproj ที่เดียว)</summary>
    Public Shared Function IdentityForThisApp() As UpdateIdentity
        Dim v = Assembly.GetExecutingAssembly().GetName().Version
        If v Is Nothing Then v = New Version(0, 0, 0, 0)
        Return New UpdateIdentity With {
            .AppFolder = UpdateFolderName,
            .ProductName = ProductName,
            .CurrentVersion = v,
            .DataFolder = DataFolder
        }
    End Function

    ''' <summary>
    ''' สร้างตัวจัดการจากค่าใน appsettings.json (อ่านไฟล์ไม่ได้ก็ใช้ค่าเริ่มต้นของ kit — การอัพเดทต้องทำงานได้แม้ตั้งค่าพัง)
    ''' เรียกครั้งเดียวหลัง AppConfig.Load
    ''' </summary>
    Public Shared Sub Init()
        If _service IsNot Nothing Then Return
        Try
            Dim cfg = If(AppConfig.Current.Update IsNot Nothing, AppConfig.Current.Update.Clone(), New UpdateConfig())
            _service = New UpdateService(cfg, IdentityForThisApp(), DefaultUpdateSource) With {.Log = AddressOf Log}
        Catch ex As Exception
            Log("สร้างตัวจัดการอัพเดทไม่ได้: " & ex.Message)
        End Try
    End Sub

    ''' <summary>หลังบันทึกหน้าตั้งค่า — ให้ kit ใช้ค่าใหม่ทันทีโดยไม่ต้องเปิดโปรแกรมใหม่</summary>
    Public Shared Sub ApplyConfig()
        If _service Is Nothing OrElse AppConfig.Current.Update Is Nothing Then Return
        _service.ApplyConfig(AppConfig.Current.Update.Clone())
    End Sub

    Public Shared Sub Shutdown()
        If _service Is Nothing Then Return
        _service.Dispose()
    End Sub

    ''' <summary>ล็อกของการอัพเดท (%LOCALAPPDATA%\ScphNotify\update\update.log) — โปรแกรมนี้ไม่มีระบบล็อกกลาง จึงเขียนไฟล์เล็ก ๆ ไว้ดูตอนมีปัญหา</summary>
    Public Shared Sub Log(message As String)
        Try
            Dim dir = Path.Combine(DataFolder, "update")
            Directory.CreateDirectory(dir)
            Dim file1 = Path.Combine(dir, "update.log")
            ' ไฟล์โตเกิน 1 MB เริ่มใหม่ (เก็บไว้ดูเหตุการณ์ล่าสุดก็พอ)
            If File.Exists(file1) AndAlso New FileInfo(file1).Length > 1024L * 1024 Then File.Delete(file1)
            File.AppendAllText(file1, Date.Now.ToString("yyyy-MM-dd HH:mm:ss") & "  " & If(message, "") & Environment.NewLine, Text.Encoding.UTF8)
        Catch
            ' เขียนล็อกไม่ได้ไม่ใช่เรื่องใหญ่
        End Try
    End Sub

End Class
