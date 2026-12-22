''' <summary>
''' หน้าผล LAB (แทน dialogLab เดิม) — ออกแบบใหม่ 18 ธ.ค. 2569 ให้ค้นหาง่ายขึ้น
''' - ซ้าย: LAB ทุกรายการที่ผู้ป่วยเคยตรวจ (เรียงตามวันที่ตรวจล่าสุด) พร้อมผลล่าสุด วันที่ และจำนวนครั้ง
'''   พิมพ์ในช่องค้นหา = กรองทันที · Enter = แสดงรายการแรก · ลูกศรลง = เลื่อนไปที่รายการ · Esc = ล้างคำค้น · Ctrl+F = ไปช่องค้นหา
''' - คลิกรายการ = แสดงผลทันที (ไม่มีปุ่ม "แสดงผล" แล้ว) · ช่วงเวลาเป็นปุ่ม 1 ปี / 3 ปี / 5 ปี / ทั้งหมด
''' - เปลี่ยนผู้ป่วยแล้ว LAB ที่ดูล่าสุดจะเปิดให้อัตโนมัติ ถ้าผู้ป่วยคนใหม่มีผลรายการนั้น
''' </summary>
Public Class LabPage
    Implements IPatientPage

    ''' <summary>ช่วงเวลาตามปุ่ม segPeriod (จำนวนปีย้อนหลัง · 0 = ทั้งหมด)</summary>
    Private Shared ReadOnly PeriodYears As Integer() = {1, 3, 5, 0}
    Private Shared _lastLab As String = ""
    Private Shared _lastPeriod As Integer = 2

    Private _boundKey As String
    Private _snap As PatientSnapshot
    Private _summary As New List(Of LabSummaryItem)
    Private _rows As New List(Of LabResultRow)
    Private _points As New List(Of LabPoint)
    Private _selectedLab As String = ""
    Private _shownLab As String = ""
    Private _shownKey As String = ""
    Private _requestId As Integer
    Private _suppress As Boolean

    Public Sub New()
        InitializeComponent()
        GridStyler.Apply(dgvLab)
        GridStyler.AddTextColumn(dgvLab, "colDate", "วันที่รายงาน", 15)
        GridStyler.AddTextColumn(dgvLab, "colResult", "ผล", 11, DataGridViewContentAlignment.MiddleRight)
        GridStyler.AddTextColumn(dgvLab, "colFlag", "Flag", 8, DataGridViewContentAlignment.MiddleCenter, 50)
        GridStyler.AddTextColumn(dgvLab, "colNormal", "ค่าปกติ", 18)
        GridStyler.AddTextColumn(dgvLab, "colItem", "รายการ", 16)
        GridStyler.AddTextColumn(dgvLab, "colGroup", "กลุ่ม", 14)
        GridStyler.AddTextColumn(dgvLab, "colOrder", "เลขที่สั่ง", 12)
        chartLab.EmptyText = "ไม่มีผลที่เป็นตัวเลขสำหรับแสดงกราฟ"
        _suppress = True
        segPeriod.SelectedIndex = _lastPeriod
        _suppress = False
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = (Keys.Control Or Keys.F) Then
            txtSearch.Focus()
            txtSearch.SelectAll()
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Public Sub ResetBinding() Implements IPatientPage.ResetBinding
        _boundKey = Nothing
    End Sub

    Public Sub BindPatient(snap As PatientSnapshot) Implements IPatientPage.BindPatient
        Dim key = If(snap Is Nothing, "", $"{snap.Vn}|{snap.LoadedAt.Ticks}")
        If key = _boundKey Then Return
        Dim patientChanged = _snap Is Nothing OrElse snap Is Nothing OrElse _snap.Hn <> snap.Hn OrElse _snap.Vn <> snap.Vn
        _boundKey = key
        _snap = snap

        ' Ferritin (ตามการตั้งค่า cbFerritin) — อยู่ใต้รายการ LAB
        Dim showFerritin = AppSession.Display.ShowFerritin
        cardFerritin.Visible = showFerritin
        tlpLeft.RowStyles(1).Height = If(showFerritin, 150.0F, 0.0F)
        lstFerritin.Items.Clear()
        For Each f In If(snap?.FerritinResults, New List(Of String))
            lstFerritin.Items.Add(New ListEntry(f.Replace("(", "·  (")))
        Next
        lstFerritin.Visible = lstFerritin.Items.Count > 0
        lblNoFerritin.Visible = Not lstFerritin.Visible

        If snap Is Nothing Then Return
        If patientChanged Then
            ResetResults()
            _summary.Clear()
            _suppress = True
            txtSearch.Text = ""
            _suppress = False
            LoadSummaryAsync()
        End If
    End Sub

    '──────────────── รายการ LAB ด้านซ้าย ────────────────

    Private Async Sub LoadSummaryAsync()
        If _snap Is Nothing Then Return
        Dim hn = _snap.Hn
        lstLab.Items.Clear()
        cardList.HeaderRightText = ""
        ShowListMessage("กำลังโหลดรายการ LAB...")
        Try
            Dim items = Await AppSession.Repository.GetPatientLabSummaryAsync(hn)
            If _snap Is Nothing OrElse _snap.Hn <> hn Then Return
            _summary = items
            ApplyFilter()
            ' เปิด LAB ที่ดูล่าสุดให้อัตโนมัติ ถ้าผู้ป่วยคนนี้มีผลรายการนั้น
            If _lastLab <> "" Then SelectLab(_lastLab)
        Catch ex As Exception
            ShowListMessage("โหลดรายการ LAB ไม่สำเร็จ" & Environment.NewLine & ex.Message, isError:=True)
        End Try
    End Sub

    ''' <summary>กรองรายการตามคำในช่องค้นหา (ทันทีที่พิมพ์ ไม่ต้องกด Enter)</summary>
    Private Sub ApplyFilter()
        Dim term = txtSearch.Text.Trim()
        Dim filtered = _summary.Where(Function(x) term = "" OrElse x.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0).ToList()
        ' ชื่อที่ขึ้นต้นด้วยคำค้นมาก่อน (พิมพ์ "hb" แล้ว HbA1C มาก่อน MCHb) — OrderBy ของ LINQ คงลำดับเดิมในกลุ่มเดียวกัน
        If term <> "" Then
            filtered = filtered.OrderBy(Function(x) If(x.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase), 0, 1)).ToList()
        End If

        _suppress = True
        lstLab.BeginUpdate()
        Try
            lstLab.Items.Clear()
            For Each x In filtered
                lstLab.Items.Add(New ListEntry(x.Name, SummaryLine(x)) With {.Tag = x})
                If String.Equals(x.Name, _selectedLab, StringComparison.OrdinalIgnoreCase) Then lstLab.SelectedIndex = lstLab.Items.Count - 1
            Next
        Finally
            lstLab.EndUpdate()
            _suppress = False
        End Try

        cardList.HeaderRightText = If(term = "", $"{_summary.Count} รายการ", $"{filtered.Count}/{_summary.Count}")
        If _summary.Count = 0 Then
            ShowListMessage("ผู้ป่วยรายนี้ยังไม่มีผล LAB")
        ElseIf filtered.Count = 0 Then
            ShowListMessage($"ไม่พบ LAB ที่มีคำว่า ""{term}""" & Environment.NewLine & "กด Esc เพื่อล้างคำค้นหา")
        Else
            lblListEmpty.Visible = False
            lstLab.Visible = True
        End If
    End Sub

    Private Shared Function SummaryLine(x As LabSummaryItem) As String
        Dim parts As New List(Of String)
        If x.LastResult <> "" Then parts.Add("ล่าสุด " & x.LastResult)
        If x.LastDate.HasValue Then parts.Add(ThaiDate.ShortDate(x.LastDate.Value))
        parts.Add($"{x.Count} ครั้ง")
        Return String.Join("  ·  ", parts)
    End Function

    Private Sub ShowListMessage(text As String, Optional isError As Boolean = False)
        lblListEmpty.Text = text
        lblListEmpty.ForeColor = If(isError, Theme.Danger, Theme.TextMuted)
        lblListEmpty.Visible = True
        lstLab.Visible = False
    End Sub

    Private Sub txtSearch_TextChanged(sender As Object, e As EventArgs) Handles txtSearch.TextChanged
        If _suppress Then Return
        ApplyFilter()
    End Sub

    Private Sub txtSearch_KeyDown(sender As Object, e As KeyEventArgs) Handles txtSearch.KeyDown
        Select Case e.KeyCode
            Case Keys.Enter
                e.SuppressKeyPress = True
                If lstLab.Items.Count = 0 Then Return
                ' Enter = แสดงรายการแรกที่ตรงกับคำค้น
                _suppress = True
                lstLab.SelectedIndex = 0
                _suppress = False
                LoadSelectedNow()
            Case Keys.Down
                e.SuppressKeyPress = True
                If lstLab.Items.Count = 0 Then Return
                If lstLab.SelectedIndex < 0 Then lstLab.SelectedIndex = 0
                lstLab.Focus()
            Case Keys.Escape
                e.SuppressKeyPress = True
                txtSearch.Text = ""
        End Select
    End Sub

    Private Sub lstLab_SelectedIndexChanged(sender As Object, e As EventArgs) Handles lstLab.SelectedIndexChanged
        If _suppress Then Return
        ' รอสั้น ๆ ก่อนโหลด — กดลูกศรเลื่อนผ่านหลายรายการจะไม่ยิงคำสั่งค้นทุกรายการ
        tmrSelect.Stop()
        tmrSelect.Start()
    End Sub

    Private Sub lstLab_MouseClick(sender As Object, e As MouseEventArgs) Handles lstLab.MouseClick
        LoadSelectedNow()
    End Sub

    Private Sub lstLab_KeyDown(sender As Object, e As KeyEventArgs) Handles lstLab.KeyDown
        If e.KeyCode = Keys.Enter Then
            e.SuppressKeyPress = True
            LoadSelectedNow()
        ElseIf e.KeyCode = Keys.Up AndAlso lstLab.SelectedIndex <= 0 Then
            e.SuppressKeyPress = True
            txtSearch.Focus()
        End If
    End Sub

    Private Sub tmrSelect_Tick(sender As Object, e As EventArgs) Handles tmrSelect.Tick
        LoadSelectedNow()
    End Sub

    Private Sub LoadSelectedNow()
        tmrSelect.Stop()
        Dim entry = TryCast(lstLab.SelectedItem, ListEntry)
        If entry Is Nothing Then Return
        Dim name = entry.Title
        If name = _shownLab AndAlso _shownKey = PeriodKey() Then Return
        _selectedLab = name
        LoadResultsAsync(name)
    End Sub

    Private Sub SelectLab(name As String)
        For i = 0 To lstLab.Items.Count - 1
            If String.Equals(lstLab.Items(i).ToString(), name, StringComparison.OrdinalIgnoreCase) Then
                _suppress = True
                lstLab.SelectedIndex = i
                _suppress = False
                LoadSelectedNow()
                Return
            End If
        Next
    End Sub

    ''' <summary>
    ''' เปิดผลของรายการนี้ (เรียกจากหน้า LAB โรค NCD) — รายการโหลดเสร็จแล้วเลือกเลย
    ''' ยังโหลดไม่เสร็จ = จำไว้ แล้ว LoadSummaryAsync เลือกให้ตอนโหลดเสร็จ
    ''' </summary>
    Public Sub ShowLab(labName As String)
        If String.IsNullOrWhiteSpace(labName) Then Return
        _lastLab = labName
        If _summary.Count = 0 Then Return
        _suppress = True
        txtSearch.Text = ""
        _suppress = False
        ApplyFilter()
        SelectLab(labName)
    End Sub

    '──────────────── ผลของ LAB ที่เลือก ────────────────

    ''' <summary>ช่วงปี พ.ศ. ของปุ่มที่เลือก · คืนจำนวนปีย้อนหลัง (0 = ทั้งหมด)</summary>
    Private Function CurrentYears(ByRef y1 As Integer, ByRef y2 As Integer) As Integer
        Dim idx = Math.Max(0, Math.Min(PeriodYears.Length - 1, segPeriod.SelectedIndex))
        Dim n = PeriodYears(idx)
        y2 = Date.Today.Year + 543
        y1 = If(n = 0, 2400, y2 - n + 1)
        Return n
    End Function

    Private Function PeriodKey() As String
        Dim y1, y2 As Integer
        CurrentYears(y1, y2)
        Return $"{y1}-{y2}"
    End Function

    ''' <summary>ข้อความช่วงเวลา เช่น "ย้อนหลัง 5 ปี (พ.ศ. 2565–2569)" — ใช้ทั้งบนหน้าจอและหัวรายงานพิมพ์</summary>
    Private Function PeriodText() As String
        Dim y1, y2 As Integer
        Dim n = CurrentYears(y1, y2)
        Return If(n = 0, "ทุกปี", $"ย้อนหลัง {n} ปี (พ.ศ. {y1}–{y2})")
    End Function

    Private Async Sub LoadResultsAsync(lab As String)
        If _snap Is Nothing OrElse lab = "" Then Return
        _requestId += 1
        Dim id = _requestId
        Dim y1, y2 As Integer
        CurrentYears(y1, y2)
        Dim hn = _snap.Hn

        lblLabName.Text = lab
        ShowInfo("กำลังโหลด...", False)
        dgvLab.Visible = False
        chartLab.Visible = False
        emptyLab.Visible = True
        emptyLab.ShowBusy("กำลังโหลดผล " & lab & "...", "ดึงผล LAB ย้อนหลังจาก HOSxP", IconKind.Flask)
        UseWaitCursor = True
        Try
            Dim repo = AppSession.Repository
            Dim rows = Await repo.GetLabResultsAsync(hn, y1, y2, lab)
            Dim points = Await repo.GetLabChartAsync(hn, y1, y2, lab)
            If id <> _requestId OrElse _snap Is Nothing OrElse _snap.Hn <> hn Then Return
            _rows = rows
            _points = points
            _shownLab = lab
            _shownKey = PeriodKey()
            _lastLab = lab
            FillGrid()
            FillChart()
            If _rows.Count = 0 AndAlso PeriodYears(segPeriod.SelectedIndex) <> 0 Then
                ShowInfo($"ไม่พบผลในช่วง{PeriodText()} — ลองกดปุ่ม ""ทั้งหมด""", True)
            Else
                ShowInfo($"พบ {_rows.Count} ครั้ง  ·  {PeriodText()}", False)
            End If
            ' LAB Gateway ต่อไม่ได้ — ผลแสดงครบ แต่ไม่มีธงค่าผิดปกติ (ตั้งค่าที่ Ctrl+F6 › LAB Gateway…)
            If Not repo.IsDemo AndAlso _rows.Count > 0 AndAlso MySqlHosRepository.LastGatewayProblem <> "" Then
                lblResultInfo.Text &= "  ·  ไม่มีธงค่าผิดปกติ: ต่อ LAB Gateway ไม่ได้"
            End If
        Catch ex As Exception
            If id <> _requestId Then Return
            ShowInfo("โหลดผล LAB ไม่สำเร็จ", True)
            ErrorDialog.ShowError(FindForm(), "โหลดผล LAB ไม่สำเร็จ", ex)
        Finally
            If id = _requestId Then
                UseWaitCursor = False
                UpdateView()
            End If
        End Try
    End Sub

    Private Sub ResetResults()
        _requestId += 1
        tmrSelect.Stop()
        _rows.Clear()
        _points.Clear()
        _shownLab = ""
        _shownKey = ""
        _selectedLab = ""
        dgvLab.Rows.Clear()
        chartLab.SetData(Nothing)
        lblLabName.Text = "เลือก LAB จากรายการทางซ้าย"
        ShowInfo("", False)
        UseWaitCursor = False
        UpdateView()
    End Sub

    Private Sub ShowInfo(text As String, isError As Boolean)
        lblResultInfo.Text = text
        lblResultInfo.ForeColor = If(isError, Theme.Danger, Theme.TextSecondary)
    End Sub

    Private Sub FillGrid()
        dgvLab.Rows.Clear()
        For Each r In _rows
            dgvLab.Rows.Add(ThaiDate.MediumDate(r.ReportDate), r.Result, r.Flag, r.NormalValue, r.ItemName, r.SubGroup, r.OrderNumber)
        Next
        GridStyler.FitToContent(dgvLab)
        dgvLab.ClearSelection()
    End Sub

    Private Sub FillChart()
        chartLab.SetData(_points.Where(Function(p) p.NumericValue.HasValue).
                                 OrderBy(Function(p) p.ReportDate.GetValueOrDefault()).
                                 Select(Function(p) New ChartPoint(If(p.ReportDate.HasValue, ThaiDate.ShortDate(p.ReportDate.Value), "-"),
                                                                   p.NumericValue.Value, p.LabName)))
    End Sub

    Private Sub UpdateView()
        emptyLab.Busy = False
        emptyLab.IconKind = IconKind.Flask
        Dim hasData = _shownLab <> ""
        emptyLab.Visible = Not hasData
        dgvLab.Visible = hasData AndAlso segView.SelectedIndex = 0
        chartLab.Visible = hasData AndAlso segView.SelectedIndex = 1
        If hasData AndAlso _rows.Count = 0 AndAlso segView.SelectedIndex = 0 Then
            dgvLab.Visible = False
            emptyLab.Visible = True
            emptyLab.Title = "ไม่พบผล LAB"
            emptyLab.Description = $"ไม่พบผล {_shownLab} ในช่วง{PeriodText()} — ลองกดปุ่ม ""ทั้งหมด"""
        Else
            emptyLab.Title = "เลือกรายการ LAB ทางซ้าย"
            emptyLab.Description = "พิมพ์ชื่อ LAB ในช่องค้นหาแล้วกด Enter หรือคลิกที่รายการ ผลจะแสดงทันที"
        End If
    End Sub

    Private Sub segView_SelectedIndexChanged(sender As Object, e As EventArgs) Handles segView.SelectedIndexChanged
        UpdateView()
    End Sub

    Private Sub segPeriod_SelectedIndexChanged(sender As Object, e As EventArgs) Handles segPeriod.SelectedIndexChanged
        If _suppress Then Return
        _lastPeriod = segPeriod.SelectedIndex
        If _selectedLab <> "" Then LoadResultsAsync(_selectedLab)
    End Sub

    Private Sub dgvLab_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) Handles dgvLab.CellFormatting
        If e.RowIndex < 0 OrElse e.RowIndex >= _rows.Count Then Return
        Dim flag = _rows(e.RowIndex).Flag.Trim().ToUpperInvariant()
        Dim name = dgvLab.Columns(e.ColumnIndex).Name
        If name = "colResult" Then e.CellStyle.Font = Theme.UiFont(10.0F, FontStyle.Bold)
        If (name = "colFlag" OrElse name = "colResult") AndAlso flag <> "" Then
            If flag.StartsWith("H") OrElse flag.Contains("CRIT") OrElse flag.StartsWith("A") Then
                e.CellStyle.ForeColor = Theme.Danger
                e.CellStyle.Font = Theme.UiFont(10.0F, FontStyle.Bold)
            ElseIf flag.StartsWith("L") Then
                e.CellStyle.ForeColor = Theme.Info
                e.CellStyle.Font = Theme.UiFont(10.0F, FontStyle.Bold)
            End If
        End If
    End Sub

    Private Sub btnPrint_Click(sender As Object, e As EventArgs) Handles btnPrint.Click
        If _shownLab = "" OrElse (_rows.Count = 0 AndAlso _points.Count = 0) Then
            ShowInfo("เลือกรายการ LAB ที่มีผลก่อนพิมพ์รายงาน", True)
            Return
        End If
        LabReportPrinter.Preview(FindForm(), _snap, _shownLab, PeriodText(), _rows, chartLab)
    End Sub

End Class
