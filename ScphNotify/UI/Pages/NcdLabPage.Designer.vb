<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class NcdLabPage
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
        flpCards = New FlowLayoutPanel()
        emptyNcd = New EmptyState()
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
        btnReload.Text = "โหลดใหม่"
        '
        'lblSubtitle
        '
        lblSubtitle.AutoSize = True
        lblSubtitle.Font = New Font("Leelawadee UI", 9.5F)
        lblSubtitle.ForeColor = Color.FromArgb(CByte(71), CByte(85), CByte(105))
        lblSubtitle.Location = New Point(1, 33)
        lblSubtitle.Name = "lblSubtitle"
        lblSubtitle.Size = New Size(520, 17)
        lblSubtitle.TabIndex = 1
        lblSubtitle.Text = "NCD Labs · ค่าล่าสุดเทียบครั้งก่อน ย้อนหลัง 5 ปี · คลิกรายการเพื่อดูผลทั้งหมดในหน้าผล LAB"
        '
        'lblTitle
        '
        lblTitle.AutoSize = True
        lblTitle.Font = New Font("Leelawadee UI", 16.0F, FontStyle.Bold)
        lblTitle.ForeColor = Color.FromArgb(CByte(15), CByte(23), CByte(42))
        lblTitle.Location = New Point(-2, 0)
        lblTitle.Name = "lblTitle"
        lblTitle.Size = New Size(170, 30)
        lblTitle.TabIndex = 0
        lblTitle.Text = "LAB โรค NCD"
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
        'flpCards
        '
        flpCards.AutoScroll = True
        flpCards.Dock = DockStyle.Fill
        flpCards.Location = New Point(0, 122)
        flpCards.Name = "flpCards"
        flpCards.Size = New Size(900, 478)
        flpCards.TabIndex = 2
        '
        'emptyNcd
        '
        emptyNcd.BackColor = Color.FromArgb(CByte(244), CByte(246), CByte(250))
        emptyNcd.Dock = DockStyle.Fill
        emptyNcd.IconKind = IconKind.Flask
        emptyNcd.Location = New Point(0, 122)
        emptyNcd.Name = "emptyNcd"
        emptyNcd.Size = New Size(900, 478)
        emptyNcd.TabIndex = 3
        emptyNcd.Title = "กำลังโหลด..."
        emptyNcd.Visible = False
        '
        'NcdLabPage
        '
        AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        AutoScaleMode = AutoScaleMode.Dpi
        BackColor = Color.FromArgb(CByte(244), CByte(246), CByte(250))
        Controls.Add(flpCards)
        Controls.Add(emptyNcd)
        Controls.Add(pnlSummary)
        Controls.Add(pnlPageHeader)
        Font = New Font("Leelawadee UI", 10.0F)
        Name = "NcdLabPage"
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
    Friend WithEvents flpCards As FlowLayoutPanel
    Friend WithEvents emptyNcd As EmptyState
End Class
