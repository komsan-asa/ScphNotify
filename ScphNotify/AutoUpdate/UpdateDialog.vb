Imports System.Drawing
Imports System.Windows.Forms

' ═══════════════════════════════════════════════════════════════════════════════════════════════
'  กล่อง "มีรุ่นใหม่" แบบ WinForms ล้วน (AutoUpdate kit) — ต้นฉบับ D:\VB Code 2026\_shared\AutoUpdate\UpdateDialog.vb
'  สำหรับโปรแกรมที่ไม่มีชุดธีม/กล่องข้อความของตัวเอง · โปรแกรมที่มี (LabEncode ฯลฯ) ใช้ Dialogs ของตัวเองได้
'  คืนค่า: Yes = ติดตั้งและเปิดใหม่ · No = ไว้ทีหลัง · Ignore = ข้ามรุ่นนี้ (รุ่นบังคับไม่มีปุ่มไว้ทีหลัง/ข้าม)
'  ทุกเหตุการณ์จาก UpdateService มาจากเธรดเบื้องหลัง — แตะคอนโทรลผ่าน BeginInvoke เท่านั้น
' ═══════════════════════════════════════════════════════════════════════════════════════════════

Namespace AutoUpdate

    Public Class UpdateDialog
        Inherits Form

        Private ReadOnly _svc As AutoUpdate.UpdateService
        Private ReadOnly _status As Label
        Private ReadOnly _bar As ProgressBar
        Private ReadOnly _install As Button
        Private ReadOnly _later As Button
        Private ReadOnly _skip As Button

        Public Sub New(svc As AutoUpdate.UpdateService)
            _svc = svc
            Dim m = svc.Manifest
            Dim forced = svc.IsForced

            Text = "มีรุ่นใหม่ของ " & svc.Identity.ProductName
            FormBorderStyle = FormBorderStyle.FixedDialog
            MaximizeBox = False
            MinimizeBox = False
            ShowInTaskbar = False
            StartPosition = FormStartPosition.CenterParent
            ClientSize = New Size(520, 318)
            Font = New Font("Segoe UI", 10.0F)
            AutoScaleMode = AutoScaleMode.Dpi

            Dim head As New Label() With {
                .Text = If(forced, "ต้องติดตั้งรุ่น " & m.FullVersionText & " ก่อนใช้งานต่อ", "มีรุ่นใหม่ " & m.FullVersionText & " (ที่ใช้อยู่ " & AutoUpdate.UpdateVersions.FullText(svc.Identity.CurrentVersion) & ")"),
                .Font = New Font(Font.FontFamily, 12.0F, FontStyle.Bold), .AutoSize = False, .Location = New Point(16, 14), .Size = New Size(488, 28)
            }
            Controls.Add(head)

            Dim notes As New TextBox() With {
                .Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Vertical, .BorderStyle = BorderStyle.FixedSingle,
                .Text = If(m.Notes.Length > 0, m.Notes, "(ไม่มีรายละเอียดการเปลี่ยนแปลง)") & If(m.Build.Length > 0, Environment.NewLine & Environment.NewLine & "Build " & m.Build, ""),
                .Location = New Point(16, 48), .Size = New Size(488, 120), .BackColor = SystemColors.Window
            }
            Controls.Add(notes)

            _status = New Label() With {.AutoSize = False, .Location = New Point(16, 176), .Size = New Size(488, 22), .ForeColor = SystemColors.GrayText}
            Controls.Add(_status)
            _bar = New ProgressBar() With {.Location = New Point(16, 200), .Size = New Size(488, 14), .Minimum = 0, .Maximum = 1000}
            Controls.Add(_bar)

            Dim hint As New Label() With {
                .Text = "ติดตั้งแล้วโปรแกรมจะปิดและเปิดใหม่เอง (Windows จะขอสิทธิ์ผู้ดูแลระบบ 1 ครั้ง)",
                .AutoSize = False, .Location = New Point(16, 222), .Size = New Size(488, 42), .ForeColor = SystemColors.GrayText
            }
            Controls.Add(hint)

            _install = New Button() With {.Text = "ติดตั้งและเปิดใหม่", .Size = New Size(170, 34), .Location = New Point(16, 272), .DialogResult = DialogResult.Yes}
            _later = New Button() With {.Text = "ไว้ทีหลัง", .Size = New Size(110, 34), .Location = New Point(276, 272), .DialogResult = DialogResult.No}
            _skip = New Button() With {.Text = "ข้ามรุ่นนี้", .Size = New Size(110, 34), .Location = New Point(394, 272), .DialogResult = DialogResult.Ignore}
            Controls.AddRange(New Control() {_install, _later, _skip})
            AcceptButton = _install
            If forced Then
                _later.Visible = False
                _skip.Visible = False
                ControlBox = False
            Else
                CancelButton = _later
            End If

            AddHandler _svc.Changed, AddressOf ServiceChanged
            Refresh1()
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
            Dim m = _svc.Manifest
            Select Case _svc.Phase
                Case AutoUpdate.UpdatePhase.Downloading
                    Dim pct = If(m Is Nothing OrElse m.Size <= 0, 0, CInt(Math.Min(1000, _svc.DownloadedBytes * 1000 \ m.Size)))
                    _bar.Value = pct
                    _bar.Visible = True
                    _status.Text = "กำลังดาวน์โหลด … " & (pct \ 10) & "%  (" & (_svc.DownloadedBytes \ 1048576) & " / " & (m.Size \ 1048576) & " MB)"
                    _install.Enabled = False
                Case AutoUpdate.UpdatePhase.Ready
                    _bar.Value = 1000
                    _bar.Visible = False
                    _status.Text = "ดาวน์โหลดครบและตรวจ SHA-256 แล้ว — พร้อมติดตั้ง"
                    _install.Enabled = True
                Case AutoUpdate.UpdatePhase.Available
                    _bar.Visible = False
                    _status.Text = If(_svc.Problem.Length > 0, "ดาวน์โหลดไม่สำเร็จ: " & _svc.Problem, "ยังไม่ได้ดาวน์โหลด")
                    _install.Enabled = True
                    _install.Text = "ดาวน์โหลดและติดตั้ง"
                Case Else
                    _bar.Visible = False
                    _status.Text = _svc.StatusText()
                    _install.Enabled = False
            End Select
        End Sub

        Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
            RemoveHandler _svc.Changed, AddressOf ServiceChanged
            MyBase.OnFormClosed(e)
        End Sub

    End Class

End Namespace
