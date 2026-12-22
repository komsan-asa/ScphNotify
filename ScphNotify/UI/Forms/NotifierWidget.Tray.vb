''' <summary>
''' ถาดระบบและเมนูของโปรแกรม (ส่วนที่ LabEncode ทำใน ShellForm "ถาดระบบ (system tray)")
''' เมนูเดียวใช้ทั้งไอคอนที่ถาดระบบ คลิกขวาที่แถบสถานะ (ทุกคอนโทรลลูกด้วย) และปุ่ม ⋮ บนแถบ — สเปค LrCertify-Auto-Update ทุกโปรแกรมที่มีแถบใช้แบบนี้
''' รายการปรับตามสถานะตอนเปิดเมนู (ApplyMenuState) — เช่น ซ่อนหมดอยู่ = มี "แสดงแถบสถานะ" · ล็อกอินผู้ดูแลอยู่ = "ออกจากระบบ (ชื่อ)"
''' สร้างในโค้ด ไม่ใช่ใน Designer เพราะไอคอนต้องวาดใหม่ตามขนาด DPI และข้อความ/การมองเห็นเปลี่ยนตามสถานะ
''' </summary>
Partial Public Class NotifierWidget

    Private _menu As ContextMenuStrip
    Private _menuOpen As ToolStripMenuItem
    Private _menuShowBar As ToolStripMenuItem
    Private _menuCheckNow As ToolStripMenuItem
    Private _menuInterval As ToolStripMenuItem
    Private _menuLogin As ToolStripMenuItem
    Private _menuOccupational As ToolStripMenuItem
    Private _menuDbConfig As ToolStripMenuItem
    Private _menuOverview As ToolStripMenuItem
    Private _menuMapping As ToolStripMenuItem
    Private _menuResetBar As ToolStripMenuItem
    Private _menuHide As ToolStripMenuItem
    Private _menuExit As ToolStripMenuItem

    ''' <summary>ความถี่ตรวจสอบผู้ป่วยที่เลือกได้จากเมนู (วินาที) — ชุดเดียวกับเมนูเดิม</summary>
    Private Shared ReadOnly IntervalChoices As Integer() = {3, 5, 10, 15, 30, 60}

    ''' <summary>
    ''' สร้างเมนูเดียวของโปรแกรม แล้วผูกกับไอคอนถาดระบบและแถบ (SetMenu) — เรียกครั้งเดียวจาก OnLoad
    ''' ลำดับรายการตามสเปค "ทุกเมนู" (10 ต.ค. 2569): เปิดหน้าต่าง · แสดงแถบ · — · คำสั่งของโปรแกรม · — · เข้าสู่ระบบ · รายการเฉพาะโปรแกรม · อัพเดท · ย้ายแถบ · ซ่อน · ปิดโปรแกรม
    ''' </summary>
    Private Sub BuildTray()
        _menu = New ContextMenuStrip(components) With {.Font = Theme.UiFont(10.0F), .ShowImageMargin = True, .Renderer = New AppMenuRenderer()}
        Dim px = Theme.Scale(_menu, 16)
        _menu.ImageScalingSize = New Size(px, px)

        _menuOpen = New ToolStripMenuItem("เปิดหน้าต่างโปรแกรม") With {.Font = Theme.UiFont(10.0F, FontStyle.Bold)}
        AddHandler _menuOpen.Click, Sub() ShowMainWindow()
        _menu.Items.Add(_menuOpen)

        _menuShowBar = New ToolStripMenuItem("แสดงแถบสถานะ")
        AddHandler _menuShowBar.Click, Sub() ShowWidget()
        _menu.Items.Add(_menuShowBar)

        _menu.Items.Add(New ToolStripSeparator())

        ' โปรแกรมนี้ไม่ใช่ตัวทำงานเป็นรอบ — ช่อง "ทำงานรอบนี้เลย… / หยุดชั่วคราว…" ใช้คำสั่งของโปรแกรมนี้แทน ตำแหน่งและหน้าตาเดียวกัน
        _menuCheckNow = New ToolStripMenuItem("ตรวจสอบผู้ป่วยตอนนี้…")
        AddHandler _menuCheckNow.Click, AddressOf MenuCheckNowClick
        _menu.Items.Add(_menuCheckNow)

        _menuInterval = New ToolStripMenuItem("ตรวจสอบผู้ป่วยทุก…")
        For Each sec In IntervalChoices
            Dim item As New ToolStripMenuItem($"{sec} วินาที") With {.Tag = sec}
            AddHandler item.Click, AddressOf OnIntervalItemClick
            _menuInterval.DropDownItems.Add(item)
        Next
        _menuInterval.DropDown.Font = _menu.Font
        _menuInterval.DropDown.Renderer = _menu.Renderer
        _menu.Items.Add(_menuInterval)

        _menu.Items.Add(New ToolStripSeparator())

        ' โปรแกรมนี้มีล็อกอินผู้ดูแลด้วยบัญชี HOSxP (opduser) — รายการเดียวกับ LrCertify
        _menuLogin = New ToolStripMenuItem("เข้าสู่ระบบ…")
        AddHandler _menuLogin.Click, Sub() MenuLoginClick()
        _menu.Items.Add(_menuLogin)

        ' รายการเฉพาะของ SCPH Notify
        _menuOccupational = New ToolStripMenuItem("ทะเบียนโรคจากการทำงานและ PM2.5")
        AddHandler _menuOccupational.Click, Sub()
                                                ShowMainWindow()
                                                _shell?.Navigate("occupational")
                                            End Sub
        _menu.Items.Add(_menuOccupational)

        _menuDbConfig = New ToolStripMenuItem("ตั้งค่าการเชื่อมต่อฐานข้อมูล…") With {.ShortcutKeyDisplayString = "Ctrl+F6"}
        AddHandler _menuDbConfig.Click, Sub() DbConfigDialog.ShowConfig(DialogOwner())
        _menu.Items.Add(_menuDbConfig)

        ' จับคู่รหัส LAB / ยา / คลินิก ของโรงพยาบาล (ผู้ดูแลระบบ)
        _menuMapping = New ToolStripMenuItem("จับคู่รหัส LAB / ยา / คลินิก…")
        AddHandler _menuMapping.Click, Sub() CodeMappingDialog.ShowMapping(DialogOwner())
        _menu.Items.Add(_menuMapping)

        _menuOverview = New ToolStripMenuItem("ตารางรวมทุกระบบ (Automated-Testing)…")
        AddHandler _menuOverview.Click, Sub() MenuOverviewClick()
        _menu.Items.Add(_menuOverview)

        AddUpdateMenuItem(_menu)

        _menuResetBar = New ToolStripMenuItem("ย้ายแถบกลับมุมขวาบน")
        AddHandler _menuResetBar.Click, Sub() ResetPosition()
        _menu.Items.Add(_menuResetBar)

        _menuHide = New ToolStripMenuItem("ซ่อนไว้ที่ถาดระบบ")
        AddHandler _menuHide.Click, Sub() HideToTray()
        _menu.Items.Add(_menuHide)

        _menuExit = New ToolStripMenuItem("ปิดโปรแกรม (หยุดทำงาน)…") With {.Tag = AppMenuRenderer.DangerTag}
        AddHandler _menuExit.Click, Sub() ExitApplication()
        _menu.Items.Add(_menuExit)

        AddHandler _menu.Opening, Sub() ApplyMenuState()
        ApplyMenuState()

        trayIcon.Icon = AppSession.AppIcon
        trayIcon.Text = If(AppSession.IsDemo, "SCPH Notify (โหมดสาธิต)", "SCPH Notify")
        trayIcon.ContextMenuStrip = _menu
        SetMenu(_menu)
    End Sub

    ''' <summary>เมนูเดียวกับไอคอนที่ถาดระบบ — คลิกขวาที่แถบ (ทุกคอนโทรลลูกด้วย) หรือกดปุ่ม ⋮ (แบบ CompactBar.SetMenu ของ LabEncode)</summary>
    Public Sub SetMenu(menu As ContextMenuStrip)
        _menu = menu
        ContextMenuStrip = menu
        For Each c As Control In Controls
            c.ContextMenuStrip = menu
        Next
        For Each c As Control In flpChips.Controls
            c.ContextMenuStrip = menu
        Next
    End Sub

    ''' <summary>ปุ่ม ⋮ — เมนูโผล่ใต้ปุ่ม</summary>
    Public Sub ShowMenu()
        If _menu Is Nothing Then Return
        _menu.Show(btnMenu, New Point(0, btnMenu.Height + S(2)))
    End Sub

    ''' <summary>ปรับรายการเมนูตามสถานะตอนนี้ และวาดไอคอนใหม่ตามสีของธีมและ DPI (แบบ LabEncode/LrCertify)</summary>
    Private Sub ApplyMenuState()
        If _menu Is Nothing OrElse _menuOpen Is Nothing Then Return
        Dim anyShown = Me.AnyShown
        Dim mon = Monitor

        ' ซ่อนหมดอยู่ สิ่งที่ผู้ใช้ต้องการคือเรียกแถบกลับมา · เห็นอยู่แล้ว = ซ่อนลงถาดระบบได้
        _menuShowBar.Visible = Not anyShown
        _menuResetBar.Visible = Visible
        _menuHide.Visible = anyShown

        _menuCheckNow.Enabled = mon IsNot Nothing AndAlso Not mon.IsBusy
        If mon IsNot Nothing Then
            _menuInterval.Text = $"ตรวจสอบผู้ป่วยทุก {mon.IntervalSeconds} วินาที"
            For Each item In _menuInterval.DropDownItems.OfType(Of ToolStripMenuItem)()
                item.Checked = CInt(item.Tag) = mon.IntervalSeconds
            Next
        End If

        Dim admin = AppSession.IsAdminSignedIn
        _menuLogin.Text = If(admin, "ออกจากระบบ (" & AppSession.AdminUser.LoginName & ")", "เข้าสู่ระบบ…")

        ' ซ่อนเมนูทะเบียนเมื่อปิดระบบคัดกรองโรคจากการทำงานในหน้าตั้งค่า
        _menuOccupational.Visible = AppSession.Display.EnableOccupational

        RefreshUpdateMenu()

        Dim px = _menu.ImageScalingSize.Height
        Dim icon = Theme.TextSecondary
        SetMenuIcon(_menuOpen, IconKind.External, px, icon)
        SetMenuIcon(_menuShowBar, IconKind.Eye, px, icon)
        SetMenuIcon(_menuCheckNow, IconKind.Refresh, px, icon)
        SetMenuIcon(_menuInterval, IconKind.Clock, px, icon)
        SetMenuIcon(_menuLogin, If(admin, IconKind.Logout, IconKind.User), px, icon)
        SetMenuIcon(_menuOccupational, IconKind.Briefcase, px, icon)
        SetMenuIcon(_menuDbConfig, IconKind.Database, px, icon)
        SetMenuIcon(_menuMapping, IconKind.Filter, px, icon)
        SetMenuIcon(_menuOverview, IconKind.Table, px, icon)
        If _menuUpdate IsNot Nothing Then SetMenuIcon(_menuUpdate, IconKind.Download, px, icon)
        SetMenuIcon(_menuResetBar, IconKind.ChevronUp, px, icon)
        SetMenuIcon(_menuHide, IconKind.Minimize, px, icon)
        SetMenuIcon(_menuExit, IconKind.Power, px, Theme.Danger)
    End Sub

    Private Shared Sub SetMenuIcon(item As ToolStripMenuItem, glyph As IconKind, px As Integer, c As Color)
        Dim old = item.Image
        item.Image = AppMenuRenderer.Icon(glyph, px, c)
        old?.Dispose()
    End Sub

    '──────────────── คำสั่งในเมนู ────────────────

    ''' <summary>"ตรวจสอบผู้ป่วยตอนนี้…" — ตรวจการเรียกผู้ป่วยทันทีไม่รอครบรอบ (โหลดข้อมูลผู้ป่วยคนเดิมใหม่ด้วย)</summary>
    Private Async Sub MenuCheckNowClick(sender As Object, e As EventArgs)
        Dim mon = Monitor
        If mon Is Nothing OrElse mon.IsBusy Then Return
        Try
            Await mon.RefreshAsync(True)
        Catch ex As Exception
            ErrorDialog.ShowError(DialogOwner(), "ตรวจสอบผู้ป่วยไม่สำเร็จ", ex)
        End Try
    End Sub

    Private Sub OnIntervalItemClick(sender As Object, e As EventArgs)
        Dim sec = CInt(DirectCast(sender, ToolStripMenuItem).Tag)
        Monitor.IntervalSeconds = sec
        AppConfig.Current.RefreshSeconds = sec
        TrySaveConfig()
        AppSession.NotifySettingsChanged()
    End Sub

    ''' <summary>
    ''' เข้าสู่ระบบ / ออกจากระบบผู้ดูแลจากเมนู — เข้าสู่ระบบแล้วเปิดเมนูซ้ำที่เดิม ผู้ใช้จะได้ไม่ต้องคลิกใหม่ (แบบ LrCertify)
    ''' </summary>
    Private Sub MenuLoginClick()
        If AppSession.IsAdminSignedIn Then
            AppSession.SignOutAdmin()
            Return
        End If
        Dim where = Cursor.Position
        If Not AdminLoginDialog.SignIn(DialogOwner()) Then Return
        BeginInvoke(New MethodInvoker(Sub()
                                          If _menu IsNot Nothing AndAlso Not IsDisposed Then _menu.Show(where)
                                      End Sub))
    End Sub

    ''' <summary>ตารางรวมทุกระบบ (Automated-Testing) — ตั้งค่าการส่งภาพรวม ต้องล็อกอินผู้ดูแลเหมือนหน้าตั้งค่าฐานข้อมูล</summary>
    Private Sub MenuOverviewClick()
        Dim owner = DialogOwner()
        If Not AdminGate.Require(owner) Then Return
        Using d As New LaunchLog.OverviewSettingsDialog(AppConfig.Current.Overview, OverviewReporter.Service)
            If owner Is Nothing Then
                d.StartPosition = FormStartPosition.CenterScreen
                d.TopMost = True
            End If
            If d.ShowDialog(owner) = DialogResult.OK Then
                AppConfig.Current.Overview = d.Result
                TrySaveConfig()
                OverviewReporter.Apply()
            End If
        End Using
    End Sub

    '──────────────── ไอคอนถาดระบบ ────────────────

    ''' <summary>ดับเบิลคลิกที่ไอคอน = เรียกหน้าตาปัจจุบันกลับมา (หน้าต่างหลักถ้าเปิดอยู่ ไม่งั้นแถบสถานะ)</summary>
    Private Sub trayIcon_DoubleClick(sender As Object, e As EventArgs) Handles trayIcon.DoubleClick
        ShowCurrentFace()
    End Sub

    ''' <summary>คลิกที่ balloon = เปิดหน้าต่างโปรแกรม</summary>
    Private Sub trayIcon_BalloonTipClicked(sender As Object, e As EventArgs) Handles trayIcon.BalloonTipClicked
        ShowMainWindow()
    End Sub

End Class
