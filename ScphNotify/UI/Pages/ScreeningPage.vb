''' <summary>
''' การแจ้งเตือน (เดิม "ที่ต้องคัดกรองในปี" เปลี่ยนชื่อ 21 ธ.ค. 2569) — รวมสิ่งที่ SYS_VN_PRE_SCRIPT ของ HOSxP เด้ง showmessage ทีละกล่องตอนเลือก VN
''' มาไว้ในหน้าเดียว (เพิ่ม 18 ธ.ค. 2569)
''' - คลินิกเบาหวาน/ความดัน: ตา ไต เท้า และ LAB ประจำปี (HtDmCheckLabComplete)
''' - กลุ่มเสี่ยงที่ต้องคัดกรอง Chest X-Ray (patientRequiredChestXrayScreening)
''' - ยา Clozapine ต้องตรวจ CBC ในรอบปี
''' - Hb Typing (labHbTyping) · คลินิกจิตเวช ประเมินการทำร้ายตนเอง (PsychiatricClinicCheckHurtYourself)
''' เรียง "ต้องทำ" ขึ้นก่อน · ไม่กรองตามแผนกเหมือนสคริปต์เดิม เพราะหน้านี้ผู้ใช้เปิดดูเอง
''' </summary>
Public Class ScreeningPage
    Implements IPatientPage

    Private _boundKey As String
    Private _snap As PatientSnapshot
    Private _requestId As Integer
    Private _result As YearScreening

    ''' <summary>ข้อความเตือนขอบเขตข้อมูล — แสดงตลอด ใต้แถบสรุป</summary>
    Private Const ScopeNotice As String =
        "ตรวจสอบจากข้อมูลใน HIS ของโรงพยาบาลเท่านั้น — การตรวจหรือคัดกรองที่หน่วยบริการอื่น " &
        "(โรงพยาบาลอื่น รพ.สต. คลินิก) จะไม่ถูกนับ ควรซักประวัติผู้ป่วยก่อนสั่งตรวจซ้ำ"

    Public Sub New()
        InitializeComponent()
        flpChecks.Padding = New Padding(0, 0, 0, 12)

        ' แถบเตือนขอบเขตข้อมูล อยู่ใต้แถบสรุป (แทรกลำดับ dock ก่อน pnlSummary = อยู่ถัดลงมา)
        Dim pnlScope As New Panel With {.Dock = DockStyle.Top, .Height = Theme.Scale(Me, 56), .Padding = New Padding(0, 0, 0, 12)}
        ' พื้นเข้ม ตัวอักษรแดงสว่าง (red-400) — แดงเข้มบนพื้นเข้มจะอ่านยาก สีนี้ยังต่างจากพื้นราว 5 เท่า
        Dim bnScope As New InfoBanner With {.Dock = DockStyle.Fill, .Strong = True, .StrongTextColor = Color.FromArgb(248, 113, 113)}
        bnScope.ShowMessage(ScopeNotice, AlertLevel.Warning, IconKind.Info)
        pnlScope.Controls.Add(bnScope)
        Controls.Add(pnlScope)
        Controls.SetChildIndex(pnlScope, Controls.GetChildIndex(pnlSummary))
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
        LoadAsync(force:=True)
    End Sub

    Private Async Sub LoadAsync(Optional force As Boolean = False)
        If _snap Is Nothing Then Return
        _requestId += 1
        Dim id = _requestId
        Dim hn = _snap.Hn
        emptyChecks.ShowBusy("กำลังตรวจ...", "กำลังตรวจการแจ้งเตือนของผู้ป่วยจาก HOSxP", IconKind.Bell)
        emptyChecks.Visible = True
        flpChecks.Visible = False
        bnSummary.ShowMessage("กำลังตรวจ...", AlertLevel.Info, IconKind.Clock)
        btnReload.Enabled = False
        Try
            ' ใช้ผลชุดเดียวกับตัวเลขบนเมนู (ตรวจไว้แล้วตอนเปลี่ยนผู้ป่วย) · กด "ตรวจใหม่" = ตรวจซ้ำ
            Dim result = Await ScreeningService.GetAsync(_snap, force)
            If id <> _requestId OrElse _snap Is Nothing OrElse _snap.Hn <> hn Then Return
            _result = result
            Render()
        Catch ex As Exception
            If id <> _requestId Then Return
            ShowState("ตรวจไม่สำเร็จ", ex.Message, IconKind.Warning)
            bnSummary.ShowMessage("ตรวจรายการที่ต้องคัดกรองไม่สำเร็จ", AlertLevel.Danger, IconKind.Warning)
        Finally
            If id = _requestId Then btnReload.Enabled = True
        End Try
    End Sub

    Private Sub ShowState(title As String, description As String, icon As IconKind)
        emptyChecks.Busy = False
        emptyChecks.Title = title
        emptyChecks.Description = description
        emptyChecks.IconKind = icon
        emptyChecks.Visible = True
        flpChecks.Visible = False
    End Sub

    '──────────────── แสดงผล ────────────────

    Private Shared Function Order(s As ScreeningStatus) As Integer
        Select Case s
            Case ScreeningStatus.Due : Return 0
            Case ScreeningStatus.Notice : Return 1
            Case ScreeningStatus.Done : Return 2
            Case ScreeningStatus.Unavailable : Return 3
            Case Else : Return 4
        End Select
    End Function

    Private Shared Function StatusText(s As ScreeningStatus) As String
        Select Case s
            Case ScreeningStatus.Due : Return "ต้องทำ"
            Case ScreeningStatus.Notice : Return "แจ้งเตือน"
            Case ScreeningStatus.Done : Return "ครบแล้ว"
            Case ScreeningStatus.Unavailable : Return "ตรวจไม่ได้"
            Case Else : Return "ไม่ต้องทำ"
        End Select
    End Function

    Private Shared Function StatusLevel(s As ScreeningStatus) As AlertLevel
        Select Case s
            Case ScreeningStatus.Due : Return AlertLevel.Danger
            Case ScreeningStatus.Notice : Return AlertLevel.Warning
            Case ScreeningStatus.Done : Return AlertLevel.Success
            Case Else : Return AlertLevel.Neutral
        End Select
    End Function

    Private Shared Function CheckIcon(c As ScreeningCheck) As IconKind
        Select Case c.Key
            Case "dmrem" : Return IconKind.Check
            Case "dmht" : Return IconKind.ClipboardCheck
            Case "cxr" : Return IconKind.Activity
            Case "hbv", "hcv" : Return IconKind.Flask
            Case "clozapine" : Return IconKind.Pill
            Case "hbtyping" : Return IconKind.Droplet
            Case "psych" : Return IconKind.HeartPulse
            Case Else : Return IconKind.Info
        End Select
    End Function

    Private Sub Render()
        Dim r = _result
        lblTitle.Text = If(r.FiscalYear = "", "การแจ้งเตือน", $"การแจ้งเตือน · ปีงบ {r.FiscalYear}")

        If r.Checks.Count = 0 Then
            ShowState("ปิดการแจ้งเตือนไว้ทุกเรื่อง", "เปิดได้ที่เมนู ตั้งค่า › การแจ้งเตือน", IconKind.Bell)
            bnSummary.ShowMessage("ปิดการแจ้งเตือนไว้ทุกเรื่องบนเครื่องนี้", AlertLevel.Info, IconKind.Info)
            Return
        End If
        Dim checks = r.Checks.OrderBy(Function(c) Order(c.Status)).ToList()
        Dim due = checks.Where(Function(c) c.Status = ScreeningStatus.Due OrElse c.Status = ScreeningStatus.Notice).ToList()
        If due.Count = 0 Then
            bnSummary.ShowMessage($"ไม่มีรายการที่ต้องทำเพิ่มในปีงบ {r.FiscalYear}", AlertLevel.Success, IconKind.Check)
        Else
            bnSummary.ShowMessage($"ต้องทำ {due.Count} รายการ: " & String.Join(" · ", due.Select(Function(c) c.Title)),
                                  AlertLevel.Danger, IconKind.Warning)
        End If

        flpChecks.SuspendLayout()
        Try
            For Each old In flpChecks.Controls.Cast(Of Control)().ToList()
                flpChecks.Controls.Remove(old)
                old.Dispose()
            Next
            For Each c In checks
                flpChecks.Controls.Add(BuildCard(c))
            Next
        Finally
            flpChecks.ResumeLayout(True)
        End Try
        emptyChecks.Busy = False
        emptyChecks.Visible = False
        flpChecks.Visible = True
        LayoutCards()
    End Sub

    Private Function BuildCard(c As ScreeningCheck) As CardPanel
        ' เรื่องที่ใช้เวลานาน บอกเวลาไว้ท้ายบรรทัดเกณฑ์ — ใช้หาว่าคำสั่งไหนทำให้หน้าช้า
        Dim rule = c.Rule & If(c.ElapsedSeconds >= 3, $"  ·  ใช้เวลาตรวจ {c.ElapsedSeconds:0.0} วินาที", "")
        Dim card As New CardPanel With {
            .Title = c.Title,
            .Subtitle = rule,
            .IconKind = CheckIcon(c),
            .IconLevel = StatusLevel(c.Status),
            .Padding = New Padding(16, 14, 16, 14),
            .Margin = New Padding(0, 0, 0, 12),
            .Tag = c}

        Dim lines As New List(Of String)
        If c.Detail <> "" Then lines.Add(c.Detail)
        For Each item In c.Items
            lines.Add("•  " & item)
        Next
        Dim lbl As New Label With {
            .Dock = DockStyle.Fill,
            .AutoSize = False,
            .Text = String.Join(Environment.NewLine, lines),
            .Font = Theme.UiFont(If(c.Status = ScreeningStatus.Due, 10.5F, 10.0F), If(c.Status = ScreeningStatus.Due, FontStyle.Bold, FontStyle.Regular)),
            .ForeColor = If(c.Status = ScreeningStatus.Due, Theme.DangerText,
                         If(c.Status = ScreeningStatus.Notice, Theme.WarningText,
                         If(c.Status = ScreeningStatus.Done, Theme.SuccessText, Theme.TextSecondary))),
            .BackColor = Theme.Surface,
            .UseMnemonic = False}
        card.Controls.Add(lbl)

        ' ป้ายสถานะ (ต้องทำ / ครบแล้ว / ...) บรรทัดแรกในการ์ด — มุมขวาของหัวการ์ดแคบเกินจนข้อความถูกตัด
        Dim chipRow As New Panel With {.Dock = DockStyle.Top, .Height = Theme.Scale(Me, 34), .BackColor = Theme.Surface, .Name = "chipRow"}
        Dim chipIcon = If(c.Status = ScreeningStatus.Due, IconKind.Warning,
                       If(c.Status = ScreeningStatus.Done, IconKind.Check,
                       If(c.Status = ScreeningStatus.Notice, IconKind.Info, IconKind.None)))
        chipRow.Controls.Add(New StatusChip(StatusText(c.Status), StatusLevel(c.Status), chipIcon) With {.Location = New Point(0, 2)})
        card.Controls.Add(chipRow)   ' เพิ่มทีหลัง = dock ก่อน → อยู่บนข้อความ
        Return card
    End Function

    ''' <summary>การ์ดกว้างเต็มหน้า สูงพอดีข้อความ (FlowLayoutPanel ไม่ยืดความกว้างให้เอง)</summary>
    Private Sub LayoutCards()
        If flpChecks.Controls.Count = 0 Then Return
        Dim w = flpChecks.ClientSize.Width - flpChecks.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 2
        If w < 200 Then Return
        flpChecks.SuspendLayout()
        For Each card In flpChecks.Controls.OfType(Of CardPanel)()
            card.Width = w
            Dim lbl = card.Controls.OfType(Of Label)().FirstOrDefault()
            Dim chrome = card.Height - card.DisplayRectangle.Height
            Dim chipRow = card.Controls.OfType(Of Panel)().FirstOrDefault(Function(p) p.Name = "chipRow")
            chrome += If(chipRow Is Nothing, 0, chipRow.Height)
            Dim textW = Math.Max(50, card.DisplayRectangle.Width)
            Dim textH = If(lbl Is Nothing OrElse lbl.Text = "", 0,
                           TextRenderer.MeasureText(lbl.Text, lbl.Font, New Size(textW, 0), TextFormatFlags.WordBreak).Height)
            card.Height = chrome + textH + Theme.Scale(Me, 4)
        Next
        flpChecks.ResumeLayout(True)
    End Sub

    Private Sub flpChecks_Resize(sender As Object, e As EventArgs) Handles flpChecks.Resize
        LayoutCards()
    End Sub

End Class
