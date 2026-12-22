Imports System.ComponentModel
Imports System.Text.RegularExpressions

''' <summary>
''' LAB โรค NCD (เพิ่ม 19 ธ.ค. 2569) — ผล LAB สำคัญของเบาหวาน / ไขมัน-หัวใจ / ไต ในหน้าเดียว
''' แต่ละรายการ: ค่าล่าสุด (สีแดง/ฟ้าเมื่ออยู่นอกค่าปกติของรายการ) · วันที่ · ครั้งก่อน (คนละวัน) และผลต่าง
''' eGFR บอกระยะ CKD (KDIGO) · ไขมันมี CVD Risk 10 ปีล่าสุด · คลิกรายการ = เปิดหน้าผล LAB ของรายการนั้น
''' ดูอย่างเดียว ไม่เขียนข้อมูลใด ๆ ลงฐานข้อมูล
''' </summary>
Public Class NcdLabPage
    Implements IPatientPage

    ''' <summary>รายการ LAB 1 แถวบนการ์ด</summary>
    Private Class NcdItem
        Public Sub New(title As String, match As Func(Of NcdLabResult, Boolean), Optional kind As String = "", Optional mapKey As String = "")
            Me.Title = title
            Me.Match = match
            Me.Kind = kind
            Me.MapKey = mapKey
        End Sub
        Public ReadOnly Property Title As String
        Public ReadOnly Property Match As Func(Of NcdLabResult, Boolean)
        ''' <summary>หัวข้อในหน้า "จับคู่รหัส" — จับคู่แล้วนับเฉพาะรหัสที่จับคู่ ไม่งั้นใช้ชื่อตาม Match</summary>
        Public ReadOnly Property MapKey As String

        Public Function IsMatch(r As NcdLabResult) As Boolean
            Dim map = CodeMappingService.Current
            If MapKey <> "" AndAlso map.IsMapped(MapKey) Then Return map.Contains(MapKey, r.LabCode)
            Return Match(r)
        End Function
        ''' <summary>"egfr" = แสดงระยะ CKD · "cvd" = แถว CVD Risk (ไม่ใช่ผล LAB)</summary>
        Public ReadOnly Property Kind As String
    End Class

    Private Class NcdGroup
        Public Property Title As String = ""
        Public Property Subtitle As String = ""
        Public Property Icon As IconKind
        Public Property Level As AlertLevel
        Public Property Items As New List(Of NcdItem)
    End Class

    Private Shared Function NameIs(pattern As String) As Func(Of NcdLabResult, Boolean)
        Dim re As New Regex(pattern, RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)
        Return Function(r) re.IsMatch(r.LabName)
    End Function

    Private Shared ReadOnly Groups As New List(Of NcdGroup) From {
        New NcdGroup With {
            .Title = "เบาหวาน", .Subtitle = "น้ำตาลในเลือดและไตจากเบาหวาน", .Icon = IconKind.Droplet, .Level = AlertLevel.Info,
            .Items = New List(Of NcdItem) From {
                New NcdItem("FBS", Function(r) Regex.IsMatch(r.LabName, "^(FBS|Fasting|Blood sugar|Glucose)", RegexOptions.IgnoreCase) AndAlso
                                               r.LabName.IndexOf("urine", StringComparison.OrdinalIgnoreCase) < 0, mapKey:=MappingCatalog.LabFbs),
                New NcdItem("HbA1C", NameIs("HbA1C|Glyco"), mapKey:=MappingCatalog.LabHbA1c),
                New NcdItem("Urine microalbumin", NameIs("malb|micro ?alb|UACR"), mapKey:=MappingCatalog.LabMalb)}},
        New NcdGroup With {
            .Title = "ไขมัน / หัวใจ", .Subtitle = "ไขมันในเลือดและความเสี่ยงโรคหัวใจ", .Icon = IconKind.HeartPulse, .Level = AlertLevel.Danger,
            .Items = New List(Of NcdItem) From {
                New NcdItem("Cholesterol", Function(r) r.LabName.IndexOf("cholesterol", StringComparison.OrdinalIgnoreCase) >= 0 AndAlso
                                                       Not Regex.IsMatch(r.LabName, "LDL|HDL|VLDL", RegexOptions.IgnoreCase), mapKey:=MappingCatalog.LabChol),
                New NcdItem("LDL", Function(r) Regex.IsMatch(r.LabName, "LDL", RegexOptions.IgnoreCase) AndAlso
                                               Not Regex.IsMatch(r.LabName, "VLDL", RegexOptions.IgnoreCase), mapKey:=MappingCatalog.LabLdl),
                New NcdItem("HDL", NameIs("HDL"), mapKey:=MappingCatalog.LabHdl),
                New NcdItem("Triglyceride", NameIs("Triglyceride|^TG$"), mapKey:=MappingCatalog.LabTg),
                New NcdItem("CVD Risk 10 ปี", Function(r) False, "cvd")}},
        New NcdGroup With {
            .Title = "ไต", .Subtitle = "การทำงานของไต", .Icon = IconKind.Kidney, .Level = AlertLevel.Warning,
            .Items = New List(Of NcdItem) From {
                New NcdItem("Creatinine", Function(r) r.LabCode.Trim() = "1808" OrElse
                                                      Regex.IsMatch(r.LabName, "^Creatinine( ?\((blood|serum)\))?$", RegexOptions.IgnoreCase), mapKey:=MappingCatalog.LabCreatinine),
                New NcdItem("eGFR", NameIs("eGFR"), "egfr", mapKey:=MappingCatalog.LabEgfr),
                New NcdItem("Potassium", NameIs("^(Potassium|K)\b"), mapKey:=MappingCatalog.LabPotassium)}}}

    Private _boundKey As String
    Private _snap As PatientSnapshot
    Private _requestId As Integer
    Private _data As NcdLabData

    Public Sub New()
        InitializeComponent()
    End Sub

    Public Sub ResetBinding() Implements IPatientPage.ResetBinding
        _boundKey = Nothing
    End Sub

    Public Sub BindPatient(snap As PatientSnapshot) Implements IPatientPage.BindPatient
        Dim key = If(snap Is Nothing, "", $"{snap.Vn}|{snap.Hn}|{snap.LoadedAt.Ticks}")
        If key = _boundKey Then Return
        _boundKey = key
        _snap = snap
        If snap Is Nothing Then Return
        LoadAsync()
    End Sub

    Private Sub btnReload_Click(sender As Object, e As EventArgs) Handles btnReload.Click
        LoadAsync()
    End Sub

    Private Async Sub LoadAsync()
        If _snap Is Nothing Then Return
        _requestId += 1
        Dim id = _requestId
        Dim hn = _snap.Hn
        flpCards.Visible = False
        emptyNcd.Visible = True
        emptyNcd.ShowBusy("กำลังโหลดผล LAB...", "ดึงผล LAB เบาหวาน ไขมัน และไต 5 ปีย้อนหลังจาก HOSxP", IconKind.Flask)
        btnReload.Enabled = False
        Try
            Dim data = Await AppSession.Repository.GetNcdLabsAsync(hn)
            If id <> _requestId OrElse _snap Is Nothing OrElse _snap.Hn <> hn Then Return
            _data = data
            Render()
        Catch ex As Exception
            If id <> _requestId Then Return
            emptyNcd.Busy = False
            emptyNcd.IconKind = IconKind.Warning
            emptyNcd.Title = "โหลดผล LAB ไม่สำเร็จ"
            emptyNcd.Description = ex.Message
            bnSummary.ShowMessage("โหลดผล LAB ไม่สำเร็จ", AlertLevel.Danger, IconKind.Warning)
        Finally
            If id = _requestId Then btnReload.Enabled = True
        End Try
    End Sub

    '──────────────── แสดงผล ────────────────

    Private Sub Render()
        ' สรุปด้านบน: คลินิกที่ลงทะเบียน + จำนวนรายการที่ค่าล่าสุดอยู่นอกค่าปกติ
        Dim clinics As New List(Of String)
        If _snap.HasDmDiagnosis Then clinics.Add("เบาหวาน")
        If _snap.HasHtDiagnosis Then clinics.Add("ความดันโลหิตสูง")

        flpCards.SuspendLayout()
        Try
            For Each old In flpCards.Controls.Cast(Of Control)().ToList()
                flpCards.Controls.Remove(old)
                old.Dispose()
            Next
            Dim abnormal = 0
            For Each g In Groups
                Dim card = BuildCard(g, abnormal)
                flpCards.Controls.Add(card)
            Next

            Dim parts As New List(Of String)
            parts.Add(If(clinics.Count = 0, "ไม่พบการวินิจฉัยเบาหวาน / ความดันใน 1 ปี", "มีการวินิจฉัย" & String.Join(" และ", clinics) & " ใน 1 ปี"))
            parts.Add(If(abnormal = 0, "ค่าล่าสุดอยู่ในช่วงปกติทุกรายการ", $"ค่าล่าสุดนอกค่าปกติ {abnormal} รายการ"))
            bnSummary.ShowMessage(String.Join("  ·  ", parts), If(abnormal > 0, AlertLevel.Warning, AlertLevel.Info),
                                  If(abnormal > 0, IconKind.Warning, IconKind.Info))
        Finally
            flpCards.ResumeLayout(True)
        End Try
        emptyNcd.Busy = False
        emptyNcd.Visible = False
        flpCards.Visible = True
        LayoutCards()
    End Sub

    Private Function BuildCard(g As NcdGroup, ByRef abnormal As Integer) As CardPanel
        Dim card As New CardPanel With {
            .Title = g.Title, .Subtitle = g.Subtitle, .IconKind = g.Icon, .IconLevel = g.Level,
            .Padding = New Padding(14, 14, 14, 10), .Margin = New Padding(0, 0, 14, 14)}
        Dim rows As New List(Of NcdLabRow)
        For Each item In g.Items
            Dim row As New NcdLabRow With {.Dock = DockStyle.Top, .Height = Theme.Scale(Me, 62), .Title = item.Title}
            If item.Kind = "cvd" Then
                FillCvd(row)
            Else
                Dim all = _data.Results.Where(Function(r) item.IsMatch(r)).ToList()
                FillLab(row, item, all)
                If all.Count > 0 Then
                    Dim nameForLink = all(0).LabName
                    row.Cursor = Cursors.Hand
                    row.LinkHint = "คลิกเพื่อดูผล " & nameForLink & " ทั้งหมด"
                    AddHandler row.Click, Sub() OpenLab(nameForLink)
                End If
            End If
            If row.OutOfRange Then abnormal += 1
            rows.Add(row)
        Next
        ' Dock Top: เพิ่มจากล่างขึ้นบน แถวแรกจะอยู่บนสุด
        For i = rows.Count - 1 To 0 Step -1
            card.Controls.Add(rows(i))
        Next
        card.Tag = rows.Count
        Return card
    End Function

    Private Shared Function Fmt(d As Date) As String
        Return ThaiDate.ShortDate(d)
    End Function

    Private Sub FillLab(row As NcdLabRow, item As NcdItem, all As List(Of NcdLabResult))
        If all.Count = 0 Then
            row.ValueText = "-"
            row.Detail = "ไม่มีผลใน 5 ปีที่ผ่านมา"
            row.Level = AlertLevel.Neutral
            Return
        End If
        Dim latest = all(0)
        Dim prev = all.FirstOrDefault(Function(r) r.ReportDate.Date < latest.ReportDate.Date)
        row.ValueText = latest.ResultText.Trim()

        Dim range = ParseRange(latest.NormalValue)
        Dim v = latest.NumericValue
        row.Level = AlertLevel.Neutral
        If v.HasValue AndAlso range.HasLow AndAlso v.Value < range.Low Then
            row.Level = AlertLevel.Info
            row.OutOfRange = True
        ElseIf v.HasValue AndAlso range.HasHigh AndAlso v.Value > range.High Then
            row.Level = AlertLevel.Danger
            row.OutOfRange = True
        End If

        Dim detail As New List(Of String) From {Fmt(latest.ReportDate)}
        If latest.NormalValue.Trim() <> "" Then detail.Add("ปกติ " & latest.NormalValue.Trim())
        If prev IsNot Nothing Then
            Dim trend = ""
            If v.HasValue AndAlso prev.NumericValue.HasValue Then
                Dim diff = v.Value - prev.NumericValue.Value
                Dim digits = Math.Max(Decimals(latest.ResultText), Decimals(prev.ResultText))
                Dim txt = Math.Abs(diff).ToString("F" & digits.ToString(Globalization.CultureInfo.InvariantCulture), Globalization.CultureInfo.InvariantCulture)
                trend = If(Math.Abs(diff) < 0.0000001, "  (เท่าเดิม)", If(diff > 0, $"  ▲ {txt}", $"  ▼ {txt}"))
            End If
            detail.Add($"ครั้งก่อน {prev.ResultText.Trim()} ({Fmt(prev.ReportDate)}){trend}")
        End If
        row.Detail = String.Join("  ·  ", detail)

        If item.Kind = "egfr" AndAlso v.HasValue Then
            row.Badge = CkdStage(v.Value)
            row.BadgeLevel = If(v.Value < 30, AlertLevel.Danger, If(v.Value < 60, AlertLevel.Warning, AlertLevel.Success))
        End If
    End Sub

    Private Sub FillCvd(row As NcdLabRow)
        If _data.CvdError <> "" Then
            row.ValueText = "-"
            row.Detail = "อ่าน CVD Risk ไม่ได้"
            Return
        End If
        If Not _data.CvdPercent.HasValue Then
            row.ValueText = "-"
            row.Detail = "ไม่มีการประเมินใน 1 ปีที่ผ่านมา"
            Return
        End If
        Dim p = _data.CvdPercent.Value
        row.ValueText = p.ToString("0.00", Globalization.CultureInfo.InvariantCulture) & "%"
        row.Detail = If(_data.CvdDate.HasValue, "ประเมินเมื่อ " & Fmt(_data.CvdDate.Value), "")
        Dim lvl = CvdRiskLevel.FromScore(p)
        row.Badge = "เสี่ยง" & CvdRiskLevel.Names(lvl)
        row.BadgeColor = Theme.RiskColor(lvl)
        row.Level = If(p >= 20, AlertLevel.Danger, AlertLevel.Neutral)
        row.OutOfRange = p >= 20
    End Sub

    ''' <summary>ระยะ CKD ตาม eGFR (KDIGO): G1 ≥90 · G2 60–89 · G3a 45–59 · G3b 30–44 · G4 15–29 · G5 &lt;15</summary>
    Private Shared Function CkdStage(egfr As Double) As String
        If egfr >= 90 Then Return "CKD G1"
        If egfr >= 60 Then Return "CKD G2"
        If egfr >= 45 Then Return "CKD G3a"
        If egfr >= 30 Then Return "CKD G3b"
        If egfr >= 15 Then Return "CKD G4"
        Return "CKD G5"
    End Function

    Private Structure NormalRange
        Public HasLow As Boolean
        Public Low As Double
        Public HasHigh As Boolean
        Public High As Double
    End Structure

    ''' <summary>อ่านค่าปกติของ HOSxP เช่น "70-110", "70 - 110 mg/dL", "&lt;200", "&gt;40" — อ่านไม่ออก = ไม่ระบายสี</summary>
    Private Shared Function ParseRange(text As String) As NormalRange
        Dim r As New NormalRange()
        Dim t = If(text, "").Trim()
        Dim inv = Globalization.CultureInfo.InvariantCulture
        Dim m = Regex.Match(t, "(\d+(?:\.\d+)?)\s*[-–]\s*(\d+(?:\.\d+)?)")
        If m.Success Then
            r.HasLow = Double.TryParse(m.Groups(1).Value, Globalization.NumberStyles.Float, inv, r.Low)
            r.HasHigh = Double.TryParse(m.Groups(2).Value, Globalization.NumberStyles.Float, inv, r.High)
            Return r
        End If
        m = Regex.Match(t, "^[<≤]=?\s*(\d+(?:\.\d+)?)")
        If m.Success Then
            r.HasHigh = Double.TryParse(m.Groups(1).Value, Globalization.NumberStyles.Float, inv, r.High)
            Return r
        End If
        m = Regex.Match(t, "^[>≥]=?\s*(\d+(?:\.\d+)?)")
        If m.Success Then r.HasLow = Double.TryParse(m.Groups(1).Value, Globalization.NumberStyles.Float, inv, r.Low)
        Return r
    End Function

    Private Shared Function Decimals(text As String) As Integer
        Dim t = If(text, "").Trim()
        Dim i = t.IndexOf("."c)
        Return If(i < 0, 0, Math.Min(3, t.Length - i - 1))
    End Function

    ''' <summary>คลิกแถว = เปิดหน้าผล LAB ของรายการนั้น</summary>
    Private Sub OpenLab(labName As String)
        Dim shell = TryCast(FindForm(), MainShell)
        shell?.OpenLab(labName)
    End Sub

    ''' <summary>การ์ดกว้างเท่ากัน: กว้างพอ = 3 ใบต่อแถว ไม่งั้น 2 หรือ 1 · สูงตามจำนวนรายการ</summary>
    Private Sub LayoutCards()
        Dim cards = flpCards.Controls.OfType(Of CardPanel)().ToList()
        If cards.Count = 0 Then Return
        Dim gap = Theme.Scale(Me, 14)
        Dim avail = flpCards.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2
        If avail < 200 Then Return
        Dim minW = Theme.Scale(Me, 330)
        Dim perRow = Math.Max(1, Math.Min(3, (avail + gap) \ (minW + gap)))
        Dim w = (avail - gap * (perRow - 1)) \ perRow - 1
        flpCards.SuspendLayout()
        For i = 0 To cards.Count - 1
            Dim c = cards(i)
            c.Width = w
            c.Margin = New Padding(0, 0, If((i + 1) Mod perRow = 0, 0, gap), gap)
            Dim chrome = c.Height - c.DisplayRectangle.Height
            Dim rowsH = c.Controls.OfType(Of NcdLabRow)().Sum(Function(r) r.Height)
            c.Height = chrome + rowsH
        Next
        ' การ์ดในแถวเดียวกันสูงเท่ากัน ดูเป็นระเบียบ
        For start = 0 To cards.Count - 1 Step perRow
            Dim rowCards = cards.Skip(start).Take(perRow).ToList()
            Dim h = rowCards.Max(Function(c) c.Height)
            For Each c In rowCards
                c.Height = h
            Next
        Next
        flpCards.ResumeLayout(True)
    End Sub

    Private Sub flpCards_Resize(sender As Object, e As EventArgs) Handles flpCards.Resize
        LayoutCards()
    End Sub

End Class

''' <summary>แถวผล LAB 1 รายการบนการ์ด LAB โรค NCD — ชื่อ / ค่าล่าสุด (ตัวใหญ่) / รายละเอียด / ป้ายด้านขวา</summary>
Public Class NcdLabRow
    Inherits Control
    ' property ทุกตัวตั้งจากโค้ดตอนรันเท่านั้น — Hidden กันตัวตรวจ WFO1000 ของ .NET 10 (ไม่ให้หน้าออกแบบฟอร์มบันทึกค่า)

    Private _hover As Boolean

    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property Title As String = ""
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property ValueText As String = ""
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property Detail As String = ""
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property Level As AlertLevel = AlertLevel.Neutral
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property OutOfRange As Boolean
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property Badge As String = ""
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property BadgeLevel As AlertLevel = AlertLevel.Neutral
    ''' <summary>สีป้ายแบบกำหนดเอง (เช่น สีระดับ CVD Risk) — Empty = ใช้สีตาม BadgeLevel</summary>
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property BadgeColor As Color = Color.Empty
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property LinkHint As String = ""

    Public Sub New()
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
        SetStyle(ControlStyles.Selectable, False)
        BackColor = Theme.Surface
    End Sub

    Protected Overrides Sub OnMouseEnter(e As EventArgs)
        MyBase.OnMouseEnter(e)
        If LinkHint <> "" Then
            _hover = True
            Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        _hover = False
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        Using b As New SolidBrush(If(_hover, Theme.SurfaceAlt, BackColor))
            g.FillRectangle(b, ClientRectangle)
        End Using
        Gfx.HighQuality(g)

        Dim pad = Theme.Scale(Me, 6)
        Dim valueColor = If(Level = AlertLevel.Danger, Theme.Danger,
                         If(Level = AlertLevel.Info AndAlso OutOfRange, Theme.Info,
                         If(ValueText = "-", Theme.TextMuted, Theme.TextPrimary)))
        Dim valueFont = Theme.UiFont(15.0F, FontStyle.Bold)
        Dim titleFont = Theme.UiFont(10.0F, FontStyle.Bold)
        Dim detailFont = Theme.UiFont(8.75F)

        ' ป้ายขวาสุด (ระยะ CKD / ระดับ CVD)
        Dim right = Width - pad
        If Badge <> "" Then
            Dim bf = Theme.UiFont(8.5F, FontStyle.Bold)
            Dim sz = Gfx.Measure(Badge, bf)
            Dim bw = sz.Width + Theme.Scale(Me, 14)
            Dim bh = sz.Height + Theme.Scale(Me, 6)
            Dim br As New RectangleF(right - bw, Theme.Scale(Me, 8), bw, bh)
            Dim back As Color, fore As Color, accent As Color
            Theme.GetLevelColors(BadgeLevel, back, fore, accent)
            If BadgeColor <> Color.Empty Then
                back = Theme.WithAlpha(BadgeColor, 40)
                fore = Theme.Blend(BadgeColor, Color.Black, 0.3)
            End If
            Gfx.FillRounded(g, br, bh / 2.0F, back)
            Gfx.Text(g, Badge, bf, Rectangle.Round(br), fore, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            right = CInt(br.Left) - Theme.Scale(Me, 8)
        End If

        ' ค่าล่าสุด ชิดขวา
        Dim vs = Gfx.Measure(ValueText, valueFont)
        Dim valueRect As New Rectangle(right - vs.Width, 0, vs.Width + 2, Theme.Scale(Me, 34))
        Gfx.Text(g, ValueText, valueFont, valueRect, valueColor, TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)

        ' ชื่อรายการ + รายละเอียด
        Gfx.Text(g, Title, titleFont, New Rectangle(pad, 0, Math.Max(10, valueRect.Left - pad * 2), Theme.Scale(Me, 34)),
                 Theme.TextPrimary, TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis)
        Gfx.Text(g, Detail, detailFont, New Rectangle(pad, Theme.Scale(Me, 32), Width - pad * 2, Height - Theme.Scale(Me, 34)),
                 Theme.TextSecondary, TextFormatFlags.Left Or TextFormatFlags.Top Or TextFormatFlags.EndEllipsis)

        Using sep As New Pen(Theme.Border)
            g.DrawLine(sep, pad, Height - 1, Width - pad, Height - 1)
        End Using
    End Sub

End Class
