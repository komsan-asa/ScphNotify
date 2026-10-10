Imports System.ComponentModel
Imports System.IO
Imports ScphNotify.AutoUpdate

''' <summary>
''' หน้า "อัพเดทโปรแกรม" — สถานะการตรวจรุ่นใหม่ ผลการติดตั้งล่าสุด และการตั้งค่า (เทียบเท่าแท็บอัพเดทของ LabEncode / frmUpdate ของ GraviSafeX)
''' ใครก็ตรวจ/ติดตั้งได้ (Windows ขอสิทธิ์ผู้ดูแลระบบตอนติดตั้งอยู่แล้ว) · บันทึกการตั้งค่าต้องผ่านด่านผู้ดูแล (AdminGate) เหมือนหน้าตั้งค่าฐานข้อมูล
''' เหตุการณ์ของ UpdateService มาจากเธรดเบื้องหลัง — แตะคอนโทรลหลัง BeginInvoke เท่านั้น
''' สร้างในโค้ด ไม่ใช้ Designer (หน้าเดียว ไม่มีอะไรให้ลากวาง)
''' </summary>
<DesignerCategory("Code")>
Public Class UpdateStatusDialog
    Inherits Form

    Private ReadOnly _widget As NotifierWidget
    Private ReadOnly _svc As UpdateService = AppUpdate.Service
    Private ReadOnly _checkOnOpen As Boolean
    Private ReadOnly _status As New Label()
    Private ReadOnly _bar As New ProgressBar()
    Private ReadOnly _applyResult As New Label()
    Private ReadOnly _check As New ModernButton()
    Private ReadOnly _install As New ModernButton()
    Private ReadOnly _folder As New ModernButton()
    Private ReadOnly _enabled As New CheckBox()
    Private ReadOnly _autoDownload As New CheckBox()
    Private ReadOnly _every As New NumericUpDown()
    Private ReadOnly _baseUrl As New TextBox()
    Private ReadOnly _fallback As New TextBox()
    Private ReadOnly _save As New ModernButton()
    Private ReadOnly _close As New ModernButton()

    ''' <param name="widget">แถบสถานะ — ผู้สั่งติดตั้งจริง (ปิดโปรแกรมแล้วให้สคริปต์ของ kit ทำต่อ)</param>
    ''' <param name="checkOnOpen">เปิดมาแล้วตรวจรุ่นใหม่ให้ทันที (เมนู "ตรวจหารุ่นใหม่…")</param>
    Public Sub New(widget As NotifierWidget, Optional checkOnOpen As Boolean = False)
        _widget = widget
        _checkOnOpen = checkOnOpen
        Text = "อัพเดทโปรแกรม — " & AppUpdate.ProductName
        FormBorderStyle = FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        AutoScaleMode = AutoScaleMode.Dpi
        AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Font = Theme.UiFont(10.0F)
        BackColor = Theme.Surface
        Icon = AppSession.AppIcon
        ClientSize = New Size(580, 452)

        BuildUi()
        LoadValues()
        If _svc IsNot Nothing Then AddHandler _svc.Changed, AddressOf ServiceChanged
        Refresh1()
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        NativeMethods.TrySetCaption(Me, Theme.Surface, Theme.TextPrimary, Theme.Border)
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        If _checkOnOpen AndAlso _svc IsNot Nothing AndAlso _check.Enabled Then CheckClick(_check, EventArgs.Empty)
    End Sub

    ''' <summary>พิกัดในนี้เป็นค่าที่ 96 DPI — AutoScaleMode.Dpi ขยายให้ตามจอ</summary>
    Private Sub BuildUi()
        Dim margin = 16
        Dim w = ClientSize.Width - margin * 2
        Dim y = 14

        Dim head As New Label() With {
            .Text = "อัพเดทออนไลน์", .Font = Theme.UiFont(13.0F, FontStyle.Bold), .ForeColor = Theme.TextPrimary,
            .AutoSize = False, .Location = New Point(margin, y), .Size = New Size(w, 28)
        }
        Controls.Add(head)
        y += 30
        Dim sub1 As New Label() With {
            .Text = "รุ่นที่ใช้อยู่ " & AppSession.VersionText & "  ·  ตรวจจาก update-online/" & AppUpdate.UpdateFolderName,
            .ForeColor = Theme.TextMuted, .Font = Theme.UiFont(9.0F), .AutoSize = False, .Location = New Point(margin, y), .Size = New Size(w, 20)
        }
        Controls.Add(sub1)
        y += 30

        _status.AutoSize = False
        _status.Location = New Point(margin, y)
        _status.Size = New Size(w, 40)
        _status.ForeColor = Theme.TextPrimary
        Controls.Add(_status)
        y += 42
        _bar.Location = New Point(margin, y)
        _bar.Size = New Size(w, 12)
        _bar.Minimum = 0
        _bar.Maximum = 1000
        _bar.Visible = False
        Controls.Add(_bar)
        y += 20

        _applyResult.AutoSize = False
        _applyResult.Location = New Point(margin, y)
        _applyResult.Size = New Size(w, 36)
        _applyResult.ForeColor = Theme.TextSecondary
        _applyResult.Font = Theme.UiFont(9.0F)
        Controls.Add(_applyResult)
        y += 40

        _check.Text = "ตรวจตอนนี้"
        _check.Kind = ButtonVariant.Primary
        _check.Size = New Size(130, 34)
        _check.Location = New Point(margin, y)
        AddHandler _check.Click, AddressOf CheckClick
        _install.Text = "ติดตั้งรุ่นใหม่"
        _install.Kind = ButtonVariant.Secondary
        _install.Size = New Size(150, 34)
        _install.Location = New Point(margin + 138, y)
        _install.Enabled = False
        AddHandler _install.Click, AddressOf InstallClick
        _folder.Text = "เปิดโฟลเดอร์อัพเดท"
        _folder.Kind = ButtonVariant.Ghost
        _folder.Size = New Size(170, 34)
        _folder.Location = New Point(margin + 296, y)
        AddHandler _folder.Click, AddressOf FolderClick
        Controls.AddRange(New Control() {_check, _install, _folder})
        y += 48

        Dim line As New Panel() With {.BackColor = Theme.Border, .Location = New Point(margin, y), .Size = New Size(w, 1)}
        Controls.Add(line)
        y += 12

        Dim settingsHead As New Label() With {
            .Text = "การตั้งค่า  (บันทึกได้เฉพาะผู้ดูแลระบบ — ถามล็อกอินตอนกดบันทึก)",
            .Font = Theme.UiFont(10.0F, FontStyle.Bold), .ForeColor = Theme.TextPrimary,
            .AutoSize = False, .Location = New Point(margin, y), .Size = New Size(w, 22)
        }
        Controls.Add(settingsHead)
        y += 28

        _enabled.Text = "ตรวจรุ่นใหม่อัตโนมัติ (20 วินาทีหลังเปิดโปรแกรม แล้วทุก…)"
        _enabled.AutoSize = True
        _enabled.Location = New Point(margin, y)
        Controls.Add(_enabled)
        _every.Minimum = UpdateConfig.MinCheckEveryMinutes
        _every.Maximum = UpdateConfig.MaxCheckEveryMinutes
        _every.Increment = 30
        _every.Size = New Size(80, 26)
        _every.Location = New Point(margin + 430, y - 2)
        _every.TextAlign = HorizontalAlignment.Center
        Controls.Add(_every)
        Dim unit As New Label() With {.Text = "นาที", .AutoSize = True, .Location = New Point(margin + 514, y + 2)}
        Controls.Add(unit)
        y += 30

        _autoDownload.Text = "พบรุ่นใหม่แล้วดาวน์โหลดเบื้องหลังทันที (ปิด = ดาวน์โหลดเมื่อกดเอง)"
        _autoDownload.AutoSize = True
        _autoDownload.Location = New Point(margin, y)
        Controls.Add(_autoDownload)
        y += 32

        Dim l1 As New Label() With {.Text = "เซิร์ฟเวอร์ (https)", .AutoSize = True, .Location = New Point(margin, y + 4)}
        Controls.Add(l1)
        _baseUrl.Location = New Point(margin + 130, y)
        _baseUrl.Size = New Size(w - 130, 26)
        Controls.Add(_baseUrl)
        y += 32
        Dim l2 As New Label() With {.Text = "โฟลเดอร์สำรอง", .AutoSize = True, .Location = New Point(margin, y + 4)}
        Controls.Add(l2)
        _fallback.Location = New Point(margin + 130, y)
        _fallback.Size = New Size(w - 130, 26)
        Controls.Add(_fallback)
        y += 44

        _save.Text = "บันทึกการตั้งค่า"
        _save.Kind = ButtonVariant.Secondary
        _save.Size = New Size(150, 34)
        _save.Location = New Point(margin, y)
        AddHandler _save.Click, AddressOf SaveClick
        _close.Text = "ปิด"
        _close.Kind = ButtonVariant.Ghost
        _close.Size = New Size(100, 34)
        _close.Location = New Point(margin + w - 100, y)
        _close.DialogResult = DialogResult.Cancel
        Controls.AddRange(New Control() {_save, _close})
        CancelButton = _close
    End Sub

    Private Sub LoadValues()
        Dim cfg = If(_svc IsNot Nothing, _svc.Config, AppConfig.Current.Update)
        If cfg Is Nothing Then cfg = New UpdateConfig()
        _enabled.Checked = cfg.Enabled
        _autoDownload.Checked = cfg.AutoDownload
        _every.Value = Math.Max(_every.Minimum, Math.Min(_every.Maximum, CDec(cfg.CheckEveryMinutes)))
        _baseUrl.Text = cfg.BaseUrl
        _fallback.Text = cfg.FallbackFolder
    End Sub

    Private Sub ServiceChanged(sender As Object, e As EventArgs)
        If IsDisposed OrElse Not IsHandleCreated Then Return
        Try
            BeginInvoke(New MethodInvoker(AddressOf Refresh1))
        Catch
        End Try
    End Sub

    Private Sub Refresh1()
        If IsDisposed Then Return
        If _svc Is Nothing Then
            _status.Text = "ระบบอัพเดทยังไม่พร้อม — ดูบันทึกที่ " & Path.Combine(AppUpdate.DataFolder, "update", "update.log")
            _status.ForeColor = Theme.DangerText
            _check.Enabled = False
            _install.Enabled = False
            Return
        End If

        _status.Text = _svc.StatusText()
        Select Case _svc.Phase
            Case UpdatePhase.Failed : _status.ForeColor = Theme.DangerText
            Case UpdatePhase.Ready, UpdatePhase.Available : _status.ForeColor = Theme.InfoText
            Case UpdatePhase.UpToDate : _status.ForeColor = Theme.SuccessText
            Case Else : _status.ForeColor = Theme.TextPrimary
        End Select

        Dim m = _svc.Manifest
        If _svc.Phase = UpdatePhase.Downloading AndAlso m IsNot Nothing AndAlso m.Size > 0 Then
            _bar.Value = CInt(Math.Min(1000, _svc.DownloadedBytes * 1000 \ m.Size))
            _bar.Visible = True
        Else
            _bar.Visible = False
        End If

        Dim st = _svc.State
        If st.LastApplyResult.Length > 0 Then
            _applyResult.Text = "การติดตั้งล่าสุด" & If(st.LastApplyAt.HasValue, " " & st.LastApplyAt.Value.ToString("d/M/yyyy HH:mm"), "") & ": " & st.LastApplyResult
        Else
            _applyResult.Text = "ยังไม่เคยติดตั้งรุ่นใหม่ผ่านโปรแกรมนี้"
        End If

        Dim busy = _svc.Phase = UpdatePhase.Checking OrElse _svc.Phase = UpdatePhase.Downloading OrElse _svc.Phase = UpdatePhase.Applying
        _check.Enabled = Not busy
        _install.Enabled = _svc.Phase = UpdatePhase.Ready OrElse _svc.Phase = UpdatePhase.Available
        _install.Text = If(_svc.Phase = UpdatePhase.Available, "ดาวน์โหลดรุ่นใหม่", "ติดตั้งรุ่นใหม่")
    End Sub

    Private Async Sub CheckClick(sender As Object, e As EventArgs)
        If _svc Is Nothing Then Return
        _check.Enabled = False
        Try
            Await _svc.CheckAsync(manual:=True)
        Catch ex As Exception
            AppUpdate.Log("ตรวจรุ่นใหม่ล้มเหลว: " & ex.Message)
        End Try
        If Not IsDisposed Then Refresh1()
    End Sub

    Private Sub InstallClick(sender As Object, e As EventArgs)
        If _svc Is Nothing Then Return
        If _svc.Phase = UpdatePhase.Available Then
            Dim t = _svc.DownloadAsync()
            t.ContinueWith(Sub(x) AppUpdate.Log("ดาวน์โหลดรุ่นใหม่ล้มเหลว: " & x.Exception.GetBaseException().Message),
                           Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted)
            Return
        End If
        If _svc.Phase <> UpdatePhase.Ready Then Return
        If MessageBox.Show(Me, "ติดตั้งรุ่น " & _svc.Manifest.FullVersionText & " เลยไหม?" & vbCrLf &
                           "โปรแกรมจะปิดและเปิดใหม่เอง (Windows จะขอสิทธิ์ผู้ดูแลระบบ 1 ครั้ง)",
                           AppUpdate.ProductName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return
        Close()
        If _widget IsNot Nothing AndAlso Not _widget.IsDisposed Then _widget.InstallUpdateNow()
    End Sub

    Private Sub FolderClick(sender As Object, e As EventArgs)
        Try
            Dim dir = Path.Combine(AppUpdate.DataFolder, "update")
            Directory.CreateDirectory(dir)
            Process.Start(New ProcessStartInfo(dir) With {.UseShellExecute = True})
        Catch ex As Exception
            ErrorDialog.ShowError(Me, "เปิดโฟลเดอร์ไม่ได้", ex)
        End Try
    End Sub

    ''' <summary>บันทึกลง settings.json ของผู้ใช้ (ค่าเหนือกว่า appsettings.json) แล้วให้ kit ใช้ทันที</summary>
    Private Sub SaveClick(sender As Object, e As EventArgs)
        If Not AdminGate.Require(Me) Then Return
        Dim cfg = AppConfig.Current.Update
        If cfg Is Nothing Then
            cfg = New UpdateConfig()
            AppConfig.Current.Update = cfg
        End If
        cfg.Enabled = _enabled.Checked
        cfg.AutoDownload = _autoDownload.Checked
        cfg.CheckEveryMinutes = CInt(_every.Value)
        cfg.BaseUrl = _baseUrl.Text.Trim()
        cfg.FallbackFolder = _fallback.Text.Trim()
        cfg.Normalize()
        If cfg.FeedUrl(AppUpdate.UpdateFolderName).Length = 0 Then
            ErrorDialog.ShowMessage(Me, "บันทึกไม่ได้", "เซิร์ฟเวอร์ต้องขึ้นต้นด้วย https:// เท่านั้น")
            _baseUrl.Focus()
            Return
        End If
        Try
            AppConfig.Save()
        Catch ex As Exception
            ErrorDialog.ShowError(Me, "บันทึกการตั้งค่าไม่สำเร็จ", ex)
            Return
        End Try
        AppUpdate.ApplyConfig()
        LoadValues()
        Refresh1()
        _status.Text = "บันทึกแล้ว — มีผลทันที · " & _status.Text
    End Sub

    Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
        If _svc IsNot Nothing Then RemoveHandler _svc.Changed, AddressOf ServiceChanged
        MyBase.OnFormClosed(e)
    End Sub

End Class
