''' <summary>
''' โหลด "ที่ต้องคัดกรองในปี" ครั้งเดียวต่อผู้ป่วย แล้วใช้ร่วมกันระหว่างตัวเลขบนเมนูด้านซ้ายกับหน้า ScreeningPage
''' (ไม่ต้องยิงคำสั่งซ้ำสองรอบ) · ผลใหม่มาเมื่อไรจะยิง Updated ให้เมนูอัปเดตตัวเลข
''' เรียกจาก UI thread เท่านั้น (ผลและ event กลับมาบน UI thread)
''' </summary>
Public NotInheritable Class ScreeningService

    Private Sub New()
    End Sub

    Private Shared _key As String = ""
    Private Shared _task As Task(Of YearScreening)

    ''' <summary>เกิดเมื่อตรวจเสร็จ — sender = HN ของผู้ป่วยที่ตรวจ</summary>
    Public Shared Event Updated As EventHandler(Of ScreeningUpdatedEventArgs)

    Public Shared Function GetAsync(snap As PatientSnapshot, Optional force As Boolean = False) As Task(Of YearScreening)
        ' รวมเรื่องที่เปิดไว้ในหน้าตั้งค่าไว้ในกุญแจด้วย — เปลี่ยนการตั้งค่าแล้วตรวจใหม่เอง
        Dim prefs = AppSession.Display
        Dim sig = String.Concat(DisplayPreferences.AlertKeys.Select(Function(k) If(prefs Is Nothing OrElse prefs.AlertEnabled(k), "1", "0")))
        Dim key = $"{snap.Hn}|{snap.LoadedAt.Ticks}|{sig}"
        If Not force AndAlso key = _key AndAlso _task IsNot Nothing AndAlso Not _task.IsFaulted AndAlso Not _task.IsCanceled Then Return _task
        _key = key
        _task = LoadAsync(snap.Hn)
        Return _task
    End Function

    Private Shared Async Function LoadAsync(hn As String) As Task(Of YearScreening)
        Dim repo = AppSession.Repository
        Dim user = ""
        Try
            user = Await repo.GetLoginOnComputerAsync(AppSession.ComputerName)
        Catch
            user = ""
        End Try
        Dim prefs = AppSession.Display
        Dim result = Await repo.GetYearScreeningAsync(hn, user, Function(key) prefs Is Nothing OrElse prefs.AlertEnabled(key))
        RaiseEvent Updated(Nothing, New ScreeningUpdatedEventArgs(hn, result))
        Return result
    End Function

    ''' <summary>ล้างผลที่จำไว้ — ใช้เมื่อเปลี่ยนการตั้งค่าการแจ้งเตือน ครั้งถัดไปตรวจใหม่ตามเรื่องที่เปิดไว้</summary>
    Public Shared Sub Invalidate()
        _key = ""
        _task = Nothing
    End Sub

    ''' <summary>จำนวนเรื่องที่ต้องทำ / มีข้อความแจ้ง</summary>
    Public Shared Function PendingCount(r As YearScreening) As Integer
        If r Is Nothing Then Return 0
        Return r.Checks.Where(Function(c) c.Status = ScreeningStatus.Due OrElse c.Status = ScreeningStatus.Notice).Count()
    End Function

End Class

Public Class ScreeningUpdatedEventArgs
    Inherits EventArgs
    Public Sub New(hn As String, result As YearScreening)
        Me.Hn = hn
        Me.Result = result
    End Sub
    Public ReadOnly Property Hn As String
    Public ReadOnly Property Result As YearScreening
End Class
