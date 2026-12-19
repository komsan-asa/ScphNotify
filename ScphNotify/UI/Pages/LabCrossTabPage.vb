''' <summary>
''' หน้า LAB Crosstab — เทียบผล LAB หลายรายการตามวันที่ (ออกแบบใหม่ 18 ธ.ค. 2569 ให้ใช้ง่ายขึ้น)
''' - รายการทางซ้ายเรียงตามที่ตรวจล่าสุด พร้อมผลล่าสุด · พิมพ์กรองทันที · Enter = ติ๊กรายการแรก
''' - ปุ่มชุดลัด: เบาหวาน / ไขมัน / ไต / CBC / ตับ — ติ๊กรายการในชุดที่ผู้ป่วยมีผลให้ทีเดียว
''' - ติ๊กแล้วตารางสร้างเองทันที (ไม่ต้องกด "สร้างตาราง") · คลิกป้ายด้านบนตารางเพื่อเอารายการออก
''' - เลือกช่วงเวลา 1 / 3 / 5 ปี / ทั้งหมด และสลับแถวเป็น LAB หรือวันที่ได้
''' - รายการที่เลือกไว้จำไว้ใช้กับผู้ป่วยคนถัดไป (ถ้าคนนั้นมีผลรายการนั้น)
''' </summary>
Public Class LabCrossTabPage
    Implements IPatientPage

    ''' <summary>ชุดลัด — ชื่อเทียบแบบตรงตัวหลังตัดวงเล็บท้ายชื่อ เช่น "Creatinine (blood)" = Creatinine · "~คำ" = ชื่อมีคำนี้</summary>
    Private Shared ReadOnly Presets As New List(Of Tuple(Of String, String())) From {
        Tuple.Create("เบาหวาน", {"FBS", "Blood sugar", "HbA1C", "Creatinine", "eGFR", "~Microalbumin"}),
        Tuple.Create("ไขมัน", {"Cholesterol", "Triglyceride", "HDL", "LDL", "HDL-C", "LDL-C", "HDL-Cholesterol", "LDL-Cholesterol"}),
        Tuple.Create("ไต", {"BUN", "Creatinine", "eGFR", "Sodium", "Potassium", "Chloride", "CO2", "Na", "K", "Cl", "Uric acid"}),
        Tuple.Create("CBC", {"Hb", "Hemoglobin", "Hct", "Hematocrit", "WBC", "Platelet", "Platelet count", "RBC", "MCV"}),
        Tuple.Create("ตับ", {"AST", "ALT", "SGOT", "SGPT", "Alk.phosphatase", "Albumin", "Total bilirubin", "Direct bilirubin", "Total protein"})}

    Private Shared ReadOnly PeriodYears As Integer() = {1, 3, 5, 0}
    Private Shared ReadOnly _lastSelection As New List(Of String)
    Private Shared _lastPeriod As Integer = 3
    Private Shared _lastPivot As Integer = 0

    Private _boundVn As String
    Private _snap As PatientSnapshot
    Private _all As New List(Of LabSummaryItem)
    Private ReadOnly _checked As New List(Of String)
    Private ReadOnly _cache As New Dictionary(Of String, List(Of LabPoint))(StringComparer.OrdinalIgnoreCase)
    Private _suppressCheck As Boolean
    Private _requestId As Integer
    Private WithEvents _searchDelay As New System.Windows.Forms.Timer() With {.Interval = 200}
    Private WithEvents _buildDelay As New System.Windows.Forms.Timer() With {.Interval = 350}

    Private ReadOnly flpPresets As New FlowLayoutPanel()
    Private ReadOnly pnlTableBar As New Panel()
    Private WithEvents segPeriod As New SegmentedControl()
    Private WithEvents segPivot As New SegmentedControl()
    Private ReadOnly lblInfo As New Label()
    Private ReadOnly tip As New ToolTip()

    Private Class LabOption
        Public Sub New(item As LabSummaryItem)
            Me.Item = item
        End Sub
        Public ReadOnly Property Item As LabSummaryItem
        Public Overrides Function ToString() As String
            Dim extra As New List(Of String)
            If Item.LastResult <> "" Then extra.Add(Item.LastResult)
            If Item.LastDate.HasValue Then extra.Add(ThaiDate.ShortDate(Item.LastDate.Value))
            Return If(extra.Count = 0, Item.Name, $"{Item.Name}   ·  {String.Join("  ·  ", extra)}")
        End Function
    End Class

    Public Sub New()
        InitializeComponent()
        GridStyler.Apply(dgvCross)
        dgvCross.AllowUserToResizeColumns = True
        btnBuild.Visible = False
        txtSearch.PlaceholderText = "ค้นหา LAB แล้วกด Enter เพื่อเลือก"
        lblSubtitle.Text = "ติ๊กรายการหรือกดชุดลัด ตารางสร้างเองทันที · คลิกป้ายด้านบนตารางเพื่อเอาออก"
        BuildExtraControls()
    End Sub

    Private Sub BuildExtraControls()
        ' ปุ่มชุดลัด ใต้ช่องค้นหา
        flpPresets.Dock = DockStyle.Top
        flpPresets.AutoSize = True
        flpPresets.AutoSizeMode = AutoSizeMode.GrowAndShrink
        flpPresets.Padding = New Padding(0, 0, 0, 8)
        Dim cap As New Label With {.Text = "ชุดลัด:", .AutoSize = True, .ForeColor = Theme.TextSecondary,
                                   .Font = Theme.UiFont(9.0F), .Margin = New Padding(0, 9, 4, 0)}
        flpPresets.Controls.Add(cap)
        For Each p In Presets
            Dim b As New ModernButton With {.Text = p.Item1, .Kind = ButtonVariant.Secondary, .AutoSize = True,
                                            .AutoSizeMode = AutoSizeMode.GrowAndShrink, .Margin = New Padding(0, 0, 6, 6),
                                            .Tag = p.Item2, .Font = Theme.UiFont(9.0F)}
            AddHandler b.Click, AddressOf OnPresetClick
            tip.SetToolTip(b, "ติ๊ก: " & String.Join(", ", p.Item2.Select(Function(x) x.TrimStart("~"c))))
            flpPresets.Controls.Add(b)
        Next
        cardItems.Controls.Add(flpPresets)
        cardItems.Controls.SetChildIndex(flpPresets, cardItems.Controls.GetChildIndex(pnlSearchGap))   ' อยู่ใต้ช่องค้นหา

        ' แถบเครื่องมือเหนือตาราง: ช่วงเวลา + แถวเป็น LAB/วันที่ + ข้อความสรุป
        pnlTableBar.Dock = DockStyle.Top
        pnlTableBar.Height = Theme.Scale(Me, 50)
        segPeriod.Items = {"1 ปี", "3 ปี", "5 ปี", "ทั้งหมด"}
        segPeriod.Size = New Size(Theme.Scale(Me, 260), Theme.Scale(Me, 36))
        segPeriod.Location = New Point(0, 0)
        segPivot.Items = {"แถว = LAB", "แถว = วันที่"}
        segPivot.Size = New Size(Theme.Scale(Me, 220), Theme.Scale(Me, 36))
        segPivot.Location = New Point(segPeriod.Right + Theme.Scale(Me, 12), 0)
        lblInfo.AutoSize = False
        lblInfo.AutoEllipsis = True
        lblInfo.ForeColor = Theme.TextSecondary
        lblInfo.Font = Theme.UiFont(9.0F)
        lblInfo.TextAlign = ContentAlignment.MiddleLeft
        lblInfo.Location = New Point(segPivot.Right + Theme.Scale(Me, 12), 0)
        lblInfo.Size = New Size(Theme.Scale(Me, 200), Theme.Scale(Me, 36))
        lblInfo.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        pnlTableBar.Controls.AddRange(New Control() {segPeriod, segPivot, lblInfo})
        cardTable.Controls.Add(pnlTableBar)   ' index สูงสุด = dock บนสุด เหนือป้ายรายการที่เลือก
        AddHandler pnlTableBar.Resize, Sub() lblInfo.Width = Math.Max(50, pnlTableBar.ClientSize.Width - lblInfo.Left)

        _suppressCheck = True
        segPeriod.SelectedIndex = _lastPeriod
        segPivot.SelectedIndex = _lastPivot
        _suppressCheck = False
    End Sub

    Public Sub ResetBinding() Implements IPatientPage.ResetBinding
        ' รายการที่เลือกไว้ไม่ต้องล้าง ยกเว้นเปลี่ยนผู้ป่วย
    End Sub

    Public Async Sub BindPatient(snap As PatientSnapshot) Implements IPatientPage.BindPatient
        Dim vn = If(snap?.Vn, "")
        If vn = _boundVn Then Return
        _boundVn = vn
        _snap = snap
        _checked.Clear()
        _cache.Clear()
        _all = New List(Of LabSummaryItem)
        _suppressCheck = True
        txtSearch.Text = ""
        _suppressCheck = False
        ResetTable()
        FillList()
        If snap Is Nothing Then Return

        Try
            clbItems.Enabled = False
            cardItems.HeaderRightText = "กำลังโหลด..."
            Dim items = Await AppSession.Repository.GetPatientLabSummaryAsync(snap.Hn)
            If _boundVn <> vn Then Return
            _all = items
            ' รายการที่เลือกไว้กับผู้ป่วยคนก่อน — ถ้าคนนี้มีผล เลือกให้เลย
            For Each n In _lastSelection
                Dim hit = _all.FirstOrDefault(Function(x) String.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))
                If hit IsNot Nothing AndAlso Not IsChecked(hit.Name) Then _checked.Add(hit.Name)
            Next
            FillList()
            If _checked.Count > 0 Then ScheduleBuild()
        Catch ex As Exception
            cardItems.HeaderRightText = "โหลดไม่สำเร็จ"
        Finally
            clbItems.Enabled = True
        End Try
    End Sub

    '──────────────── รายการ LAB ด้านซ้าย ────────────────

    Private Function IsChecked(name As String) As Boolean
        Return _checked.Any(Function(x) String.Equals(x, name, StringComparison.OrdinalIgnoreCase))
    End Function

    Private Sub FillList()
        Dim q = txtSearch.Text.Trim()
        Dim list = _all.Where(Function(x) q = "" OrElse x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList()
        If q <> "" Then list = list.OrderBy(Function(x) If(x.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase), 0, 1)).ToList()
        _suppressCheck = True
        clbItems.BeginUpdate()
        clbItems.Items.Clear()
        For Each x In list
            clbItems.Items.Add(New LabOption(x), IsChecked(x.Name))
        Next
        clbItems.EndUpdate()
        _suppressCheck = False
        cardItems.HeaderRightText = If(q = "", $"{_all.Count} รายการ", $"{list.Count}/{_all.Count}")
        UpdateSelectedInfo()
    End Sub

    Private Sub txtSearch_TextChanged(sender As Object, e As EventArgs) Handles txtSearch.TextChanged
        If _suppressCheck Then Return
        _searchDelay.Stop()
        _searchDelay.Start()
    End Sub

    Private Sub OnSearchDelay(sender As Object, e As EventArgs) Handles _searchDelay.Tick
        _searchDelay.Stop()
        FillList()
    End Sub

    Private Sub txtSearch_KeyDown(sender As Object, e As KeyEventArgs) Handles txtSearch.KeyDown
        Select Case e.KeyCode
            Case Keys.Enter
                e.SuppressKeyPress = True
                _searchDelay.Stop()
                FillList()
                If clbItems.Items.Count = 0 Then Return
                ' Enter = เลือกรายการแรกที่ตรงกับคำค้น แล้วล้างช่องค้นหาไว้พิมพ์รายการถัดไป
                Dim opt = DirectCast(clbItems.Items(0), LabOption)
                If Not IsChecked(opt.Item.Name) Then _checked.Add(opt.Item.Name)
                txtSearch.Text = ""
                FillList()
                ScheduleBuild()
            Case Keys.Down
                e.SuppressKeyPress = True
                If clbItems.Items.Count > 0 Then
                    clbItems.SelectedIndex = 0
                    clbItems.Focus()
                End If
            Case Keys.Escape
                e.SuppressKeyPress = True
                txtSearch.Text = ""
        End Select
    End Sub

    Private Sub clbItems_ItemCheck(sender As Object, e As ItemCheckEventArgs) Handles clbItems.ItemCheck
        If _suppressCheck Then Return
        Dim name = DirectCast(clbItems.Items(e.Index), LabOption).Item.Name
        If e.NewValue = CheckState.Checked Then
            If Not IsChecked(name) Then _checked.Add(name)
        Else
            _checked.RemoveAll(Function(x) String.Equals(x, name, StringComparison.OrdinalIgnoreCase))
        End If
        ' ItemCheck เกิดก่อนค่าเปลี่ยนจริง — อัปเดตป้ายหลังจากนี้
        BeginInvoke(New MethodInvoker(AddressOf UpdateSelectedInfo))
        ScheduleBuild()
    End Sub

    Private Sub OnPresetClick(sender As Object, e As EventArgs)
        Dim tokens = DirectCast(DirectCast(sender, Control).Tag, String())
        Dim added = 0
        For Each x In _all
            If MatchesPreset(x.Name, tokens) AndAlso Not IsChecked(x.Name) Then
                _checked.Add(x.Name)
                added += 1
            End If
        Next
        Dim btn = DirectCast(sender, ModernButton)
        If added = 0 AndAlso Not _all.Any(Function(x) MatchesPreset(x.Name, tokens)) Then
            lblInfo.Text = $"ผู้ป่วยรายนี้ไม่มีผล LAB ในชุด {btn.Text}"
            Return
        End If
        FillList()
        ScheduleBuild()
    End Sub

    Private Shared Function MatchesPreset(name As String, tokens As String()) As Boolean
        Dim baseName = name
        Dim p = baseName.IndexOf("("c)
        If p > 0 Then baseName = baseName.Substring(0, p)
        baseName = baseName.Trim()
        For Each t In tokens
            If t.StartsWith("~") Then
                If name.IndexOf(t.Substring(1), StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
            ElseIf String.Equals(baseName, t, StringComparison.OrdinalIgnoreCase) Then
                Return True
            End If
        Next
        Return False
    End Function

    Private Sub UpdateSelectedInfo()
        lblSelectedCount.Text = $"เลือก {_checked.Count} รายการ"
        btnClear.Enabled = _checked.Count > 0
        flpSelected.SuspendLayout()
        For Each c As Control In flpSelected.Controls.Cast(Of Control)().ToList()
            c.Dispose()
        Next
        flpSelected.Controls.Clear()
        For Each n In _checked
            Dim chip As New StatusChip(n & "  ×", AlertLevel.Primary, IconKind.Flask) With {
                .Margin = New Padding(0, 0, 6, 6), .Cursor = Cursors.Hand, .Tag = n}
            tip.SetToolTip(chip, "คลิกเพื่อเอา " & n & " ออก")
            AddHandler chip.Click, AddressOf OnChipClick
            flpSelected.Controls.Add(chip)
        Next
        flpSelected.ResumeLayout()
    End Sub

    Private Sub OnChipClick(sender As Object, e As EventArgs)
        Dim name = Convert.ToString(DirectCast(sender, Control).Tag)
        _checked.RemoveAll(Function(x) String.Equals(x, name, StringComparison.OrdinalIgnoreCase))
        BeginInvoke(New MethodInvoker(Sub()
                                          FillList()
                                          ScheduleBuild()
                                      End Sub))
    End Sub

    Private Sub btnClear_Click(sender As Object, e As EventArgs) Handles btnClear.Click
        _checked.Clear()
        _lastSelection.Clear()
        FillList()
        ResetTable()
    End Sub

    '──────────────── ตาราง ────────────────

    Private Sub ScheduleBuild()
        _buildDelay.Stop()
        _buildDelay.Start()
    End Sub

    Private Sub OnBuildDelay(sender As Object, e As EventArgs) Handles _buildDelay.Tick
        _buildDelay.Stop()
        BuildAsync()
    End Sub

    Private Sub segPeriod_SelectedIndexChanged(sender As Object, e As EventArgs) Handles segPeriod.SelectedIndexChanged
        If _suppressCheck Then Return
        _lastPeriod = segPeriod.SelectedIndex
        If _checked.Count > 0 Then BuildAsync()
    End Sub

    Private Sub segPivot_SelectedIndexChanged(sender As Object, e As EventArgs) Handles segPivot.SelectedIndexChanged
        If _suppressCheck Then Return
        _lastPivot = segPivot.SelectedIndex
        If _checked.Count > 0 Then BuildAsync()
    End Sub

    Private Sub ResetTable()
        _requestId += 1
        emptyCross.Busy = False
        emptyCross.IconKind = IconKind.Table
        dgvCross.Columns.Clear()
        dgvCross.Visible = False
        emptyCross.Visible = True
        emptyCross.Title = "ยังไม่ได้เลือกรายการ"
        emptyCross.Description = "ติ๊กรายการ LAB ทางซ้าย หรือกดชุดลัด เช่น ""เบาหวาน"" ""ไต"" ตารางจะสร้างให้ทันที"
        cardTable.HeaderRightText = ""
        lblInfo.Text = ""
    End Sub

    Private Async Sub BuildAsync()
        If _snap Is Nothing Then Return
        If _checked.Count = 0 Then
            ResetTable()
            Return
        End If
        _lastSelection.Clear()
        _lastSelection.AddRange(_checked)
        _requestId += 1
        Dim id = _requestId
        Dim labs = _checked.ToList()
        Dim hn = _snap.Hn
        Try
            ' โหลดเฉพาะรายการที่ยังไม่เคยโหลด (ติ๊กเพิ่มทีละรายการไม่ต้องโหลดทั้งหมดใหม่)
            Dim missing = labs.Where(Function(l) Not _cache.ContainsKey(l)).ToList()
            If missing.Count > 0 Then
                lblInfo.Text = "กำลังโหลด..."
                dgvCross.Visible = False
                emptyCross.Visible = True
                emptyCross.ShowBusy("กำลังโหลดผล LAB...", String.Join(", ", missing), IconKind.Table)
                Dim points = Await AppSession.Repository.GetLabHistoryAsync(hn, missing)
                If id <> _requestId OrElse _snap Is Nothing OrElse _snap.Hn <> hn Then Return
                For Each l In missing
                    Dim name = l
                    _cache(name) = points.Where(Function(p) String.Equals(p.LabName, name, StringComparison.OrdinalIgnoreCase)).ToList()
                Next
            End If
            If id <> _requestId Then Return
            Render(labs)
        Catch ex As Exception
            If id <> _requestId Then Return
            emptyCross.Busy = False
            lblInfo.Text = "สร้างตารางไม่สำเร็จ"
            ErrorDialog.ShowError(FindForm(), "สร้างตาราง LAB ไม่สำเร็จ", ex)
        End Try
    End Sub

    Private Function PeriodStart() As Date
        Dim n = PeriodYears(Math.Max(0, Math.Min(PeriodYears.Length - 1, segPeriod.SelectedIndex)))
        Return If(n = 0, Date.MinValue, Date.Today.AddYears(-n).AddDays(1))
    End Function

    Private Sub Render(labs As List(Of String))
        emptyCross.Busy = False
        emptyCross.IconKind = IconKind.Table
        Dim fromDate = PeriodStart()
        Dim points = labs.SelectMany(Function(l) _cache(l)).
                          Where(Function(p) p.ReportDate.HasValue AndAlso p.ReportDate.Value.Date >= fromDate).ToList()
        Dim dates = points.Select(Function(p) p.ReportDate.Value.Date).Distinct().OrderByDescending(Function(d) d).ToList()

        dgvCross.SuspendLayout()
        dgvCross.Rows.Clear()
        dgvCross.Columns.Clear()
        If segPivot.SelectedIndex = 0 Then
            ' แถว = LAB · คอลัมน์ = วันที่ (ล่าสุดอยู่ซ้าย)
            Dim first = GridStyler.AddTextColumn(dgvCross, "colLab", "รายการ", 22, minWidth:=150)
            first.Frozen = True
            For Each d In dates
                GridStyler.AddTextColumn(dgvCross, "d" & d.ToString("yyyyMMdd", Globalization.CultureInfo.InvariantCulture),
                                         ThaiDate.ShortDate(d), 10, DataGridViewContentAlignment.MiddleRight, 84)
            Next
            For Each lab In labs
                Dim cells As New List(Of Object) From {lab}
                For Each d In dates
                    cells.Add(CellText(points, lab, d))
                Next
                dgvCross.Rows.Add(cells.ToArray())
            Next
        Else
            ' แถว = วันที่ (ล่าสุดอยู่บน) · คอลัมน์ = LAB
            Dim first = GridStyler.AddTextColumn(dgvCross, "colDate", "วันที่รายงาน", 18, minWidth:=120)
            first.Frozen = True
            For Each lab In labs
                GridStyler.AddTextColumn(dgvCross, "lab_" & lab, lab, 14, DataGridViewContentAlignment.MiddleRight, 96)
            Next
            For Each d In dates
                Dim cells As New List(Of Object) From {ThaiDate.MediumDate(d)}
                For Each lab In labs
                    cells.Add(CellText(points, lab, d))
                Next
                dgvCross.Rows.Add(cells.ToArray())
            Next
        End If
        dgvCross.ResumeLayout()
        GridStyler.FitToContent(dgvCross)
        dgvCross.ClearSelection()

        Dim hasData = dates.Count > 0
        dgvCross.Visible = hasData
        emptyCross.Visible = Not hasData
        If Not hasData Then
            emptyCross.Title = "ไม่พบผล LAB ในช่วงเวลานี้"
            emptyCross.Description = "ลองกดปุ่ม ""ทั้งหมด"" เพื่อดูผลทุกปี"
        End If
        cardTable.HeaderRightText = $"{labs.Count} รายการ · {dates.Count} วันที่"
        lblInfo.Text = If(hasData, $"ล่าสุด {ThaiDate.MediumDate(dates(0))}  ·  เก่าสุด {ThaiDate.MediumDate(dates(dates.Count - 1))}", "")
    End Sub

    Private Shared Function CellText(points As List(Of LabPoint), lab As String, d As Date) As String
        Dim vals = points.Where(Function(p) p.ReportDate.Value.Date = d AndAlso String.Equals(p.LabName, lab, StringComparison.OrdinalIgnoreCase)).
                          Select(Function(p) p.ResultText.Trim()).Where(Function(v) v <> "").ToList()
        Return String.Join(" / ", vals)
    End Function

End Class
