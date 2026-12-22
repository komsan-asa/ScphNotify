Imports ScphNotify.AutoUpdate

''' <summary>
''' ส่วนอัพเดทออนไลน์ของแถบสถานะ (AutoUpdate kit) — ตรวจหลังเปิด 20 วินาทีแล้วทุก checkEveryMinutes (ค่าเริ่มต้น 4 ชั่วโมง)
''' พบรุ่นใหม่: แถบหรือหน้าต่างหลักแสดงอยู่และไม่มีกล่องอื่นเปิดค้าง = กล่องถาม · ซ่อนอยู่ = balloon + เมนู "ติดตั้งรุ่นใหม่ x.y.z"
''' กดติดตั้ง = ปิดโปรแกรม (ไม่ถามซ้ำ) แล้วสคริปต์ของ kit ติดตั้งแบบเงียบและเปิดโปรแกรมใหม่ให้ (--updated-from &lt;รุ่นเก่า&gt;)
''' เหตุการณ์ของ UpdateService มาจากเธรดเบื้องหลัง — แตะคอนโทรลหลัง BeginInvoke เท่านั้น
''' (แบบเดียวกับ GraviSafeX Forms\dialogMain.Update.vb และ LabEncode ShellForm.Update.vb)
''' </summary>
Partial Public Class NotifierWidget

    Private _menuUpdate As ToolStripMenuItem
    Private _updateTickCount As Integer
    Private _updateFirstTickDone As Boolean
    Private _updatePromptedKey As String = ""
    Private _updateBalloonKey As String = ""
    Private _updateDialogOpen As Boolean
    Private _updatesAttached As Boolean

    ''' <summary>รายการบนเมนู — เรียกจาก BuildTray ตามลำดับของสเปค (ก่อน "ย้ายแถบกลับมุมขวาบน")</summary>
    Private Sub AddUpdateMenuItem(menu As ContextMenuStrip)
        _menuUpdate = New ToolStripMenuItem("ตรวจหารุ่นใหม่…")
        AddHandler _menuUpdate.Click, AddressOf MenuUpdateClick
        menu.Items.Add(_menuUpdate)
    End Sub

    ''' <summary>ผูกกับ UpdateService และรายงานผลการติดตั้งรอบก่อน — เรียกจาก OnLoad หลัง BuildTray</summary>
    Private Sub AttachUpdates()
        AppUpdate.Init()
        Dim u = AppUpdate.Service
        If u Is Nothing OrElse _updatesAttached Then
            RefreshUpdateMenu()
            Return
        End If
        _updatesAttached = True
        AddHandler u.Changed, AddressOf UpdatesChanged
        RefreshUpdateMenu()

        Dim outcome = u.ConsumeStartupOutcome()
        If outcome IsNot Nothing Then
            If outcome.Succeeded Then
                ShowBalloon("อัพเดทโปรแกรมแล้ว", outcome.Message, ToolTipIcon.Info, 8000)
            Else
                ShowBalloon("อัพเดทโปรแกรมไม่สำเร็จ", outcome.Message & Environment.NewLine & "ดูรายละเอียดที่เมนู ⋮ → ตรวจหารุ่นใหม่…", ToolTipIcon.Warning, 15000)
            End If
        End If
    End Sub

    Private Sub DetachUpdates()
        Dim u = AppUpdate.Service
        If u IsNot Nothing AndAlso _updatesAttached Then RemoveHandler u.Changed, AddressOf UpdatesChanged
        _updatesAttached = False
    End Sub

    ''' <summary>เรียกจาก OnCountdown ทุกวินาที — ครั้งแรกส่งให้ kit 20 วินาทีหลังเปิด (ตรวจทุกครั้งที่เปิดโปรแกรมใหม่)
    ''' จากนั้นทุก 60 วินาที (kit ตัดสินเองว่าถึงรอบ checkEveryMinutes หรือยัง)</summary>
    Private Sub UpdateTick()
        _updateTickCount += 1
        Dim due = If(_updateFirstTickDone, 60, UpdateService.FirstCheckDelaySeconds + 1)
        If _updateTickCount < due Then Return
        _updateTickCount = 0
        _updateFirstTickDone = True
        Dim u = AppUpdate.Service
        If u Is Nothing Then Return
        Dim t = u.TickAsync(Date.Now)
        t.ContinueWith(Sub(x) AppUpdate.Log("ตรวจรุ่นใหม่ล้มเหลว: " & x.Exception.GetBaseException().Message),
                       Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted)
        ' รุ่นบังคับที่ยังไม่ได้ถาม (ตอนพบมีกล่องอื่นเปิดค้าง) ถามซ้ำเมื่อว่าง
        MaybePromptUpdate()
    End Sub

    Private Sub UpdatesChanged(sender As Object, e As EventArgs)
        If IsDisposed OrElse Not IsHandleCreated Then Return
        Try
            BeginInvoke(New MethodInvoker(Sub()
                                              If IsDisposed Then Return
                                              RefreshUpdateMenu()
                                              MaybePromptUpdate()
                                          End Sub))
        Catch
        End Try
    End Sub

    ''' <summary>ข้อความ/สถานะของรายการเมนูตามสถานะอัพเดทตอนนี้ (เรียกทุกครั้งที่เปิดเมนูด้วย)</summary>
    Private Sub RefreshUpdateMenu()
        If _menuUpdate Is Nothing Then Return
        Dim u = AppUpdate.Service
        If u Is Nothing Then
            _menuUpdate.Text = "ตรวจหารุ่นใหม่…"
            _menuUpdate.Enabled = True
            _menuUpdate.Font = _menu.Font
            Return
        End If
        Dim m = u.Manifest
        Select Case u.Phase
            Case UpdatePhase.Ready
                _menuUpdate.Text = "ติดตั้งรุ่นใหม่ " & m.FullVersionText & If(u.IsForced, " (ต้องติดตั้ง)", "")
                _menuUpdate.Enabled = True
                _menuUpdate.Font = _menuOpen.Font
            Case UpdatePhase.Downloading
                _menuUpdate.Text = u.StatusText()
                _menuUpdate.Enabled = False
                _menuUpdate.Font = _menu.Font
            Case UpdatePhase.Available
                _menuUpdate.Text = "ดาวน์โหลดรุ่นใหม่ " & m.FullVersionText
                _menuUpdate.Enabled = True
                _menuUpdate.Font = _menuOpen.Font
            Case UpdatePhase.Checking, UpdatePhase.Applying
                _menuUpdate.Text = u.StatusText()
                _menuUpdate.Enabled = False
                _menuUpdate.Font = _menu.Font
            Case Else
                _menuUpdate.Text = "ตรวจหารุ่นใหม่…"
                _menuUpdate.Enabled = True
                _menuUpdate.Font = _menu.Font
        End Select
    End Sub

    ''' <summary>
    ''' พบรุ่นใหม่ที่พร้อม (หรือรอกดดาวน์โหลดเมื่อปิด autoDownload) — ถามครั้งเดียวต่อรุ่นต่อการเปิดโปรแกรม
    ''' รุ่นบังคับถามทุกครั้งที่ว่าง · ซ่อนอยู่หรือมีกล่องอื่นเปิดค้าง (เช่น กล่องคัดกรองโรคจากการทำงาน) = balloon ครั้งเดียวต่อรุ่น
    ''' </summary>
    Private Sub MaybePromptUpdate()
        Dim u = AppUpdate.Service
        If u Is Nothing OrElse Not u.HasUpdate OrElse u.Manifest Is Nothing Then Return
        Dim ready = u.Phase = UpdatePhase.Ready OrElse (u.Phase = UpdatePhase.Available AndAlso Not u.Config.AutoDownload)
        If Not ready Then Return
        Dim key = u.Manifest.VersionText   ' คีย์เทียบ (3 หลัก) — ข้อความที่แสดงใช้ FullVersionText

        Dim canAsk = AnyShown AndAlso Not _updateDialogOpen AndAlso Not _occupationalOpen
        If canAsk Then
            If key <> _updatePromptedKey OrElse u.IsForced Then
                _updatePromptedKey = key
                ShowUpdateDialog()
            End If
        ElseIf Not AnyShown AndAlso key <> _updateBalloonKey Then
            _updateBalloonKey = key
            ShowBalloon("มีรุ่นใหม่ " & u.Manifest.FullVersionText & " ของ " & AppUpdate.ProductName,
                        If(u.IsForced, "ต้องติดตั้งก่อนใช้งานต่อ — ", "") & "คลิกขวาที่ไอคอน → ติดตั้งรุ่นใหม่ (โปรแกรมปิดและเปิดใหม่เอง)",
                        If(u.IsForced, ToolTipIcon.Warning, ToolTipIcon.Info), 15000)
        End If
    End Sub

    Private Sub ShowUpdateDialog()
        Dim u = AppUpdate.Service
        If u Is Nothing Then Return
        _updateDialogOpen = True
        Try
            Dim owner = DialogOwner()
            Using d As New UpdateDialog(u)
                If owner Is Nothing Then
                    d.StartPosition = FormStartPosition.CenterScreen
                    d.TopMost = True
                End If
                Select Case d.ShowDialog(owner)
                    Case DialogResult.Yes
                        If u.Phase = UpdatePhase.Ready Then
                            InstallUpdateNow()
                        Else
                            ' ยังไม่ได้ดาวน์โหลด (autoDownload ปิด) — โหลดก่อน พร้อมแล้วกล่องนี้ขึ้นอีกครั้ง
                            _updatePromptedKey = ""
                            StartDownload()
                        End If
                    Case DialogResult.Ignore
                        u.SkipThisVersion()
                        ShowBalloon(AppUpdate.ProductName, "ข้ามรุ่น " & u.Manifest.FullVersionText & " — ตรวจใหม่ได้ที่เมนู ⋮ → ตรวจหารุ่นใหม่…", ToolTipIcon.Info, 6000)
                    Case Else
                        ' ไว้ทีหลัง: ไม่ถามซ้ำจนกว่าจะเปิดโปรแกรมใหม่ (เมนูยังมีให้กด)
                End Select
            End Using
        Finally
            _updateDialogOpen = False
        End Try
        RefreshUpdateMenu()
    End Sub

    Private Sub StartDownload()
        Dim u = AppUpdate.Service
        If u Is Nothing Then Return
        Dim t = u.DownloadAsync()
        t.ContinueWith(Sub(x) AppUpdate.Log("ดาวน์โหลดรุ่นใหม่ล้มเหลว: " & x.Exception.GetBaseException().Message),
                       Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted)
    End Sub

    ''' <summary>เมนู "ตรวจหารุ่นใหม่…" / "ดาวน์โหลดรุ่นใหม่" / "ติดตั้งรุ่นใหม่" — ทำตามสถานะตอนนั้น</summary>
    Private Sub MenuUpdateClick(sender As Object, e As EventArgs)
        Dim u = AppUpdate.Service
        If u Is Nothing Then
            ErrorDialog.ShowMessage(DialogOwner(), "ระบบอัพเดทยังไม่พร้อม",
                                    "สร้างตัวจัดการอัพเดทไม่ได้ — ดูบันทึกที่ " & IO.Path.Combine(AppUpdate.DataFolder, "update", "update.log"))
            Return
        End If
        Select Case u.Phase
            Case UpdatePhase.Ready
                If AnyShown Then
                    ShowUpdateDialog()
                Else
                    InstallUpdateNow()
                End If
            Case UpdatePhase.Available
                StartDownload()
            Case UpdatePhase.Checking, UpdatePhase.Downloading, UpdatePhase.Applying
                ' กำลังทำอยู่
            Case Else
                ' หน้าสถานะ/ตั้งค่า — เปิดมาแล้วตรวจรุ่นใหม่ให้ทันที (ทำตามที่ชื่อเมนูบอก)
                _updatePromptedKey = ""
                Dim owner = DialogOwner()
                Using f As New UpdateStatusDialog(Me, checkOnOpen:=True)
                    If owner Is Nothing Then f.TopMost = True
                    f.ShowDialog(owner)
                End Using
                RefreshUpdateMenu()
        End Select
    End Sub

    ''' <summary>สั่งติดตั้งแล้วปิดโปรแกรม (ไม่ถามยืนยันซ้ำ) — เปิดใหม่แบบเดิม (โหมดสาธิตก็เปิดเป็นโหมดสาธิต)</summary>
    Public Sub InstallUpdateNow()
        Dim u = AppUpdate.Service
        If u Is Nothing Then Return
        Dim args = If(AppSession.IsDemo, New String() {"--demo"}, New String() {})
        Dim problem = u.BeginApply(args)
        If problem.Length > 0 Then
            If AnyShown Then
                ErrorDialog.ShowMessage(DialogOwner(), "ติดตั้งรุ่นใหม่ไม่ได้", problem)
            Else
                ShowBalloon("ติดตั้งรุ่นใหม่ไม่ได้", problem, ToolTipIcon.Error, 10000)
            End If
            RefreshUpdateMenu()
            Return
        End If
        AppUpdate.Log("ปิดโปรแกรมเพื่อติดตั้งรุ่น " & u.Manifest.FullVersionText)
        ExitApplication(confirm:=False)
    End Sub

    ''' <summary>balloon ที่ไอคอนถาดระบบ (ใช้ได้ทั้งตอนแถบแสดงและซ่อน)</summary>
    Private Sub ShowBalloon(title As String, text1 As String, icon As ToolTipIcon, timeoutMs As Integer)
        If trayIcon Is Nothing OrElse _exited Then Return
        Try
            trayIcon.Visible = True
            trayIcon.ShowBalloonTip(timeoutMs, title, text1, icon)
        Catch
        End Try
    End Sub

End Class
