<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class ScreeningPage
    Inherits System.Windows.Forms.UserControl

    'UserControl overrides dispose to clean up the component list.
    <System.Diagnostics.DebuggerNonUserCode()>
    Protected Overrides Sub Dispose(disposing As Boolean)
        Try
            If disposing AndAlso components IsNot Nothing Then
                components.Dispose()
            End If
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    'Required by the Windows Form Designer
    Private components As System.ComponentModel.IContainer

    'NOTE: The following procedure is required by the Windows Form Designer
    'It can be modified using the Windows Form Designer.
    'Do not modify it using the code editor.
    <System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        pnlPageHeader = New Panel()
        btnReload = New ModernButton()
        lblSubtitle = New Label()
        lblTitle = New Label()
        pnlSummary = New Panel()
        bnSummary = New InfoBanner()
        flpChecks = New FlowLayoutPanel()
        emptyChecks = New EmptyState()
        pnlPageHeader.SuspendLayout()
        pnlSummary.SuspendLayout()
        SuspendLayout()
        '
        'pnlPageHeader
        '
        pnlPageHeader.Controls.Add(btnReload)
        pnlPageHeader.Controls.Add(lblSubtitle)
        pnlPageHeader.Controls.Add(lblTitle)
        pnlPageHeader.Dock = DockStyle.Top
        pnlPageHeader.Location = New Point(0, 0)
        pnlPageHeader.Name = "pnlPageHeader"
        pnlPageHeader.Size = New Size(900, 66)
        pnlPageHeader.TabIndex = 0
        '
        'btnReload
        '
        btnReload.Anchor = AnchorStyles.Top Or AnchorStyles.Right
        btnReload.IconKind = IconKind.Refresh
        btnReload.Kind = ButtonVariant.Secondary
        btnReload.Location = New Point(780, 6)
        btnReload.Name = "btnReload"
        btnReload.Size = New Size(118, 38)
        btnReload.TabIndex = 2
        btnReload.Text = "ตรวจใหม่"
        '
        'lblSubtitle
        '
        lblSubtitle.AutoSize = True
        lblSubtitle.Font = New Font("Leelawadee UI", 9.5F)
        lblSubtitle.ForeColor = Color.FromArgb(CByte(71), CByte(85), CByte(105))
        lblSubtitle.Location = New Point(1, 33)
        lblSubtitle.Name = "lblSubtitle"
        lblSubtitle.Size = New Size(400, 17)
        lblSubtitle.TabIndex = 1
        lblSubtitle.Text = "Alerts · สิ่งที่ต้องตรวจ คัดกรอง หรือส่งต่อ ในปีงบประมาณนี้ · เปิด/ปิดแต่ละเรื่องได้ที่หน้าตั้งค่า"
        '
        'lblTitle
        '
        lblTitle.AutoSize = True
        lblTitle.Font = New Font("Leelawadee UI", 16.0F, FontStyle.Bold)
        lblTitle.ForeColor = Color.FromArgb(CByte(15), CByte(23), CByte(42))
        lblTitle.Location = New Point(-2, 0)
        lblTitle.Name = "lblTitle"
        lblTitle.Size = New Size(220, 30)
        lblTitle.TabIndex = 0
        lblTitle.Text = "การแจ้งเตือน"
        '
        'pnlSummary
        '
        pnlSummary.Controls.Add(bnSummary)
        pnlSummary.Dock = DockStyle.Top
        pnlSummary.Location = New Point(0, 66)
        pnlSummary.Name = "pnlSummary"
        pnlSummary.Padding = New Padding(0, 0, 0, 12)
        pnlSummary.Size = New Size(900, 56)
        pnlSummary.TabIndex = 1
        '
        'bnSummary
        '
        bnSummary.Dock = DockStyle.Fill
        bnSummary.Location = New Point(0, 0)
        bnSummary.Name = "bnSummary"
        bnSummary.Size = New Size(900, 44)
        bnSummary.TabIndex = 0
        '
        'flpChecks
        '
        flpChecks.AutoScroll = True
        flpChecks.Dock = DockStyle.Fill
        flpChecks.FlowDirection = FlowDirection.TopDown
        flpChecks.Location = New Point(0, 122)
        flpChecks.Name = "flpChecks"
        flpChecks.Size = New Size(900, 478)
        flpChecks.TabIndex = 2
        flpChecks.WrapContents = False
        '
        'emptyChecks
        '
        emptyChecks.BackColor = Color.FromArgb(CByte(244), CByte(246), CByte(250))
        emptyChecks.Dock = DockStyle.Fill
        emptyChecks.IconKind = IconKind.ClipboardCheck
        emptyChecks.Location = New Point(0, 122)
        emptyChecks.Name = "emptyChecks"
        emptyChecks.Size = New Size(900, 478)
        emptyChecks.TabIndex = 3
        emptyChecks.Title = "กำลังตรวจ..."
        emptyChecks.Visible = False
        '
        'ScreeningPage
        '
        AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        AutoScaleMode = AutoScaleMode.Dpi
        BackColor = Color.FromArgb(CByte(244), CByte(246), CByte(250))
        Controls.Add(flpChecks)
        Controls.Add(emptyChecks)
        Controls.Add(pnlSummary)
        Controls.Add(pnlPageHeader)
        Font = New Font("Leelawadee UI", 10.0F)
        Name = "ScreeningPage"
        Size = New Size(900, 600)
        pnlPageHeader.ResumeLayout(False)
        pnlPageHeader.PerformLayout()
        pnlSummary.ResumeLayout(False)
        ResumeLayout(False)
    End Sub

    Friend WithEvents pnlPageHeader As Panel
    Friend WithEvents btnReload As ModernButton
    Friend WithEvents lblSubtitle As Label
    Friend WithEvents lblTitle As Label
    Friend WithEvents pnlSummary As Panel
    Friend WithEvents bnSummary As InfoBanner
    Friend WithEvents flpChecks As FlowLayoutPanel
    Friend WithEvents emptyChecks As EmptyState
End Class
