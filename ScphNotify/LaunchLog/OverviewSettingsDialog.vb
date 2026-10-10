Imports System.Drawing
Imports System.Globalization
Imports System.Threading
Imports System.Windows.Forms

Namespace LaunchLog

    ''' <summary>
    ''' หน้าต่างตั้งค่า "ตารางรวมทุกระบบ" (ส่งภาพรวมเข้า db_log_backup.autoupdate_launch_log) — สร้างด้วยโค้ดล้วน ไม่มี Designer
    ''' ใช้ร่วมกันทุกโปรแกรมในชุดที่ไม่มีหน้าตั้งค่าแบบแท็บ (คู่กับ OverviewKit.vb)
    '''
    ''' เปิดด้วย New OverviewSettingsDialog(cfg.Overview, service) → ShowDialog = OK แล้วผู้เรียกเอา .Result ไปใส่การตั้งค่า บันทึก และ service.Apply(...)
    ''' </summary>
    Public Class OverviewSettingsDialog
        Inherits Form

        Private ReadOnly _service As OverviewService
        Private ReadOnly _result As OverviewConfig

        Private ReadOnly _enabled As New CheckBox()
        Private ReadOnly _mode As New ComboBox()
        Private ReadOnly _server As New TextBox()
        Private ReadOnly _port As New NumericUpDown()
        Private ReadOnly _database As New TextBox()
        Private ReadOnly _user As New TextBox()
        Private ReadOnly _password As New TextBox()
        Private ReadOnly _table As New TextBox()
        Private ReadOnly _hcode As New TextBox()
        Private ReadOnly _department As New TextBox()
        Private ReadOnly _appName As New Label()
        Private ReadOnly _status As New Label()
        Private ReadOnly _testResult As New Label()
        Private ReadOnly _testButton As New Button()
        Private ReadOnly _okButton As New Button()
        Private ReadOnly _cancelButton As New Button()
        Private ReadOnly _clock As New System.Windows.Forms.Timer() With {.Interval = 1000}
        Private _passwordTouched As Boolean

        ''' <summary>การตั้งค่าหลังกดตกลง (สำเนา — ผู้เรียกเอาไปใส่การตั้งค่าของโปรแกรมเอง)</summary>
        Public ReadOnly Property Result As OverviewConfig
            Get
                Return _result
            End Get
        End Property

        Public Sub New(current As OverviewConfig, service As OverviewService)
            _service = service
            _result = If(current, New OverviewConfig()).Clone()
            _result.Normalize()

            Text = "ตารางรวมทุกระบบ (Automated-Testing)"
            FormBorderStyle = FormBorderStyle.FixedDialog
            MaximizeBox = False
            MinimizeBox = False
            ShowInTaskbar = False
            StartPosition = FormStartPosition.CenterParent
            AutoScaleMode = AutoScaleMode.Dpi
            Font = New Font("Segoe UI", 9.5F)
            ClientSize = New Size(560, 560)
            BuildUi()
            LoadValues()
            AddHandler _clock.Tick, Sub() UpdateStatus()
            AddHandler Shown, Sub()
                                  _clock.Start()
                                  UpdateStatus()
                              End Sub
            AddHandler FormClosed, Sub() _clock.Stop()
        End Sub

        Private Sub BuildUi()
            Dim y = 14
            Dim left = 16
            Dim width = ClientSize.Width - left * 2

            Dim intro As New Label With {
                .Text = "ส่งภาพรวมการทำงานของโปรแกรมนี้ (เปิด/ปิดโปรแกรม · ทุกรอบ · ข้อผิดพลาด) เข้าตารางรวมของทุกระบบ" & Environment.NewLine &
                        "ที่หน้า Automated-Testing ของ scph-app แสดง — แบบเดียวกับ LAB-Encode และ eGFR-Monitor · เขียนอย่างเดียว ไม่สร้าง/ไม่แก้ตาราง",
                .AutoSize = False, .Location = New Point(left, y), .Size = New Size(width, 40), .ForeColor = SystemColors.GrayText}
            Controls.Add(intro)
            y += 46

            _enabled.Text = "ส่งภาพรวมการทำงานเข้าตารางรวม"
            _enabled.AutoSize = True
            _enabled.Location = New Point(left, y)
            Controls.Add(_enabled)
            y += 30

            AddLabel("เหตุการณ์ที่ส่ง", left, y)
            _mode.DropDownStyle = ComboBoxStyle.DropDownList
            _mode.Items.Add(New ModeItem(OverviewModeKind.All))
            _mode.Items.Add(New ModeItem(OverviewModeKind.Launch))
            _mode.SetBounds(left, y + 20, width, 26)
            Controls.Add(_mode)
            y += 54

            AddLabel("เครื่องแม่ข่ายฐานข้อมูลที่เก็บ log (IP หรือชื่อเครื่อง)", left, y)
            _server.SetBounds(left, y + 20, 330, 26)
            Controls.Add(_server)
            AddLabel("พอร์ต", left + 346, y)
            _port.Minimum = 1 : _port.Maximum = 65535 : _port.Value = 3306
            _port.SetBounds(left + 346, y + 20, 90, 26)
            Controls.Add(_port)
            y += 54

            AddLabel("ฐานข้อมูล", left, y)
            _database.SetBounds(left, y + 20, 200, 26)
            Controls.Add(_database)
            AddLabel("ผู้ใช้ (สิทธิ์ INSERT บนตารางรวม)", left + 216, y)
            _user.SetBounds(left + 216, y + 20, 150, 26)
            Controls.Add(_user)
            AddLabel("รหัสผ่าน", left + 382, y)
            _password.UseSystemPasswordChar = True
            _password.SetBounds(left + 382, y + 20, width - 382, 26)
            AddHandler _password.TextChanged, Sub() _passwordTouched = True
            Controls.Add(_password)
            y += 54

            AddLabel("ตารางรวมของทุกระบบ — ชื่อตาราง หรือ ฐานข้อมูล.ตาราง", left, y)
            _table.SetBounds(left, y + 20, width, 26)
            Controls.Add(_table)
            y += 54

            AddLabel("รหัสสถานพยาบาล (hcode)", left, y)
            _hcode.SetBounds(left, y + 20, 150, 26)
            Controls.Add(_hcode)
            AddLabel("หน่วยงาน/จุดบริการของเครื่องนี้ (department)", left + 166, y)
            _department.SetBounds(left + 166, y + 20, width - 166, 26)
            Controls.Add(_department)
            y += 54

            _appName.AutoSize = False
            _appName.SetBounds(left, y, width, 20)
            _appName.ForeColor = SystemColors.GrayText
            Controls.Add(_appName)
            y += 26

            _testButton.Text = "ทดสอบตารางรวม"
            _testButton.SetBounds(left, y, 160, 30)
            AddHandler _testButton.Click, AddressOf TestClick
            Controls.Add(_testButton)
            _testResult.AutoSize = False
            _testResult.SetBounds(left + 170, y - 2, width - 170, 50)
            _testResult.ForeColor = SystemColors.GrayText
            _testResult.Text = "กดทดสอบหลังกรอกการเชื่อมต่อ — ตรวจตาราง/สิทธิ์ แล้วทดลองเขียนหนึ่งแถวในทรานแซกชันที่ยกเลิก (ไม่ทิ้งแถวไว้)"
            Controls.Add(_testResult)
            y += 56

            _status.AutoSize = False
            _status.SetBounds(left, y, width, 40)
            _status.ForeColor = SystemColors.GrayText
            Controls.Add(_status)
            y += 48

            _okButton.Text = "ตกลง"
            _okButton.SetBounds(ClientSize.Width - 16 - 200, y, 95, 30)
            AddHandler _okButton.Click, AddressOf OkClick
            Controls.Add(_okButton)
            _cancelButton.Text = "ยกเลิก"
            _cancelButton.DialogResult = DialogResult.Cancel
            _cancelButton.SetBounds(ClientSize.Width - 16 - 95, y, 95, 30)
            Controls.Add(_cancelButton)
            AcceptButton = _okButton
            CancelButton = _cancelButton
            ClientSize = New Size(ClientSize.Width, y + 44)
        End Sub

        Private Sub AddLabel(text As String, x As Integer, y As Integer)
            Controls.Add(New Label With {.Text = text, .AutoSize = True, .Location = New Point(x, y)})
        End Sub

        Private NotInheritable Class ModeItem
            Public ReadOnly Key As String
            Public Sub New(key As String)
                Me.Key = key
            End Sub
            Public Overrides Function ToString() As String
                Return OverviewBuilder.ModeName(Key)
            End Function
        End Class

        Private Sub LoadValues()
            _enabled.Checked = _result.Enabled
            For i = 0 To _mode.Items.Count - 1
                If DirectCast(_mode.Items(i), ModeItem).Key = _result.Mode Then _mode.SelectedIndex = i
            Next
            If _mode.SelectedIndex < 0 Then _mode.SelectedIndex = 0
            _server.Text = _result.Server
            _port.Value = Math.Max(_port.Minimum, Math.Min(_port.Maximum, _result.Port))
            _database.Text = _result.Database
            _user.Text = _result.User
            _password.Text = If(_result.PasswordProtected.Length > 0, "********", "")
            _passwordTouched = False
            _table.Text = _result.Table
            _hcode.Text = _result.Hcode
            _department.Text = _result.Department
            _appName.Text = "ส่งในชื่อ app_name = " & If(_service Is Nothing, If(_result.AppName, ""), If(String.IsNullOrWhiteSpace(_result.AppName), _service.DefaultAppName, _result.AppName)) &
                            " (แก้ได้ในไฟล์ตั้งค่า overview.appName) · ตั้งค่ามีผลทันทีหลังกดตกลง"
        End Sub

        ''' <summary>อ่านค่าจากช่องกลับเข้า _result — คืนข้อความปัญหา (ว่าง = ผ่าน)</summary>
        Private Function ReadValues() As String
            _result.Enabled = _enabled.Checked
            _result.Mode = DirectCast(_mode.SelectedItem, ModeItem).Key
            _result.Server = _server.Text.Trim()
            _result.Port = CInt(_port.Value)
            _result.Database = _database.Text.Trim()
            _result.User = _user.Text.Trim()
            If _passwordTouched Then _result.SetPassword(_password.Text)
            _result.Table = _table.Text.Trim()
            _result.Hcode = _hcode.Text.Trim()
            _result.Department = _department.Text.Trim()
            _result.Normalize()
            If _result.Table.Length > 0 AndAlso Not OverviewConfig.IsValidTableName(_result.Table) Then
                Return "ชื่อตารางรวมไม่ถูกต้อง (ใช้ได้เฉพาะ a-z 0-9 _ และรูปแบบ ฐานข้อมูล.ตาราง)"
            End If
            If _result.Enabled AndAlso Not _result.IsConfigured Then
                Return "เปิดส่งแล้วต้องกรอกเครื่องแม่ข่ายและผู้ใช้ของฐานข้อมูลที่เก็บ log"
            End If
            Return ""
        End Function

        Private Sub OkClick(sender As Object, e As EventArgs)
            Dim problem = ReadValues()
            If problem.Length > 0 Then
                MessageBox.Show(Me, problem, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If
            DialogResult = DialogResult.OK
            Close()
        End Sub

        Private Async Sub TestClick(sender As Object, e As EventArgs)
            Dim problem = ReadValues()
            If problem.Length > 0 Then
                _testResult.ForeColor = Color.DarkOrange
                _testResult.Text = problem
                Return
            End If
            Dim store As MySqlOverviewStore
            Try
                store = MySqlOverviewStore.FromConfig(_result, If(_service Is Nothing, "", _service.DefaultAppName))
            Catch ex As Exception
                _testResult.ForeColor = Color.DarkOrange
                _testResult.Text = ex.Message
                Return
            End Try
            _testButton.Enabled = False
            _testResult.ForeColor = SystemColors.ControlText
            _testResult.Text = "กำลังเชื่อมต่อ " & store.Target & " …"
            Dim ok = False
            Try
                Using cts As New CancellationTokenSource(TimeSpan.FromSeconds(25))
                    Dim sample = If(_service Is Nothing, Nothing, _service.Recorder.TestEntry())
                    _testResult.Text = Await store.TestAsync(sample, cts.Token)
                    ok = True
                End Using
            Catch ex As Exception
                _testResult.Text = "ไม่สำเร็จ — " & MySqlOverviewStore.FriendlyError(ex.Message)
            End Try
            _testResult.ForeColor = If(ok, Color.ForestGreen, Color.Firebrick)
            _testButton.Enabled = True
            If ok AndAlso _service IsNot Nothing Then _service.RetryNow()
        End Sub

        Private Sub UpdateStatus()
            If _service Is Nothing Then
                _status.Text = ""
                Return
            End If
            Dim st = _service.Status()
            Dim cfg = _service.Config
            Dim line1 = If(cfg.IsConfigured, "ใช้อยู่: " & cfg.DescribeTarget() & " · ผู้ใช้ " & cfg.User, "ยังไม่ได้ตั้งค่าการเชื่อมต่อ")
            _status.Text = line1 & Environment.NewLine & MySqlOverviewStore.StatusText(st, Date.Now)
            _status.ForeColor = If(st.HasProblem, Color.DarkOrange, SystemColors.GrayText)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _clock.Dispose()
            MyBase.Dispose(disposing)
        End Sub
    End Class

End Namespace
