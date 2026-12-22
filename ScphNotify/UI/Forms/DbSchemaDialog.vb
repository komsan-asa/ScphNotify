Imports System.IO
Imports System.Text

''' <summary>
''' ตรวจโครงสร้างฐานข้อมูล — เปิดจากหน้าตั้งค่าฐานข้อมูล (ผ่านการล็อกอินผู้ดูแลระบบมาแล้ว)
'''
''' บอกว่าตาราง คอลัมน์ และฟังก์ชันที่ ScphNotify ต้องใช้ มีครบหรือไม่
'''   - ตารางเสริมของระบบคัดกรอง : กดปุ่มให้โปรแกรมสร้าง/เติมคอลัมน์ให้ได้
'''   - ของ HOSxP                : แจ้งอย่างเดียว โปรแกรมไม่แตะ เพราะเสี่ยงทำระบบโรงพยาบาลพัง
''' </summary>
Public Class DbSchemaDialog

    Private _report As DbSchemaChecker.Report
    Private _busy As Boolean

    Public Shared Sub ShowCheck(owner As IWin32Window)
        Using dlg As New DbSchemaDialog()
            If owner Is Nothing Then
                dlg.StartPosition = FormStartPosition.CenterScreen
                dlg.TopMost = True
            End If
            dlg.ShowDialog(owner)
        End Using
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        Icon = AppSession.AppIcon
        GridStyler.Apply(dgvResult)
        BuildColumns()
        tip.SetToolTip(btnFix, "สร้างหรือเติมคอลัมน์เฉพาะตารางเสริมของระบบคัดกรอง ไม่แตะตารางของ HOSxP")
        tip.SetToolTip(btnScript, "บันทึกคำสั่ง SQL ไว้ให้ผู้ดูแลระบบนำไปรันเองใน Navicat / HeidiSQL")
        lblSubtitle.Text = $"ฐานข้อมูล {AppConfig.Current.Database.Database} ที่ {AppConfig.Current.Database.Server}"
        RunCheckAsync()
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        NativeMethods.TrySetCaption(Me, Theme.Surface, Theme.TextPrimary, Theme.Border)
    End Sub

    Private Sub BuildColumns()
        dgvResult.Columns.Clear()
        dgvResult.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        GridStyler.AddTextColumn(dgvResult, "colKind", "ชนิด", 52, DataGridViewContentAlignment.MiddleLeft, 56)
        GridStyler.AddTextColumn(dgvResult, "colName", "ชื่อ", 160, DataGridViewContentAlignment.MiddleLeft, 150)
        GridStyler.AddTextColumn(dgvResult, "colOwner", "เจ้าของ", 92, DataGridViewContentAlignment.MiddleLeft, 92)
        GridStyler.AddTextColumn(dgvResult, "colStatus", "สถานะ", 150, DataGridViewContentAlignment.MiddleLeft, 130)
        GridStyler.AddTextColumn(dgvResult, "colPurpose", "ใช้ทำอะไร", 280, DataGridViewContentAlignment.MiddleLeft, 180)
    End Sub

    '──────────────── ตรวจ ────────────────

    Private Async Sub RunCheckAsync()
        If _busy Then Return
        SetBusy(True, "กำลังตรวจโครงสร้างฐานข้อมูล...")
        Try
            _report = Await DbSchemaChecker.RunAsync(AppSession.Repository)
            FillGrid()
            UpdateBanner()
        Catch ex As Exception
            banner.ShowMessage("ตรวจไม่สำเร็จ — " & ex.Message, AlertLevel.Danger, IconKind.Warning)
            ErrorDialog.ShowError(Me, "ตรวจโครงสร้างฐานข้อมูลไม่สำเร็จ", ex)
        Finally
            SetBusy(False, "")
        End Try
    End Sub

    Private Sub SetBusy(busy As Boolean, message As String)
        _busy = busy
        btnRecheck.Enabled = Not busy
        btnScript.Enabled = Not busy
        btnFix.Enabled = Not busy AndAlso _report IsNot Nothing AndAlso _report.Fixable.Count > 0
        If busy Then banner.ShowMessage(message, AlertLevel.Info, IconKind.Refresh)
        Cursor = If(busy, Cursors.WaitCursor, Cursors.Default)
    End Sub

    Private Sub FillGrid()
        dgvResult.SuspendLayout()
        Try
            dgvResult.Rows.Clear()
            ' เรียงให้ปัญหาขึ้นก่อน จะได้ไม่ต้องไล่หา
            Dim ordered = _report.Results.
                OrderBy(Function(r) If(r.Status = DbCheckStatus.Ok, 1, 0)).
                ThenBy(Function(r) If(r.Spec.Owner = DbObjectOwner.App, 0, 1)).
                ThenBy(Function(r) r.Spec.Name, StringComparer.Ordinal).ToList()
            For Each r In ordered
                Dim owner = If(r.Spec.Owner = DbObjectOwner.App, "ระบบคัดกรอง", "HOSxP")
                Dim status = r.StatusText
                If r.Status = DbCheckStatus.MissingColumns AndAlso r.Detail <> "" Then status &= $" ({r.Detail})"
                ' ฐานข้อมูล (เช่น LAB Gateway) บอกว่าต่อที่ไหน / ติดปัญหาอะไร ไว้หน้าคำอธิบาย
                Dim purpose = If(r.Spec.Kind = DbObjectKind.Schema AndAlso r.Detail <> "", r.Detail & " · " & r.Spec.Purpose, r.Spec.Purpose)
                Dim idx = dgvResult.Rows.Add(r.Spec.KindText, r.Spec.Name, owner, status, purpose)
                dgvResult.Rows(idx).Tag = r
            Next
            dgvResult.ClearSelection()
        Finally
            dgvResult.ResumeLayout()
        End Try
    End Sub

    Private Sub UpdateBanner()
        If _report Is Nothing Then Return

        If _report.FailedReason <> "" Then
            banner.ShowMessage("อ่านโครงสร้างฐานข้อมูลไม่ได้ — " & _report.FailedReason &
                               "  ·  ตรวจการเชื่อมต่อ หรือสิทธิ์ของบัญชีฐานข้อมูล",
                               AlertLevel.Danger, IconKind.Warning)
            Return
        End If

        If _report.AllOk Then
            banner.ShowMessage($"ครบทั้งหมด {_report.Ok} รายการ — ฐานข้อมูลพร้อมใช้งานทุกเมนู",
                               AlertLevel.Success, IconKind.Check)
            Return
        End If

        Dim parts As New List(Of String)
        If _report.Missing > 0 Then parts.Add($"ไม่พบ {_report.Missing}")
        If _report.Incomplete > 0 Then parts.Add($"คอลัมน์ไม่ครบ {_report.Incomplete}")
        Dim fixable = _report.Fixable.Count
        Dim admin = _report.NeedsAdmin.Count

        Dim msg = $"ครบ {_report.Ok} · " & String.Join(" · ", parts)
        If fixable > 0 Then msg &= $"  ·  โปรแกรมแก้ให้ได้ {fixable} รายการ (กดปุ่มด้านล่าง)"
        If admin > 0 Then msg &= $"  ·  อีก {admin} รายการเป็นของ HOSxP ต้องให้ผู้ดูแลระบบจัดการเอง"
        banner.ShowMessage(msg, If(admin > 0, AlertLevel.Danger, AlertLevel.Warning), IconKind.Warning)
    End Sub

    Private Sub dgvResult_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) Handles dgvResult.CellFormatting
        If e.RowIndex < 0 OrElse e.RowIndex >= dgvResult.Rows.Count Then Return
        Dim r = TryCast(dgvResult.Rows(e.RowIndex).Tag, DbCheckResult)
        If r Is Nothing Then Return
        Select Case e.ColumnIndex
            Case 1
                e.CellStyle.Font = Theme.UiFont(9.75F, FontStyle.Bold)
            Case 3
                Select Case r.Status
                    Case DbCheckStatus.Ok : e.CellStyle.ForeColor = Theme.SuccessText
                    Case DbCheckStatus.MissingColumns : e.CellStyle.ForeColor = Theme.WarningText
                    Case DbCheckStatus.Missing : e.CellStyle.ForeColor = Theme.Danger
                    Case Else : e.CellStyle.ForeColor = Theme.TextMuted
                End Select
                e.CellStyle.Font = Theme.UiFont(9.5F, FontStyle.Bold)
            Case 4
                e.CellStyle.ForeColor = Theme.TextSecondary
        End Select
    End Sub

    '──────────────── แก้ไข ────────────────

    Private Async Sub btnFix_Click(sender As Object, e As EventArgs) Handles btnFix.Click
        If _busy OrElse _report Is Nothing Then Return
        Dim items = _report.Fixable
        If items.Count = 0 Then Return

        Dim names = String.Join(Environment.NewLine, items.Select(
            Function(i) $"  · {i.Spec.Name}  ({i.StatusText})"))
        Dim answer = MessageBox.Show(
            Me,
            "จะสร้าง/ปรับตารางเสริมของระบบคัดกรองต่อไปนี้ในฐานข้อมูล " &
            AppConfig.Current.Database.Database & Environment.NewLine & Environment.NewLine & names &
            Environment.NewLine & Environment.NewLine &
            "ไม่แตะตารางของ HOSxP และไม่ลบข้อมูลเดิม (เพิ่มคอลัมน์อย่างเดียว)" & Environment.NewLine &
            "ดำเนินการต่อหรือไม่",
            "ยืนยันการปรับฐานข้อมูล", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
        If answer <> DialogResult.OK Then Return

        SetBusy(True, "กำลังปรับฐานข้อมูล...")
        Try
            Dim outcome = Await DbSchemaChecker.ApplyFixesAsync(AppSession.Repository, items)
            If outcome.Failed.Count > 0 Then
                banner.ShowMessage($"ปรับได้ {outcome.Applied} รายการ แต่ไม่สำเร็จ {outcome.Failed.Count} รายการ — " &
                                   outcome.Failed.First(), AlertLevel.Danger, IconKind.Warning)
            End If
        Catch ex As Exception
            ErrorDialog.ShowError(Me, "ปรับฐานข้อมูลไม่สำเร็จ", ex)
        Finally
            SetBusy(False, "")
        End Try
        RunCheckAsync()
    End Sub

    Private Sub btnRecheck_Click(sender As Object, e As EventArgs) Handles btnRecheck.Click
        RunCheckAsync()
    End Sub

    '──────────────── บันทึกสคริปต์ ────────────────

    Private Sub btnScript_Click(sender As Object, e As EventArgs) Handles btnScript.Click
        If _report Is Nothing Then Return
        Using dlg As New SaveFileDialog()
            dlg.Title = "บันทึกสคริปต์ปรับฐานข้อมูล"
            dlg.Filter = "ไฟล์ SQL (*.sql)|*.sql"
            dlg.FileName = $"ScphNotify_schema_{Date.Today:yyyyMMdd}.sql"
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                File.WriteAllText(dlg.FileName,
                                  DbSchemaChecker.BuildScript(_report, AppConfig.Current.Database.Database),
                                  New UTF8Encoding(True))
                banner.ShowMessage("บันทึกแล้ว → " & dlg.FileName, AlertLevel.Success, IconKind.Check)
            Catch ex As Exception
                ErrorDialog.ShowError(Me, "บันทึกไฟล์ไม่สำเร็จ", ex)
            End Try
        End Using
    End Sub

    Private Sub btnClose_Click(sender As Object, e As EventArgs) Handles btnClose.Click
        Close()
    End Sub

End Class
