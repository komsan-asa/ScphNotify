Imports System.ComponentModel

''' <summary>
''' ตั้งค่าฐานข้อมูล LAB Gateway (hosxp_gateway) — เพิ่ม 22 ธ.ค. 2569
''' เปิดจากหน้าตั้งค่าการเชื่อมต่อฐานข้อมูล (ผ่านด่านผู้ดูแลมาแล้ว) · บันทึกลง settings.json ของเครื่องนี้ มีผลทันที ไม่ต้องเปิดโปรแกรมใหม่
''' สร้างในโค้ด ไม่ใช้ Designer
''' </summary>
<DesignerCategory("Code")>
Public Class GatewayConfigDialog
    Inherits Form

    Private ReadOnly _same As New RadioButton()
    Private ReadOnly _separate As New RadioButton()
    Private ReadOnly _off As New RadioButton()
    Private ReadOnly _schema As New TextBox()
    Private ReadOnly _server As New TextBox()
    Private ReadOnly _port As New TextBox()
    Private ReadOnly _database As New TextBox()
    Private ReadOnly _user As New TextBox()
    Private ReadOnly _password As New TextBox()
    Private ReadOnly _sameBox As New Panel()
    Private ReadOnly _sepBox As New Panel()
    Private ReadOnly _status As New Label()
    Private ReadOnly _test As New ModernButton()
    Private ReadOnly _save As New ModernButton()
    Private ReadOnly _cancel As New ModernButton()
    Private ReadOnly _hosSettings As DatabaseSettings

    ''' <param name="hosSettings">ค่าการเชื่อมต่อ hos ที่กรอกอยู่ในหน้าตั้งค่า (ใช้ทดสอบแบบเครื่องเดียวกัน)</param>
    Public Shared Function ShowConfig(owner As IWin32Window, hosSettings As DatabaseSettings) As Boolean
        Using d As New GatewayConfigDialog(hosSettings)
            Return d.ShowDialog(owner) = DialogResult.OK
        End Using
    End Function

    Public Sub New(hosSettings As DatabaseSettings)
        _hosSettings = If(hosSettings, AppConfig.Current.Database)
        Text = "ฐานข้อมูล LAB Gateway"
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
        ClientSize = New Size(560, 520)
        BuildUi()
        LoadValues()
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        NativeMethods.TrySetCaption(Me, Theme.Surface, Theme.TextPrimary, Theme.Border)
    End Sub

    '──────────────── หน้าจอ (พิกัดที่ 96 DPI) ────────────────

    Private Function AddLabel(parent As Control, text As String, x As Integer, y As Integer, w As Integer,
                              Optional size As Single = 10.0F, Optional style As FontStyle = FontStyle.Regular, Optional muted As Boolean = False) As Label
        Dim l As New Label With {
            .Text = text, .Font = Theme.UiFont(size, style), .ForeColor = If(muted, Theme.TextSecondary, Theme.TextPrimary),
            .AutoSize = False, .Location = New Point(x, y), .Size = New Size(w, If(size > 11, 28, 22))}
        parent.Controls.Add(l)
        Return l
    End Function

    Private Shared Sub PlaceBox(parent As Control, box As TextBox, x As Integer, y As Integer, w As Integer)
        box.Location = New Point(x, y)
        box.Width = w
        box.Font = Theme.UiFont(10.5F)
        parent.Controls.Add(box)
    End Sub

    Private Sub BuildUi()
        Dim m = 20
        Dim w = ClientSize.Width - m * 2
        AddLabel(Me, "ฐานข้อมูล LAB Gateway (hosxp_gateway)", m, 16, w, 13.0F, FontStyle.Bold)
        Dim info = AddLabel(Me, "ใช้แสดงธงค่าผิดปกติ (H / L) ในหน้าผล LAB · ต่อไม่ได้ ผล LAB ยังแสดงตามปกติ แค่ไม่มีธง", m, 46, w, 9.5F, FontStyle.Regular, True)
        info.Height = 40

        _same.Text = "อยู่บน MySQL เครื่องเดียวกับฐาน hos (ค่าเดิม)"
        _separate.Text = "อยู่คนละเครื่อง — ต่อแยก"
        _off.Text = "ไม่ใช้ (ไม่แสดงธงค่าผิดปกติ)"
        For Each rb In {_same, _separate, _off}
            rb.AutoSize = True
            rb.Font = Theme.UiFont(10.0F)
            AddHandler rb.CheckedChanged, Sub() UpdateMode()
            Controls.Add(rb)
        Next
        ' ช่องของแต่ละแบบอยู่ใต้ตัวเลือก
        _same.Location = New Point(m, 92)
        _separate.Location = New Point(m, 168)
        _off.Location = New Point(m, 380)

        _sameBox.Location = New Point(m + 22, 122)
        _sameBox.Size = New Size(w - 22, 40)
        AddLabel(_sameBox, "ชื่อฐานข้อมูล", 0, 6, 110)
        PlaceBox(_sameBox, _schema, 116, 2, 220)
        Controls.Add(_sameBox)

        _sepBox.Location = New Point(m + 22, 198)
        _sepBox.Size = New Size(w - 22, 176)
        AddLabel(_sepBox, "เซิร์ฟเวอร์", 0, 6, 110)
        PlaceBox(_sepBox, _server, 116, 2, 230)
        AddLabel(_sepBox, "พอร์ต", 356, 6, 44)
        PlaceBox(_sepBox, _port, 402, 2, 92)
        AddLabel(_sepBox, "ชื่อฐานข้อมูล", 0, 48, 110)
        PlaceBox(_sepBox, _database, 116, 44, 230)
        AddLabel(_sepBox, "ผู้ใช้", 0, 90, 110)
        PlaceBox(_sepBox, _user, 116, 86, 230)
        AddLabel(_sepBox, "รหัสผ่าน", 0, 132, 110)
        PlaceBox(_sepBox, _password, 116, 128, 230)
        _password.UseSystemPasswordChar = True
        Controls.Add(_sepBox)

        _status.AutoSize = False
        _status.Location = New Point(m, 414)
        _status.Size = New Size(w, 40)
        _status.Font = Theme.UiFont(9.5F)
        _status.ForeColor = Theme.TextSecondary
        Controls.Add(_status)

        Dim by = 466
        _test.Text = "ทดสอบ"
        _test.Kind = ButtonVariant.Secondary
        _test.IconKind = IconKind.Refresh
        _test.Size = New Size(120, 36)
        _test.Location = New Point(m, by)
        AddHandler _test.Click, AddressOf TestClick
        _cancel.Text = "ยกเลิก"
        _cancel.Kind = ButtonVariant.Ghost
        _cancel.Size = New Size(100, 36)
        _cancel.Location = New Point(ClientSize.Width - m - 100, by)
        _cancel.DialogResult = DialogResult.Cancel
        _save.Text = "บันทึก"
        _save.Kind = ButtonVariant.Primary
        _save.IconKind = IconKind.Check
        _save.Size = New Size(120, 36)
        _save.Location = New Point(ClientSize.Width - m - 100 - 8 - 120, by)
        AddHandler _save.Click, AddressOf SaveClick
        Controls.AddRange(New Control() {_test, _save, _cancel})
        CancelButton = _cancel
    End Sub

    Private Sub LoadValues()
        Dim g = If(AppConfig.Current.Gateway, New GatewaySettings())
        Dim c = If(g.Connection, New DatabaseSettings With {.Server = "", .Database = "hosxp_gateway"})
        _schema.Text = g.SafeSchemaName()
        _server.Text = c.Server
        _port.Text = If(c.Port > 0, c.Port, 3306).ToString()
        _database.Text = If(String.IsNullOrWhiteSpace(c.Database), "hosxp_gateway", c.Database)
        _user.Text = c.UserName
        _password.Text = c.GetPassword()
        If g.IsSeparate() Then
            _separate.Checked = True
        ElseIf g.IsOff() Then
            _off.Checked = True
        Else
            _same.Checked = True
        End If
        UpdateMode()
    End Sub

    Private Sub UpdateMode()
        _sameBox.Enabled = _same.Checked
        _sepBox.Enabled = _separate.Checked
        _test.Enabled = Not _off.Checked
    End Sub

    Private Function ReadForm() As GatewaySettings
        Dim g = If(AppConfig.Current.Gateway, New GatewaySettings()).Clone()
        g.Mode = If(_separate.Checked, GatewaySettings.ModeSeparate, If(_off.Checked, GatewaySettings.ModeOff, GatewaySettings.ModeSame))
        g.SchemaName = _schema.Text.Trim()
        Dim c = g.Connection
        c.Server = _server.Text.Trim()
        Dim port As Integer
        c.Port = If(Integer.TryParse(_port.Text.Trim(), port) AndAlso port > 0, port, 3306)
        c.Database = If(_database.Text.Trim() = "", "hosxp_gateway", _database.Text.Trim())
        c.UserName = _user.Text.Trim()
        c.Password = _password.Text
        c.PasswordProtected = ""
        Return g
    End Function

    Private Function ValidateForm(g As GatewaySettings) As Boolean
        If g.IsSeparate() AndAlso (g.Connection.Server = "" OrElse g.Connection.UserName = "") Then
            ShowStatus("กรอกเซิร์ฟเวอร์และชื่อผู้ใช้ของ LAB Gateway ให้ครบ", True)
            Return False
        End If
        Return True
    End Function

    Private Sub ShowStatus(text As String, isError As Boolean, Optional ok As Boolean = False)
        _status.Text = text
        _status.ForeColor = If(isError, Theme.Danger, If(ok, Theme.SuccessText, Theme.TextSecondary))
    End Sub

    Private Async Function TestAsync(g As GatewaySettings) As Task(Of Boolean)
        If g.IsOff() Then Return True
        ShowStatus("กำลังทดสอบ…", False)
        UseWaitCursor = True
        _test.Enabled = False
        _save.Enabled = False
        Try
            Dim problem = Await MySqlHosRepository.TestGatewayAsync(g, _hosSettings)
            If problem = "" Then
                ShowStatus(If(g.IsSeparate(), $"เชื่อมต่อ LAB Gateway สำเร็จ ({g.Connection.Server}:{g.Connection.Port} / {g.Connection.Database})",
                              $"อ่านฐาน {g.SafeSchemaName()} ผ่านการเชื่อมต่อของ hos ได้"), False, True)
                Return True
            End If
            ShowStatus("ใช้ไม่ได้: " & problem, True)
            Return False
        Finally
            UseWaitCursor = False
            _test.Enabled = Not _off.Checked
            _save.Enabled = True
        End Try
    End Function

    Private Async Sub TestClick(sender As Object, e As EventArgs)
        Dim g = ReadForm()
        If Not ValidateForm(g) Then Return
        Await TestAsync(g)
    End Sub

    Private Async Sub SaveClick(sender As Object, e As EventArgs)
        Dim g = ReadForm()
        If Not ValidateForm(g) Then Return
        If Not Await TestAsync(g) Then
            Dim r = MessageBox.Show(Me, "ทดสอบ LAB Gateway ไม่ผ่าน — บันทึกค่านี้ไว้ก่อนหรือไม่?" & Environment.NewLine &
                                    "(หน้าผล LAB ยังใช้ได้ แค่ไม่มีธงค่าผิดปกติจนกว่าจะต่อได้)",
                                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
            If r <> DialogResult.Yes Then Return
        End If
        Try
            g.Connection.SetPassword(_password.Text)
            AppConfig.Current.Gateway = g
            AppConfig.Save()
            MySqlHosRepository.LastGatewayProblem = ""
            DialogResult = DialogResult.OK
            Close()
        Catch ex As Exception
            ErrorDialog.ShowError(Me, "บันทึกการตั้งค่า LAB Gateway ไม่สำเร็จ", ex)
        End Try
    End Sub

End Class
