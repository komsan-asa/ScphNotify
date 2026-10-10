<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class DbSchemaDialog
    Inherits System.Windows.Forms.Form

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

    Private components As System.ComponentModel.IContainer

    <System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        components = New System.ComponentModel.Container()
        pnlHeader = New Panel()
        lblSubtitle = New Label()
        lblTitle = New Label()
        pnlBody = New Panel()
        cardResult = New CardPanel()
        dgvResult = New DataGridView()
        banner = New InfoBanner()
        pnlFooter = New Panel()
        flpRight = New FlowLayoutPanel()
        btnClose = New ModernButton()
        btnFix = New ModernButton()
        flpLeft = New FlowLayoutPanel()
        btnRecheck = New ModernButton()
        btnScript = New ModernButton()
        tip = New ToolTip(components)
        pnlHeader.SuspendLayout()
        pnlBody.SuspendLayout()
        cardResult.SuspendLayout()
        pnlFooter.SuspendLayout()
        flpRight.SuspendLayout()
        flpLeft.SuspendLayout()
        CType(dgvResult, System.ComponentModel.ISupportInitialize).BeginInit()
        SuspendLayout()
        '
        'pnlHeader
        '
        pnlHeader.BackColor = Color.White
        pnlHeader.Controls.Add(lblSubtitle)
        pnlHeader.Controls.Add(lblTitle)
        pnlHeader.Dock = DockStyle.Top
        pnlHeader.Location = New Point(0, 0)
        pnlHeader.Name = "pnlHeader"
        pnlHeader.Padding = New Padding(22, 18, 22, 10)
        pnlHeader.Size = New Size(900, 74)
        pnlHeader.TabIndex = 0
        '
        'lblSubtitle
        '
        lblSubtitle.AutoSize = True
        lblSubtitle.Font = New Font("Leelawadee UI", 9.5F)
        lblSubtitle.ForeColor = Color.FromArgb(CByte(71), CByte(85), CByte(105))
        lblSubtitle.Location = New Point(22, 46)
        lblSubtitle.Name = "lblSubtitle"
        lblSubtitle.Size = New Size(600, 17)
        lblSubtitle.TabIndex = 1
        lblSubtitle.Text = "กำลังตรวจ..."
        '
        'lblTitle
        '
        lblTitle.AutoSize = True
        lblTitle.Font = New Font("Leelawadee UI", 14.0F, FontStyle.Bold)
        lblTitle.ForeColor = Color.FromArgb(CByte(15), CByte(23), CByte(42))
        lblTitle.Location = New Point(20, 16)
        lblTitle.Name = "lblTitle"
        lblTitle.Size = New Size(360, 26)
        lblTitle.TabIndex = 0
        lblTitle.Text = "ตรวจโครงสร้างฐานข้อมูล"
        '
        'pnlBody
        '
        pnlBody.BackColor = Color.FromArgb(CByte(244), CByte(246), CByte(250))
        pnlBody.Controls.Add(cardResult)
        pnlBody.Controls.Add(banner)
        pnlBody.Dock = DockStyle.Fill
        pnlBody.Location = New Point(0, 74)
        pnlBody.Name = "pnlBody"
        pnlBody.Padding = New Padding(22, 14, 22, 8)
        pnlBody.Size = New Size(900, 462)
        pnlBody.TabIndex = 1
        '
        'cardResult
        '
        cardResult.Controls.Add(dgvResult)
        cardResult.Dock = DockStyle.Fill
        cardResult.Location = New Point(22, 76)
        cardResult.Name = "cardResult"
        cardResult.Padding = New Padding(10)
        cardResult.Size = New Size(856, 378)
        cardResult.TabIndex = 1
        '
        'dgvResult
        '
        dgvResult.Dock = DockStyle.Fill
        dgvResult.Location = New Point(10, 10)
        dgvResult.Name = "dgvResult"
        dgvResult.Size = New Size(836, 358)
        dgvResult.TabIndex = 0
        '
        'banner
        '
        banner.Dock = DockStyle.Top
        banner.IconKind = IconKind.Info
        banner.Level = AlertLevel.Info
        banner.Location = New Point(22, 14)
        banner.Margin = New Padding(0, 0, 0, 12)
        banner.Name = "banner"
        banner.Size = New Size(856, 62)
        banner.TabIndex = 0
        '
        'pnlFooter
        '
        pnlFooter.BackColor = Color.White
        pnlFooter.Controls.Add(flpRight)
        pnlFooter.Controls.Add(flpLeft)
        pnlFooter.Dock = DockStyle.Bottom
        pnlFooter.Location = New Point(0, 536)
        pnlFooter.Name = "pnlFooter"
        pnlFooter.Size = New Size(900, 72)
        pnlFooter.TabIndex = 2
        '
        'flpRight
        '
        flpRight.AutoSize = True
        flpRight.AutoSizeMode = AutoSizeMode.GrowAndShrink
        flpRight.Controls.Add(btnClose)
        flpRight.Controls.Add(btnFix)
        flpRight.Dock = DockStyle.Right
        flpRight.FlowDirection = FlowDirection.RightToLeft
        flpRight.Location = New Point(560, 0)
        flpRight.Name = "flpRight"
        flpRight.Padding = New Padding(0, 16, 22, 16)
        flpRight.Size = New Size(340, 72)
        flpRight.TabIndex = 1
        flpRight.WrapContents = False
        '
        'btnClose
        '
        btnClose.AutoSize = True
        btnClose.AutoSizeMode = AutoSizeMode.GrowAndShrink
        btnClose.Kind = ButtonVariant.Ghost
        btnClose.Location = New Point(238, 19)
        btnClose.Name = "btnClose"
        btnClose.Size = New Size(80, 40)
        btnClose.TabIndex = 1
        btnClose.Text = "ปิด"
        '
        'btnFix
        '
        btnFix.AutoSize = True
        btnFix.AutoSizeMode = AutoSizeMode.GrowAndShrink
        btnFix.Enabled = False
        btnFix.IconKind = IconKind.Database
        btnFix.Location = New Point(24, 19)
        btnFix.Name = "btnFix"
        btnFix.Size = New Size(208, 40)
        btnFix.TabIndex = 0
        btnFix.Text = "สร้าง / ปรับตารางที่ขาด"
        '
        'flpLeft
        '
        flpLeft.AutoSize = True
        flpLeft.AutoSizeMode = AutoSizeMode.GrowAndShrink
        flpLeft.Controls.Add(btnRecheck)
        flpLeft.Controls.Add(btnScript)
        flpLeft.Dock = DockStyle.Left
        flpLeft.Location = New Point(0, 0)
        flpLeft.Name = "flpLeft"
        flpLeft.Padding = New Padding(22, 16, 0, 16)
        flpLeft.Size = New Size(260, 72)
        flpLeft.TabIndex = 0
        flpLeft.WrapContents = False
        '
        'btnRecheck
        '
        btnRecheck.AutoSize = True
        btnRecheck.AutoSizeMode = AutoSizeMode.GrowAndShrink
        btnRecheck.IconKind = IconKind.Refresh
        btnRecheck.Kind = ButtonVariant.Secondary
        btnRecheck.Location = New Point(25, 19)
        btnRecheck.Name = "btnRecheck"
        btnRecheck.Size = New Size(102, 40)
        btnRecheck.TabIndex = 0
        btnRecheck.Text = "ตรวจใหม่"
        '
        'btnScript
        '
        btnScript.AutoSize = True
        btnScript.AutoSizeMode = AutoSizeMode.GrowAndShrink
        btnScript.IconKind = IconKind.Download
        btnScript.Kind = ButtonVariant.Secondary
        btnScript.Location = New Point(133, 19)
        btnScript.Name = "btnScript"
        btnScript.Size = New Size(124, 40)
        btnScript.TabIndex = 1
        btnScript.Text = "บันทึกสคริปต์ SQL"
        '
        'DbSchemaDialog
        '
        AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        AutoScaleMode = AutoScaleMode.Dpi
        BackColor = Color.White
        CancelButton = btnClose
        ClientSize = New Size(900, 608)
        Controls.Add(pnlBody)
        Controls.Add(pnlFooter)
        Controls.Add(pnlHeader)
        Font = New Font("Leelawadee UI", 10.0F)
        FormBorderStyle = FormBorderStyle.Sizable
        MinimizeBox = False
        MaximizeBox = False
        MinimumSize = New Size(760, 520)
        Name = "DbSchemaDialog"
        StartPosition = FormStartPosition.CenterParent
        Text = "ตรวจโครงสร้างฐานข้อมูล"
        pnlHeader.ResumeLayout(False)
        pnlHeader.PerformLayout()
        pnlBody.ResumeLayout(False)
        cardResult.ResumeLayout(False)
        pnlFooter.ResumeLayout(False)
        pnlFooter.PerformLayout()
        flpRight.ResumeLayout(False)
        flpRight.PerformLayout()
        flpLeft.ResumeLayout(False)
        flpLeft.PerformLayout()
        CType(dgvResult, System.ComponentModel.ISupportInitialize).EndInit()
        ResumeLayout(False)
    End Sub

    Friend WithEvents pnlHeader As Panel
    Friend WithEvents lblSubtitle As Label
    Friend WithEvents lblTitle As Label
    Friend WithEvents pnlBody As Panel
    Friend WithEvents cardResult As CardPanel
    Friend WithEvents dgvResult As DataGridView
    Friend WithEvents banner As InfoBanner
    Friend WithEvents pnlFooter As Panel
    Friend WithEvents flpRight As FlowLayoutPanel
    Friend WithEvents btnClose As ModernButton
    Friend WithEvents btnFix As ModernButton
    Friend WithEvents flpLeft As FlowLayoutPanel
    Friend WithEvents btnRecheck As ModernButton
    Friend WithEvents btnScript As ModernButton
    Friend WithEvents tip As ToolTip
End Class
