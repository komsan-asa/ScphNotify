Imports System.Globalization
Imports ScphNotify.LaunchLog

''' <summary>
''' ส่ง "ภาพรวมการทำงาน" ของ SCPH Notify เข้าตารางรวมของทุกระบบ (db_log_backup.autoupdate_launch_log)
''' — หน้า Automated-Testing ของ scph-app แสดง (แบบเดียวกับ LAB-Encode / eGFR-Monitor) · ตั้งค่าที่เมนูถาดระบบ › ตารางรวมทุกระบบ
'''
''' โปรแกรมนี้ตรวจผู้ป่วยทุก 5 วินาที — ไม่ส่งทุกรอบ (จะได้แถวหมื่นกว่าแถวต่อวัน) แต่ส่งแถว check "สรุปทุก 5 นาที":
''' ตรวจกี่รอบ เปลี่ยนผู้ป่วยกี่ครั้ง มีข้อผิดพลาดไหม · ต่อฐานข้อมูลไม่ได้ส่งแถว fail ทันที และส่งแถว "กลับมาทำงานต่อ" เมื่อหาย
''' ตัวเขียนจริงอยู่ที่ LaunchLog\OverviewKit.vb และ LaunchLog\MySqlOverviewStore.vb
''' </summary>
Public NotInheritable Class OverviewReporter

    Private Sub New()
    End Sub

    Public Const AppName As String = "ScphNotify"
    Public Const DataFolderName As String = "ScphNotify"
    Private Shared ReadOnly HeartbeatEvery As TimeSpan = TimeSpan.FromMinutes(5)

    Private Shared _service As OverviewService
    Private Shared _monitor As PatientMonitor
    Private Shared _heartbeat As System.Windows.Forms.Timer
    Private Shared _lastChecked As DateTime?
    Private Shared _checks As Integer
    Private Shared _patientChanges As Integer
    Private Shared _errors As Integer
    Private Shared _lastErrorText As String = ""
    Private Shared _inError As Boolean
    Private Shared _windowStart As DateTime = DateTime.Now

    ''' <summary>ตัวส่งภาพรวม (หน้าต่างตั้งค่าใช้ทดสอบ/ดูสถานะ) — สร้างเมื่อเรียก Start</summary>
    Public Shared ReadOnly Property Service As OverviewService
        Get
            Return _service
        End Get
    End Property

    ''' <summary>เริ่มส่ง — เรียกครั้งเดียวตอนแถบแจ้งเตือนเปิด (หลัง Monitor.Start)</summary>
    Public Shared Sub Start(monitor As PatientMonitor)
        If _service IsNot Nothing OrElse monitor Is Nothing Then Return
        _monitor = monitor
        _service = New OverviewService(AppName, AppSession.VersionText, DataFolderName,
                                       Function(c) MySqlOverviewStore.FromConfig(c, AppName))
        Apply()
        AddHandler monitor.Countdown, AddressOf OnCountdown
        AddHandler monitor.StateChanged, AddressOf OnStateChanged
        AddHandler monitor.PatientChanged, AddressOf OnPatientChanged
        _windowStart = DateTime.Now
        _lastChecked = monitor.LastCheckedAt
        _service.Recorder.ProgramStarted("เปิดโปรแกรม · " & ModeText() & " · ตรวจผู้ป่วยทุก " & monitor.IntervalSeconds & " วินาที")
        _heartbeat = New System.Windows.Forms.Timer() With {.Interval = CInt(HeartbeatEvery.TotalMilliseconds)}
        AddHandler _heartbeat.Tick, Sub() SendHeartbeat()
        _heartbeat.Start()
    End Sub

    ''' <summary>ใช้การตั้งค่าปัจจุบัน (เรียกหลังบันทึกจากหน้าต่างตั้งค่า)</summary>
    Public Shared Sub Apply()
        If _service Is Nothing Then Return
        Dim d = _service.Recorder.Details
        d("data_source") = If(AppSession.IsDemo, "demo", "hosxp")
        d("computer") = AppSession.ComputerName
        d("interval_seconds") = If(_monitor Is Nothing, "", _monitor.IntervalSeconds.ToString(CultureInfo.InvariantCulture))
        _service.Apply(AppConfig.Current.Overview)
    End Sub

    ''' <summary>ปิดโปรแกรม: แถวปิดโปรแกรม แล้วรอส่งที่ค้างสักครู่</summary>
    Public Shared Sub Shutdown()
        If _service Is Nothing Then Return
        Try
            _heartbeat?.Stop()
            SendHeartbeat()
            _service.Close(False, "")
        Catch
        End Try
    End Sub

    Private Shared Function ModeText() As String
        Return If(AppSession.IsDemo, "โหมดสาธิต", "ฐานข้อมูล HOSxP") & " · เครื่อง " & AppSession.ComputerName
    End Function

    Private Shared Sub OnCountdown(sender As Object, e As EventArgs)
        Dim m = _monitor
        If m Is Nothing Then Return
        Dim at = m.LastCheckedAt
        If at.HasValue AndAlso (Not _lastChecked.HasValue OrElse at.Value <> _lastChecked.Value) Then
            _lastChecked = at
            _checks += 1
        End If
    End Sub

    Private Shared Sub OnPatientChanged(sender As Object, e As PatientChangedEventArgs)
        _patientChanges += 1
    End Sub

    ''' <summary>ต่อฐานข้อมูลไม่ได้ / อ่านข้อมูลไม่ได้ → fail ทันที (ครั้งเดียวต่อข้อความ) · หายแล้ว → "กลับมาทำงานต่อ"</summary>
    Private Shared Sub OnStateChanged(sender As Object, e As EventArgs)
        Dim m = _monitor
        If m Is Nothing OrElse _service Is Nothing Then Return
        If m.State = MonitorState.Error Then
            _errors += 1
            Dim text = If(m.LastError, "")
            If Not _inError OrElse Not String.Equals(text, _lastErrorText, StringComparison.Ordinal) Then
                _inError = True
                _lastErrorText = text
                _service.Recorder.Note("ตรวจผู้ป่วยไม่ได้ — " & ModeText(), OverviewStatus.Fail, text)
            End If
        ElseIf _inError AndAlso (m.State = MonitorState.Ready OrElse m.State = MonitorState.Waiting) Then
            _inError = False
            _lastErrorText = ""
            _service.Recorder.Note("กลับมาทำงานต่อ — ตรวจผู้ป่วยได้แล้ว · " & ModeText(), OverviewStatus.Success)
        End If
    End Sub

    ''' <summary>แถว check สรุปช่วง 5 นาทีที่ผ่านมา</summary>
    Private Shared Sub SendHeartbeat()
        If _service Is Nothing Then Return
        Dim now = DateTime.Now
        Dim span = now - _windowStart
        Dim round As New OverviewRound With {
            .StartedAt = _windowStart,
            .DurationMs = CInt(Math.Min(Integer.MaxValue, Math.Max(0, span.TotalMilliseconds))),
            .RunBy = OverviewBuilder.RunByTimer,
            .Status = If(_inError, OverviewStatus.Fail, OverviewStatus.Success),
            .ErrorMessage = If(_inError, _lastErrorText, "")
        }
        round.Count("checks", _checks).Count("patient_changes", _patientChanges).Count("errors", _errors)
        Dim n = Function(v As Integer) v.ToString("#,0", CultureInfo.InvariantCulture)
        round.Summary = "สรุป " & Math.Max(1, CInt(Math.Round(span.TotalMinutes))) & " นาที · ตรวจผู้ป่วย " & n(_checks) & " รอบ" &
                        " · เปลี่ยนผู้ป่วย " & n(_patientChanges) & " ครั้ง" & If(_errors > 0, " · ผิดพลาด " & n(_errors) & " ครั้ง", "") &
                        If(_monitor IsNot Nothing AndAlso _monitor.Current IsNot Nothing, " · มีผู้ป่วยบนจอ", " · ไม่มีผู้ป่วยบนจอ")
        _service.Recorder.RoundFinished(round)
        _windowStart = now
        _checks = 0
        _patientChanges = 0
        _errors = 0
    End Sub

End Class
