''' <summary>
''' แถบสถานะมุมขวาบน (แทน dialogMain เดิม) — หน้าตาหลักของโปรแกรม แบบเดียวกับ CompactBar ของ LabEncode / LrCertify
''' - แสดงผู้ป่วยที่ถูกเรียกที่เครื่องนี้ + ป้ายแจ้งเตือนสำคัญ · คลิก/ดับเบิลคลิก = เปิดหน้าต่างหลัก · ลากเพื่อย้ายตำแหน่ง
''' - เมนูคลิกขวา / ปุ่ม ⋮ / ไอคอนถาดระบบ = เมนูเดียวกัน (สร้างใน NotifierWidget.Tray.vb)
''' - ปุ่ม × หรือ Alt+F4 = ซ่อนไว้ที่ถาดระบบ โปรแกรมยังเฝ้ารอการเรียกผู้ป่วยต่อ · ปิดจริงจากเมนู "ปิดโปรแกรม (หยุดทำงาน)…" เท่านั้น
'''
''' สเปคขนาดแถบสถานะ (ผู้ใช้กำหนด 10 ต.ค. 2569 — ทุกโปรแกรมในชุด):
''' - กว้าง 518 พิกเซลจริงคงที่ทุกจอ ไม่สเกลตาม DPI และไม่ยืดตามข้อความ — ข้อความยาวเกินช่องให้วิ่ง (MarqueeText) ป้ายที่ล้นให้ยุบเป็น "+N"
''' - สูง 52 · จุดสถานะ 10 · ไอคอน 32 · วงแหวน 28 · ปุ่ม 28 (และระยะ/มุมโค้ง) สเกลตาม DPI อย่างเดียวด้วย Theme.ScaleDpi
''' - TopMost — ลอยอยู่บนสุดเหนือทุกโปรแกรม (ผู้ใช้ขอ 18 ธ.ค. 2569 · เดิม 10 ต.ค. 2569 ให้หน้าต่างอื่นทับได้)
''' </summary>
Public Class NotifierWidget

    Private _allowClose As Boolean
    Private _exited As Boolean
    Private _shell As MainShell
    Private _dragOrigin As Point
    Private _formOrigin As Point
    Private _mouseDown As Boolean
    Private _dragged As Boolean
    Private _flash As Integer
    Private _occupationalOpen As Boolean
    Private _balloonShown As Boolean
    Private _lastVn As String = Nothing
    Private _placed As Boolean

    ' ป้ายแจ้งเตือนบนแถบ — สร้างใน UpdatePatient จัดให้พอดีช่องใน LayoutBar (FitChips)
    Private ReadOnly _alertChips As New List(Of StatusChip)
    Private ReadOnly _alertTexts As New List(Of String)
    Private _moreChip As StatusChip

    ''' <summary>ตัวเลื่อนข้อความวิ่ง — เดินเฉพาะตอนแถบแสดงอยู่และมีข้อความยาวเกินช่อง</summary>
    Private _marquee As System.Windows.Forms.Timer

    ' ---- ขนาด เป็นพิกเซลที่ 96 DPI (ตอนใช้คูณตาม DPI ด้วย S) ----

    ''' <summary>ความสูงแถวหลัก เท่าแถบของทุกโปรแกรมในชุด</summary>
    Private Const RowHeight As Integer = 52
    ''' <summary>ความกว้างแถบ คงที่ 518 พิกเซลจริงทุกจอ ไม่สเกลตาม DPI/ตัวอักษร (ผู้ใช้กำหนด 10 ต.ค. 2569 — ทุกโปรแกรมในชุดเท่ากัน)</summary>
    Private Const FixedCardWidth As Integer = 518
    ''' <summary>รัศมีมุม = ค่าเดียวกับมุมหน้าต่าง Windows 11 (8px) เพื่อให้เส้นขอบที่วาดเองตรงกับมุมที่ DWM ตัด</summary>
    Private Const CornerRadius As Integer = 8
    ''' <summary>
    ''' ตำแหน่งตั้งต้น (ขอบบน) ของแถบ — แต่ละโปรแกรมในชุดต้องไม่ซ้ำกัน เพราะเปิดหลายโปรแกรมบนเครื่องเดียว
    ''' ScphNotify 24 · HpiPatient 84 · UseSQL-Command 144 · IPT-BW-Height 204 · LR Certify 264 · eGFR Monitor 324 · LAB Encode 384 (แถบสูง 52 เว้น 8)
    ''' </summary>
    Private Const DefaultTop As Integer = 24
    Private Const DefaultRightMargin As Integer = 24
    ''' <summary>ป้ายแจ้งเตือนบนแถบแสดงเต็มได้ไม่เกินนี้ ที่เหลือยุบเป็น "+N" (ดูครบในหน้าต่างหลัก)</summary>
    Private Const MaxChips As Integer = 2

    Private Const CS_DROPSHADOW As Integer = &H20000
    Private Const WS_EX_TOOLWINDOW As Integer = &H80

    Private ReadOnly Property Monitor As PatientMonitor
        Get
            Return AppSession.Monitor
        End Get
    End Property

    Protected Overrides ReadOnly Property CreateParams As CreateParams
        Get
            Dim cp = MyBase.CreateParams
            cp.ClassStyle = cp.ClassStyle Or CS_DROPSHADOW
            cp.ExStyle = cp.ExStyle Or WS_EX_TOOLWINDOW   ' ไม่แสดงใน Alt+Tab
            Return cp
        End Get
    End Property

    ''' <summary>
    ''' ขนาดของกรอบและชิ้นส่วนบนแถบสเกลตาม DPI อย่างเดียว (ไม่ตามขนาดตัวอักษรที่ผู้ใช้เลือก)
    ''' แถบของทุกโปรแกรมในชุดจึงกว้าง/สูงเท่ากันเสมอ — ข้อความยาวเกินช่องจะวิ่งแทน (ผู้ใช้กำหนด 10 ต.ค. 2569)
    ''' </summary>
    Private Function S(value As Integer) As Integer
        Return Theme.ScaleDpi(Me, value)
    End Function

    '──────────────── Startup ────────────────

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        Icon = AppSession.AppIcon
        ' ผู้ใช้ขอ (18 ธ.ค. 2569): แถบสถานะลอยอยู่บนสุดของทุกโปรแกรม (เปลี่ยนจาก 10 ต.ค. 2569 ที่ให้หน้าต่างอื่นทับได้)
        TopMost = True
        ' ตั้งครั้งเดียวไม่พอ (21 ธ.ค. 2569): โปรแกรมอื่นที่ TopMost ทีหลัง / Windows ลดระดับ แถบจะจมลงไป
        ' จึงดึงกลับขึ้นบนสุดทุก 2 วินาที และทุกครั้งที่แถบเสียโฟกัส (ไม่แย่งโฟกัสจากโปรแกรมที่ใช้อยู่)
        _keepTop = New System.Windows.Forms.Timer(components) With {.Interval = 2000}
        AddHandler _keepTop.Tick, Sub() KeepOnTop()
        _keepTop.Start()

        _marquee = New System.Windows.Forms.Timer(components) With {.Interval = 40}
        AddHandler _marquee.Tick, AddressOf MarqueeTick

        BuildTray()

        tip.SetToolTip(btnOpen, "เปิดหน้าต่างโปรแกรม")
        tip.SetToolTip(btnMenu, "เมนู")
        tip.SetToolTip(btnClose, "ซ่อนไว้ที่ถาดระบบ (โปรแกรมยังทำงานอยู่)")
        tip.SetToolTip(ring, "วินาทีที่เหลือก่อนตรวจสอบผู้ป่วยรอบถัดไป")

        For Each c In New Control() {Me, avatar, lblName, lblMeta, flpChips, dotStatus, ring}
            AddHandler c.MouseDown, AddressOf OnDragMouseDown
            AddHandler c.MouseMove, AddressOf OnDragMouseMove
            AddHandler c.MouseUp, AddressOf OnDragMouseUp
            AddHandler c.DoubleClick, Sub(s1, ev) ShowMainWindow()
            c.Cursor = Cursors.Hand
        Next

        AddHandler Monitor.PatientChanged, AddressOf OnPatientChanged
        AddHandler Monitor.StateChanged, AddressOf OnMonitorStateChanged
        AddHandler Monitor.Countdown, AddressOf OnCountdown
        AddHandler Monitor.OccupationalScreeningRequired, AddressOf OnOccupationalRequired
        AddHandler AppSession.SettingsChanged, AddressOf OnSettingsChanged
        AddHandler ScreeningService.Updated, AddressOf OnScreeningUpdated

        UpdatePatient(Nothing)
        OnMonitorStateChanged(Monitor, EventArgs.Empty)
        LayoutBar()
        PlaceOnScreen()
        Monitor.Start()
        OverviewReporter.Start(Monitor)   ' ส่งภาพรวมเข้าตารางรวมของทุกระบบ (Automated-Testing)
        AttachUpdates()                   ' อัพเดทออนไลน์ — ตรวจ 20 วินาทีหลังเปิด แล้วทุก 4 ชั่วโมง
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        If Not NativeMethods.TrySetCorners(Me, NativeMethods.CornerPreference.Round) Then UpdateRegion()
    End Sub

    Private _useRegion As Boolean

    Private Sub UpdateRegion()
        _useRegion = True
        Using path = Gfx.RoundedRect(New RectangleF(0, 0, Width, Height), S(CornerRadius))
            Region = New Region(path)
        End Using
    End Sub

    Protected Overrides Sub OnSizeChanged(e As EventArgs)
        MyBase.OnSizeChanged(e)
        If _useRegion Then UpdateRegion()
        Invalidate()
    End Sub

    ''' <summary>ย้ายไปจอที่ DPI ต่างกัน — จัดชิ้นส่วนใหม่ตาม DPI ใหม่ (ความกว้างยังคง 518 พิกเซลจริง)</summary>
    Protected Overrides Sub OnDpiChanged(e As DpiChangedEventArgs)
        MyBase.OnDpiChanged(e)
        LayoutBar()
    End Sub

    Private _keepTop As System.Windows.Forms.Timer

    ''' <summary>ดึงแถบกลับขึ้นบนสุด — ข้ามตอนซ่อนอยู่ หรือเมนู ⋮ เปิดอยู่ (ไม่ให้แถบทับเมนูของตัวเอง)</summary>
    Private Sub KeepOnTop()
        If Not Visible OrElse IsDisposed OrElse Not IsHandleCreated Then Return
        If _menu IsNot Nothing AndAlso _menu.Visible Then Return
        ' มีกล่องโต้ตอบแบบ modal ของโปรแกรมเปิดอยู่ (เช่น เข้าสู่ระบบผู้ดูแล / ตั้งค่า / จับคู่รหัส)
        ' → ลดแถบลงจากบนสุดชั่วคราว ไม่ให้บังกล่อง · กล่องปิดแล้วรอบถัดไป (≤ 2 วินาที หรือตอน Activate) กลับขึ้นบนสุดเอง
        If NativeMethods.IsDisabledByModal(Handle) Then
            If TopMost Then
                TopMost = False
                ' ลด TopMost แล้ว Windows วางแถบไว้บนสุดของหน้าต่างปกติ — ดึงกล่องที่เปิดอยู่กลับขึ้นหน้า
                Dim dlg = Application.OpenForms.Cast(Of Form)().LastOrDefault(Function(f) f IsNot Me AndAlso f.Visible AndAlso f.Modal)
                dlg?.Activate()
            End If
            Return
        End If
        If Not TopMost Then TopMost = True
        NativeMethods.KeepTopMost(Handle)
    End Sub

    Protected Overrides Sub OnActivated(e As EventArgs)
        MyBase.OnActivated(e)
        KeepOnTop()
    End Sub

    Protected Overrides Sub OnDeactivate(e As EventArgs)
        MyBase.OnDeactivate(e)
        If IsHandleCreated Then BeginInvoke(New MethodInvoker(AddressOf KeepOnTop))
    End Sub

    Protected Overrides Sub OnVisibleChanged(e As EventArgs)
        MyBase.OnVisibleChanged(e)
        ' ซ่อนอยู่ก็ไม่ต้องวิ่งข้อความ
        If _marquee IsNot Nothing Then
            If Visible Then ResetMarquee() Else _marquee.Stop()
        End If
    End Sub

    '──────────────── ตำแหน่งบนจอ ────────────────

    ''' <summary>
    ''' วางตรงที่ผู้ใช้ลากไปวางครั้งล่าสุด — ไม่เคยลาก หรือที่เดิมหลุดจอ (ถอดจอที่สองออก) ใช้มุมขวาบน
    ''' </summary>
    Private Sub PlaceOnScreen()
        _placed = True
        Dim wa = Screen.PrimaryScreen.WorkingArea
        Dim p As New Point(wa.Right - Width - S(DefaultRightMargin), wa.Top + S(DefaultTop))
        Dim cfg = AppConfig.Current
        If cfg.WidgetLeft.HasValue AndAlso cfg.WidgetTop.HasValue Then
            Dim candidate As New Point(cfg.WidgetLeft.Value, cfg.WidgetTop.Value)
            If MostlyOnScreen(New Rectangle(candidate, Size)) Then p = candidate
        End If
        Location = p
    End Sub

    ''' <summary>จอเปลี่ยนระหว่างที่แถบซ่อนอยู่ (ถอดจอ เปลี่ยนความละเอียด) — ดึงกลับมาที่มุมขวาบน</summary>
    Private Sub KeepOnScreen()
        If MostlyOnScreen(Bounds) Then Return
        Dim wa = Screen.PrimaryScreen.WorkingArea
        Location = New Point(wa.Right - Width - S(DefaultRightMargin), wa.Top + S(DefaultTop))
    End Sub

    Private Shared Function MostlyOnScreen(r As Rectangle) As Boolean
        Return Screen.AllScreens.Any(Function(sc)
                                         Dim hit = Rectangle.Intersect(sc.WorkingArea, r)
                                         Return hit.Width >= Math.Min(r.Width, 120) AndAlso hit.Height >= Math.Min(r.Height, 30)
                                     End Function)
    End Function

    ''' <summary>เมนู "ย้ายแถบกลับมุมขวาบน" — ลืมตำแหน่งที่ลากไปวาง (แถบหลุดไปอยู่ที่ที่หาไม่เจอ หรือบังงาน)</summary>
    Public Sub ResetPosition()
        If IsDisposed Then Return
        AppConfig.Current.WidgetLeft = Nothing
        AppConfig.Current.WidgetTop = Nothing
        TrySaveConfig()
        PlaceOnScreen()
    End Sub

    '──────────────── Layout & paint ────────────────

    ''' <summary>
    ''' จัดชิ้นส่วนบนแถบ: การ์ดกว้างคงที่ 518 พิกเซลจริง ปุ่มชิดขวาเสมอ ช่องข้อความ = ส่วนที่เหลือ
    ''' ป้ายแจ้งเตือนใช้ได้ไม่เกินครึ่งหนึ่งของช่อง (ล้นก็ยุบเป็น "+N") ข้อความชื่อ/รายละเอียดที่ยาวเกินช่องจะวิ่ง
    ''' </summary>
    Private Sub LayoutBar()
        If IsDisposed Then Return
        SuspendLayout()
        Try
            Dim h = S(RowHeight)
            Dim gap = S(8)
            dotStatus.Size = New Size(S(10), S(10))
            ' รูปคนกว้าง 32 + เผื่อ 7 ด้านบน/ขวาให้ตัวเลขแจ้งเตือนลอยที่มุมขวาบน (วงกลมยังอยู่ตำแหน่งเดิม)
            avatar.BadgeOverflow = S(7)
            avatar.Size = New Size(S(32) + S(7), S(32) + S(7))
            ring.Size = New Size(S(28), S(28))
            btnOpen.Size = New Size(S(28), S(28))
            btnMenu.Size = New Size(S(28), S(28))
            btnClose.Size = New Size(S(28), S(28))

            Dim x = S(10)
            dotStatus.Location = New Point(x, (h - dotStatus.Height) \ 2)
            x = dotStatus.Right + S(7)
            avatar.Location = New Point(x, (h - S(32)) \ 2 - S(7))
            Dim textLeft = avatar.Right + gap - S(5)

            ' ฝั่งขวา: วงแหวน + ปุ่มสามปุ่ม กว้างคงที่ · ระยะขอบขวา = เท่ากับระยะขอบซ้าย เพื่อไม่ให้เหลือพื้นที่ว่างก่อนมุมโค้ง
            Dim cluster = gap + ring.Width + S(4) + btnOpen.Width + S(1) + btnMenu.Width + S(1) + btnClose.Width + S(8)
            ' ความกว้างการ์ดคงที่ 518 พิกเซลจริงทุกจอ ไม่สเกลตาม DPI/ตัวอักษร (ผู้ใช้กำหนด 10 ต.ค. 2569 — ทุกโปรแกรมในชุดเท่ากัน)
            Dim cardWidth = FixedCardWidth
            Dim avail = Math.Max(S(40), cardWidth - textLeft - cluster)

            Dim chips = FitChips(avail \ 2)
            Dim textWidth = If(chips.Width > 0, Math.Max(S(40), avail - chips.Width - gap), avail)

            Dim nameH = MarqueeText.LineHeight(lblName.Font)
            Dim metaH = MarqueeText.LineHeight(lblMeta.Font)
            Dim textTop = Math.Max(0, (h - nameH - metaH) \ 2)
            lblName.Bounds = New Rectangle(textLeft, textTop, textWidth, nameH)
            lblMeta.Bounds = New Rectangle(textLeft + S(1), lblName.Bottom, Math.Max(S(20), textWidth - S(1)), metaH)

            x = textLeft + textWidth + gap
            If chips.Width > 0 Then
                flpChips.Size = chips
                flpChips.Location = New Point(x, (h - chips.Height) \ 2)
                x = flpChips.Right + gap
            End If

            ring.Location = New Point(x, (h - ring.Height) \ 2)
            x = ring.Right + S(4)
            btnOpen.Location = New Point(x, (h - btnOpen.Height) \ 2)
            x = btnOpen.Right + S(1)
            btnMenu.Location = New Point(x, (h - btnMenu.Height) \ 2)
            x = btnMenu.Right + S(1)
            btnClose.Location = New Point(x, (h - btnClose.Height) \ 2)

            If cardWidth <> Width OrElse h <> Height Then
                ' ถ้าแถบอยู่ครึ่งขวาของจอ ให้ยึดขอบขวาไว้
                Dim keepRight = IsHandleCreated AndAlso _placed AndAlso IsOnRightHalf()
                Dim oldRight = Right
                Size = New Size(cardWidth, h)
                If keepRight Then Left = oldRight - cardWidth
            End If
        Finally
            ResumeLayout(False)
        End Try
        Invalidate(True)
        ResetMarquee()
    End Sub

    Private Function IsOnRightHalf() As Boolean
        Dim area = Screen.FromControl(Me).WorkingArea
        Return Left + Width \ 2 > area.Left + area.Width \ 2
    End Function

    ''' <summary>
    ''' เลือกจำนวนป้ายที่แสดงเต็มได้ในความกว้างที่ให้ (เริ่มจากมากไปน้อย) ที่เหลือยุบเป็นป้าย "+N" พร้อม tooltip
    ''' คืนขนาดของแถวป้าย (ว่าง = ไม่มีป้าย หรือแม้ "+N" ก็ไม่พอดี)
    ''' </summary>
    Private Function FitChips(maxWidth As Integer) As Size
        Dim total = _alertTexts.Count
        If total = 0 OrElse _moreChip Is Nothing Then
            flpChips.Visible = False
            Return Size.Empty
        End If
        Dim gapC = S(6)
        For k = _alertChips.Count To 0 Step -1
            Dim w = 0, h = 0, n = 0
            For i = 0 To k - 1
                Dim ps = _alertChips(i).GetPreferredSize(Size.Empty)
                w += ps.Width : h = Math.Max(h, ps.Height) : n += 1
            Next
            Dim hidden = total - k
            If hidden > 0 Then
                _moreChip.Text = "+" & hidden
                Dim ps = _moreChip.GetPreferredSize(Size.Empty)
                w += ps.Width : h = Math.Max(h, ps.Height) : n += 1
            End If
            w += gapC * Math.Max(0, n - 1)
            If w > maxWidth AndAlso k > 0 Then Continue For

            If w > maxWidth Then
                ' แม้ป้าย "+N" ป้ายเดียวก็ไม่พอดี — ไม่แสดงป้ายเลย (ดูครบในหน้าต่างหลัก)
                For Each c In _alertChips : c.Visible = False : Next
                _moreChip.Visible = False
                flpChips.Visible = False
                Return Size.Empty
            End If

            For i = 0 To _alertChips.Count - 1
                _alertChips(i).Margin = New Padding(0, 0, gapC, 0)
                _alertChips(i).Visible = i < k
            Next
            _moreChip.Margin = New Padding(0)
            _moreChip.Visible = hidden > 0
            tip.SetToolTip(_moreChip, If(hidden > 0, String.Join(Environment.NewLine, _alertTexts.Skip(k)), ""))
            flpChips.Visible = True
            Return New Size(w, h)
        Next
        Return Size.Empty
    End Function

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        Gfx.HighQuality(g)
        g.Clear(Theme.Surface)
        Dim radius = CSng(S(CornerRadius))
        Dim r As New RectangleF(0.5F, 0.5F, Width - 1.5F, Height - 1.5F)
        If _flash > 0 Then
            Dim t = CSng(Math.Abs(Math.Sin(_flash / 6.0)))
            Gfx.DrawRounded(g, r, radius, Theme.Blend(Theme.Border, Theme.Primary, t), 2.5F)
        Else
            Gfx.DrawRounded(g, r, radius, Theme.BorderStrong)
        End If
        ' แถบสีบาง ๆ ด้านซ้ายตามสถานะ
        Dim accent = StateAccent()
        Using b As New SolidBrush(accent)
            g.FillRectangle(b, 0, S(12), S(3), Height - S(24))
        End Using
    End Sub

    Private Function StateAccent() As Color
        If Monitor Is Nothing Then Return Theme.BorderStrong
        Select Case Monitor.State
            Case MonitorState.Error : Return Theme.Danger
            Case MonitorState.Ready : Return Theme.Primary
            Case MonitorState.Loading : Return Theme.Info
            Case Else : Return Theme.BorderStrong
        End Select
    End Function

    Private Sub flashTimer_Tick(sender As Object, e As EventArgs) Handles flashTimer.Tick
        _flash -= 1
        If _flash <= 0 Then flashTimer.Stop()
        Invalidate()
    End Sub

    '──────────────── ข้อความวิ่ง ────────────────

    ''' <summary>ข้อความยาวเกินช่องให้วิ่ง ไม่งั้นชื่อผู้ป่วยยาว ๆ จะอ่านได้แค่ต้นชื่อ</summary>
    Private Sub ResetMarquee()
        If _marquee Is Nothing Then Return
        lblName.ResetScroll()
        lblMeta.ResetScroll()
        If Visible AndAlso (lblName.NeedsScroll OrElse lblMeta.NeedsScroll) Then
            _marquee.Start()
        Else
            _marquee.Stop()
        End If
    End Sub

    Private Sub MarqueeTick(sender As Object, e As EventArgs)
        Dim stepPx = Math.Max(1, S(2))
        lblName.Scroll(stepPx)
        lblMeta.Scroll(stepPx)
    End Sub

    '──────────────── Monitor events ────────────────

    Private Sub OnPatientChanged(sender As Object, e As PatientChangedEventArgs)
        UpdatePatient(e.Snapshot)
        Dim vn = If(e.Snapshot?.Vn, "")
        If _lastVn IsNot Nothing AndAlso vn <> "" AndAlso vn <> _lastVn Then
            _flash = 60
            flashTimer.Start()
        End If
        _lastVn = vn
    End Sub

    Private Sub UpdatePatient(snap As PatientSnapshot)
        For Each c As Control In flpChips.Controls.Cast(Of Control)().ToList()
            c.Dispose()
        Next
        flpChips.Controls.Clear()
        _alertChips.Clear()
        _alertTexts.Clear()
        _moreChip = Nothing

        If snap Is Nothing Then
            AddScreeningToBar(Nothing)
            avatar.Active = False
            lblName.Text = If(Monitor.Mode = MonitorMode.Manual, "ยังไม่ได้เลือกผู้ป่วย", "ระบบรอเรียกผู้ป่วย")
            lblMeta.Text = If(Monitor.State = MonitorState.Error, "เชื่อมต่อฐานข้อมูลไม่ได้ — คลิกขวาเพื่อตั้งค่า",
                              If(Monitor.Mode = MonitorMode.Manual, "โหมดค้นหาเอง — คลิกเพื่อเปิดหน้าต่างหลัก",
                                 $"เครื่อง {AppSession.ComputerName}{If(AppSession.IsDemo, " · โหมดสาธิต", "")}"))
            lblMeta.ForeColor = If(Monitor.State = MonitorState.Error, Theme.DangerText, Theme.TextSecondary)
            tip.SetToolTip(lblName, "")
        Else
            avatar.Active = True
            lblName.Text = snap.PatientName
            lblMeta.Text = $"HN {snap.Hn}{If(snap.AgeYears.HasValue, "  ·  " & snap.AgeText, "")}{If(snap.IsManual, "  ·  ค้นหาเอง", "")}"
            lblMeta.ForeColor = Theme.TextSecondary
            tip.SetToolTip(lblName, snap.ClassicTitle)

            ' หมายเหตุ: ป้ายเตือน "ไม่ได้มารับบริการวันนี้" แสดงเฉพาะในหน้าต่างหลัก ไม่แสดงบนแถบ
            Dim alerts = snap.GetAlerts(AppSession.Display)
            For Each a In alerts
                _alertTexts.Add(a.Text)
            Next
            For Each a In alerts.Take(MaxChips)
                _alertChips.Add(New StatusChip(a.Text, a.Level, a.Icon) With {.Compact = True})
            Next
            ' ที่ต้องคัดกรองในปี: ป้ายแรก + ข้อความวิ่งต่อท้ายบรรทัด HN (NotifierWidget.Screening.vb)
            AddScreeningToBar(snap)
            Dim screeningChip = If(_alertChips.Count > 0 AndAlso _alertChips(0).Level = AlertLevel.Danger AndAlso
                                   _alertChips(0).IconKind = IconKind.ClipboardCheck, _alertChips(0), Nothing)
            If _alertTexts.Count > 0 Then
                ' ป้าย "+N" สร้างไว้เสมอ — LayoutBar ตัดสินว่าต้องยุบกี่ป้ายตามความกว้างที่เหลือ
                _moreChip = New StatusChip($"+{_alertTexts.Count}", AlertLevel.Neutral) With {.Compact = True, .Visible = False}
            End If
            Dim chipControls As New List(Of Control)(_alertChips)
            If _moreChip IsNot Nothing Then chipControls.Add(_moreChip)
            For Each c In chipControls
                If c Is screeningChip Then
                    AddHandler c.Click, Sub(s1, ev) OpenScreeningPage()
                Else
                    AddHandler c.Click, Sub(s1, ev) ShowMainWindow()
                End If
                c.Cursor = Cursors.Hand
                c.ContextMenuStrip = _menu
                flpChips.Controls.Add(c)
            Next
        End If
        LayoutBar()
    End Sub

    Private Sub OnMonitorStateChanged(sender As Object, e As EventArgs)
        ring.Busy = Monitor.State = MonitorState.Loading OrElse Monitor.State = MonitorState.Starting
        Select Case Monitor.State
            Case MonitorState.Ready, MonitorState.Waiting
                dotStatus.Level = AlertLevel.Success
                tip.SetToolTip(dotStatus, If(AppSession.IsDemo, "โหมดสาธิต", "เชื่อมต่อฐานข้อมูลแล้ว: " & AppSession.ConnectionDetail))
            Case MonitorState.Loading
                dotStatus.Level = AlertLevel.Info
                tip.SetToolTip(dotStatus, "กำลังโหลดข้อมูลผู้ป่วย...")
            Case MonitorState.Error
                dotStatus.Level = AlertLevel.Danger
                tip.SetToolTip(dotStatus, "เชื่อมต่อฐานข้อมูลไม่ได้" & Environment.NewLine & Monitor.LastError)
            Case Else
                dotStatus.Level = AlertLevel.Neutral
        End Select
        If Monitor.Current Is Nothing Then UpdatePatient(Nothing)
        Invalidate()
    End Sub

    ''' <summary>ทุกวินาทีจากตัวจับเวลาของ PatientMonitor — วงแหวนนับถอยหลัง และส่งต่อให้ตัวตรวจรุ่นใหม่ (ทุก 60 วินาที)</summary>
    Private Sub OnCountdown(sender As Object, e As EventArgs)
        ring.Maximum = Monitor.IntervalSeconds
        ring.Value = Monitor.SecondsRemaining
        UpdateTick()
    End Sub

    Private Sub OnOccupationalRequired(sender As Object, e As OccupationalEventArgs)
        If _occupationalOpen Then Return
        _occupationalOpen = True
        Try
            Using dlg As New OccupationalScreeningDialog(e.Target, Monitor.Current)
                dlg.ShowDialog(DialogOwner())
            End Using
        Finally
            _occupationalOpen = False
        End Try
    End Sub

    '──────────────── Drag / click ────────────────

    Private Sub OnDragMouseDown(sender As Object, e As MouseEventArgs)
        ' คลิกที่สองของดับเบิลคลิกไม่เริ่มลาก — ดับเบิลคลิกเปิดหน้าต่างหลัก แล้ว MouseUp จะไปตกที่หน้าต่างนั้นแทน
        If e.Button <> MouseButtons.Left OrElse e.Clicks > 1 Then Return
        _mouseDown = True
        _dragged = False
        _dragOrigin = Cursor.Position
        _formOrigin = Location
    End Sub

    Private Sub OnDragMouseMove(sender As Object, e As MouseEventArgs)
        If Not _mouseDown Then Return
        ' ปุ่มถูกปล่อยไปตอนที่ MouseUp ไม่ได้มาถึงเรา (มีหน้าต่างอื่นเด้งขึ้นมาระหว่างกด) — จบการลากตรงนี้
        If (Control.MouseButtons And MouseButtons.Left) = MouseButtons.None Then
            _mouseDown = False
            _dragged = False
            Return
        End If
        Dim dx = Cursor.Position.X - _dragOrigin.X
        Dim dy = Cursor.Position.Y - _dragOrigin.Y
        If Not _dragged AndAlso Math.Abs(dx) + Math.Abs(dy) < 5 Then Return
        _dragged = True
        Location = New Point(_formOrigin.X + dx, _formOrigin.Y + dy)
    End Sub

    Private Sub OnDragMouseUp(sender As Object, e As MouseEventArgs)
        If Not _mouseDown Then Return
        _mouseDown = False
        If _dragged Then
            AppConfig.Current.WidgetLeft = Left
            AppConfig.Current.WidgetTop = Top
            TrySaveConfig()
        ElseIf e.Button = MouseButtons.Left AndAlso sender Is avatar AndAlso avatar.BadgeText <> "" Then
            OpenScreeningPage()   ' คลิกรูปคนที่มีตัวเลขแจ้งเตือน = ไปหน้าการแจ้งเตือน
        ElseIf e.Button = MouseButtons.Left Then
            ShowMainWindow()   ' เดิม: คลิกที่ชื่อผู้ป่วยเพื่อเปิด frmMain
        End If
        _dragged = False
    End Sub

    Private Shared Sub TrySaveConfig()
        Try
            AppConfig.Save()
        Catch
        End Try
    End Sub

    '──────────────── Windows ────────────────

    ''' <summary>หน้าต่างหลักเปิดอยู่ (ถูกสร้างและกำลังแสดง)</summary>
    Private ReadOnly Property ShellShown As Boolean
        Get
            Return _shell IsNot Nothing AndAlso Not _shell.IsDisposed AndAlso _shell.Visible
        End Get
    End Property

    ''' <summary>มีหน้าตาของโปรแกรมแสดงอยู่บนจอ (แถบ หรือหน้าต่างหลัก)</summary>
    Private ReadOnly Property AnyShown As Boolean
        Get
            Return Visible OrElse ShellShown
        End Get
    End Property

    ''' <summary>เจ้าของกล่องโต้ตอบ — หน้าตาที่แสดงอยู่ตอนนั้น (ไม่มี = กล่องกลางจอ)</summary>
    Private Function DialogOwner() As IWin32Window
        If Visible Then Return Me
        If ShellShown Then Return _shell
        Return Nothing
    End Function

    ''' <summary>เปิดหน้าต่างหลัก — แถบซ่อนไป (ปิด/ย่อหน้าต่างหลักแล้วแถบกลับมา) แบบเดียวกับ LabEncode</summary>
    Public Sub ShowMainWindow()
        If _shell Is Nothing OrElse _shell.IsDisposed Then
            _shell = New MainShell()
            AddHandler _shell.CollapseRequested, AddressOf OnShellCollapseRequested
        End If
        If Not _shell.Visible Then _shell.Show()
        If _shell.WindowState = FormWindowState.Minimized Then _shell.WindowState = FormWindowState.Normal
        _shell.Activate()
        _shell.BringToFront()
        If Visible Then Hide()
    End Sub

    ''' <summary>ผู้ใช้กดปิด/ย่อหน้าต่างหลัก = ย่อกลับเป็นแถบสถานะ (CollapseToBar) ไม่ใช่ปิดโปรแกรม</summary>
    Private Sub OnShellCollapseRequested(sender As Object, e As EventArgs)
        If _exited Then Return
        ShowWidget()
    End Sub

    ''' <summary>เรียกจาก thread อื่น เมื่อผู้ใช้เปิดโปรแกรมซ้ำ — แสดงหน้าตาปัจจุบัน (หน้าต่างหลักถ้าเปิดอยู่ ไม่งั้นแถบ)</summary>
    Public Sub RequestShowMainWindow()
        If IsHandleCreated AndAlso Not IsDisposed Then
            BeginInvoke(New Action(Sub() ShowCurrentFace()))
        End If
    End Sub

    ''' <summary>แสดงแถบสถานะ (ตำแหน่งเดิม — หลุดจอไปแล้วดึงกลับมุมขวาบน)</summary>
    Private Sub ShowWidget()
        If IsDisposed Then Return
        If Not _placed Then PlaceOnScreen() Else KeepOnScreen()
        Show()
        WindowState = FormWindowState.Normal
        TopMost = True   ' ย้ำทุกครั้งที่แถบกลับมา — บางโปรแกรมที่ตั้งตัวเองเป็น TopMost ทีหลังจะดันแถบลงไป
        BringToFront()
        Activate()
    End Sub

    ''' <summary>ดับเบิลคลิกไอคอน / เปิดโปรแกรมซ้ำ: หน้าต่างหลักเปิดอยู่ = ยกขึ้นมา · ไม่งั้น = แสดงแถบสถานะ</summary>
    Public Sub ShowCurrentFace()
        If ShellShown Then
            ShowMainWindow()
        Else
            ShowWidget()
        End If
    End Sub

    ''' <summary>ปิดหน้าต่างหลักโดยไม่ให้แถบเด้งกลับมา (ใช้ตอนซ่อนไว้ที่ถาดระบบ / ปิดโปรแกรม)</summary>
    Private Sub CloseShellQuietly()
        If _shell Is Nothing OrElse _shell.IsDisposed Then Return
        _shell.CloseQuietly()
    End Sub

    ''' <summary>
    ''' ซ่อนไว้ที่ถาดระบบ (ทั้งแถบและหน้าต่างหลัก) — โปรแกรมยังทำงานและยังเฝ้ารอการเรียกผู้ป่วยอยู่
    ''' ออกจากระบบผู้ดูแลด้วย (ไม่ทิ้งชื่อเซิร์ฟเวอร์ค้างให้คนถัดไปเห็น)
    ''' </summary>
    Public Sub HideToTray()
        CloseShellQuietly()
        If AppSession.IsAdminSignedIn Then AppSession.SignOutAdmin()
        Hide()
        trayIcon.Visible = True
        If Not _balloonShown Then
            _balloonShown = True
            trayIcon.BalloonTipIcon = ToolTipIcon.Info
            trayIcon.BalloonTipTitle = "SCPH Notify ยังทำงานอยู่"
            trayIcon.BalloonTipText = "ซ่อนไว้ที่ถาดระบบแล้ว ระบบยังเฝ้ารอการเรียกผู้ป่วยอยู่" & Environment.NewLine &
                                      "ดับเบิลคลิกที่ไอคอนเพื่อแสดงแถบสถานะอีกครั้ง"
            trayIcon.ShowBalloonTip(5000)
        End If
    End Sub

    ''' <summary>
    ''' ปิดโปรแกรมจริง — ต้องยืนยัน เพราะระบบจะเลิกเฝ้ารอการเรียกผู้ป่วยจนกว่าจะเปิดใหม่
    ''' (กันเจ้าหน้าที่เผลอปิดระบบเรียกผู้ป่วยทิ้งกลางวันทำการ)
    ''' </summary>
    Public Sub ExitApplication(Optional confirm As Boolean = True)
        If _exited Then Return
        If confirm Then
            Dim answer = MessageBox.Show(DialogOwner(),
                                         "ปิดโปรแกรมแล้วระบบจะไม่เฝ้ารอการเรียกผู้ป่วยที่เครื่องนี้ จนกว่าจะเปิดโปรแกรมใหม่" & Environment.NewLine &
                                         "ต้องการปิดโปรแกรมใช่หรือไม่",
                                         "ปิดโปรแกรม (หยุดทำงาน)", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
            If answer <> DialogResult.Yes Then Return
        End If
        _allowClose = True
        ShutdownServices()
        CloseShellQuietly()
        Application.Exit()
    End Sub

    ''' <summary>หยุดบริการเบื้องหลังครั้งเดียว (ปิดจากเมนู หรือ Windows ปิดเครื่อง)</summary>
    Private Sub ShutdownServices()
        If _exited Then Return
        _exited = True
        trayIcon.Visible = False
        Try
            Monitor.Stop()
        Catch
        End Try
        DetachUpdates()
        OverviewReporter.Shutdown()
        AppUpdate.Shutdown()
        TrySaveConfig()
    End Sub

    ''' <summary>ปิดแถบ (Alt+F4 / กากบาท) = ซ่อนไว้ที่ถาดระบบ ไม่ใช่ปิดโปรแกรม — ปิดจริงเฉพาะตอนโปรแกรมปิดหรือ Windows ปิดเครื่อง</summary>
    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If Not _allowClose AndAlso e.CloseReason = CloseReason.UserClosing Then
            e.Cancel = True
            HideToTray()
            Return
        End If
        ShutdownServices()
        MyBase.OnFormClosing(e)
    End Sub

    ''' <summary>
    ''' Alt+F4 ที่แถบ = ซ่อนไว้ที่ถาดระบบ — จับเองตรงนี้ด้วย เพราะหน้าต่างไม่มีกรอบบางเครื่องไม่ได้รับคำสั่งปิดจาก Alt+F4
    ''' Enter = เปิดหน้าต่างโปรแกรม (ผู้ใช้ที่ใช้แป้นพิมพ์อย่างเดียว) · Ctrl+F6 = ตั้งค่าฐานข้อมูล (เหมือนเดิม)
    ''' </summary>
    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Select Case keyData
            Case Keys.Alt Or Keys.F4
                HideToTray()
                Return True
            Case Keys.Enter
                ShowMainWindow()
                Return True
            Case Keys.Control Or Keys.F6
                DbConfigDialog.ShowConfig(DialogOwner())
                Return True
        End Select
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    '──────────────── ปุ่มบนแถบ ────────────────

    Private Sub btnMenu_Click(sender As Object, e As EventArgs) Handles btnMenu.Click
        ShowMenu()
    End Sub

    Private Sub btnOpen_Click(sender As Object, e As EventArgs) Handles btnOpen.Click
        ShowMainWindow()
    End Sub

    ''' <summary>
    ''' ปุ่ม × บนแถบ = ซ่อนไว้ที่ถาดระบบ (เหมือน Alt+F4 และเมนู "ซ่อนไว้ที่ถาดระบบ") ไม่ใช่ปิดโปรแกรม
    ''' ระบบยังเฝ้ารอการเรียกผู้ป่วยอยู่ ดับเบิลคลิกไอคอนในถาดระบบเพื่อเปิดกลับ
    ''' </summary>
    Private Sub btnClose_Click(sender As Object, e As EventArgs) Handles btnClose.Click
        HideToTray()
    End Sub

    Private Sub OnSettingsChanged(sender As Object, e As EventArgs)
        _screeningHn = ""   ' การตั้งค่าการแจ้งเตือนอาจเปลี่ยน — ตรวจใหม่
        UpdatePatient(Monitor.Current)
    End Sub

End Class
