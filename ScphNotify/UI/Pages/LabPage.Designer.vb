<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class LabPage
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
        components = New System.ComponentModel.Container()
        pnlPageHeader = New Panel()
        lblSubtitle = New Label()
        lblTitle = New Label()
        tlpMain = New TableLayoutPanel()
        tlpLeft = New TableLayoutPanel()
        cardList = New CardPanel()
        lstLab = New ModernListBox()
        lblListEmpty = New Label()
        pnlSearch = New Panel()
        txtSearch = New ModernTextBox()
        cardFerritin = New CardPanel()
        lstFerritin = New ModernListBox()
        lblNoFerritin = New Label()
        tlpRight = New TableLayoutPanel()
        pnlBar = New Panel()
        lblLabName = New Label()
        lblResultInfo = New Label()
        segPeriod = New SegmentedControl()
        segView = New SegmentedControl()
        btnPrint = New ModernButton()
        cardResult = New CardPanel()
        dgvLab = New DataGridView()
        chartLab = New LineChart()
        emptyLab = New EmptyState()
        tmrSelect = New Timer(components)
        pnlPageHeader.SuspendLayout()
        tlpMain.SuspendLayout()
        tlpLeft.SuspendLayout()
        cardList.SuspendLayout()
        pnlSearch.SuspendLayout()
        cardFerritin.SuspendLayout()
        tlpRight.SuspendLayout()
        pnlBar.SuspendLayout()
        cardResult.SuspendLayout()
        CType(dgvLab, System.ComponentModel.ISupportInitialize).BeginInit()
        SuspendLayout()
        '
        'pnlPageHeader
        '
        pnlPageHeader.Controls.Add(lblSubtitle)
        pnlPageHeader.Controls.Add(lblTitle)
        pnlPageHeader.Dock = DockStyle.Top
        pnlPageHeader.Location = New Point(0, 0)
        pnlPageHeader.Name = "pnlPageHeader"
        pnlPageHeader.Size = New Size(900, 66)
        pnlPageHeader.TabIndex = 0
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
        lblSubtitle.Text = "LAB Result · พิมพ์ค้นหาหรือคลิกรายการ LAB ทางซ้าย ผลแสดงทันที ดูเป็นตารางหรือกราฟ และพิมพ์รายงาน"
        '
        'lblTitle
        '
        lblTitle.AutoSize = True
        lblTitle.Font = New Font("Leelawadee UI", 16.0F, FontStyle.Bold)
        lblTitle.ForeColor = Color.FromArgb(CByte(15), CByte(23), CByte(42))
        lblTitle.Location = New Point(-2, 0)
        lblTitle.Name = "lblTitle"
        lblTitle.Size = New Size(290, 30)
        lblTitle.TabIndex = 0
        lblTitle.Text = "ผลตรวจทางห้องปฏิบัติการ"
        '
        'tlpMain
        '
        tlpMain.ColumnCount = 2
        tlpMain.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 314.0F))
        tlpMain.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        tlpMain.Controls.Add(tlpLeft, 0, 0)
        tlpMain.Controls.Add(tlpRight, 1, 0)
        tlpMain.Dock = DockStyle.Fill
        tlpMain.Location = New Point(0, 66)
        tlpMain.Name = "tlpMain"
        tlpMain.RowCount = 1
        tlpMain.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        tlpMain.Size = New Size(900, 534)
        tlpMain.TabIndex = 1
        '
        'tlpLeft
        '
        tlpLeft.ColumnCount = 1
        tlpLeft.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        tlpLeft.Controls.Add(cardList, 0, 0)
        tlpLeft.Controls.Add(cardFerritin, 0, 1)
        tlpLeft.Dock = DockStyle.Fill
        tlpLeft.Location = New Point(0, 0)
        tlpLeft.Margin = New Padding(0, 0, 14, 0)
        tlpLeft.Name = "tlpLeft"
        tlpLeft.RowCount = 2
        tlpLeft.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        tlpLeft.RowStyles.Add(New RowStyle(SizeType.Absolute, 150.0F))
        tlpLeft.Size = New Size(300, 534)
        tlpLeft.TabIndex = 0
        '
        'cardList
        '
        cardList.Controls.Add(lstLab)
        cardList.Controls.Add(lblListEmpty)
        cardList.Controls.Add(pnlSearch)
        cardList.Dock = DockStyle.Fill
        cardList.IconKind = IconKind.Flask
        cardList.Location = New Point(0, 0)
        cardList.Margin = New Padding(0)
        cardList.Name = "cardList"
        cardList.Padding = New Padding(14, 16, 14, 10)
        cardList.Size = New Size(300, 384)
        cardList.TabIndex = 0
        cardList.Title = "LAB ของผู้ป่วย"
        '
        'lstLab
        '
        lstLab.Dock = DockStyle.Fill
        lstLab.Location = New Point(14, 106)
        lstLab.Name = "lstLab"
        lstLab.RowHeight = 52
        lstLab.Size = New Size(272, 268)
        lstLab.TabIndex = 1
        '
        'lblListEmpty
        '
        lblListEmpty.Dock = DockStyle.Fill
        lblListEmpty.ForeColor = Color.FromArgb(CByte(148), CByte(163), CByte(184))
        lblListEmpty.Location = New Point(14, 106)
        lblListEmpty.Name = "lblListEmpty"
        lblListEmpty.Padding = New Padding(8)
        lblListEmpty.Size = New Size(272, 268)
        lblListEmpty.TabIndex = 2
        lblListEmpty.TextAlign = ContentAlignment.MiddleCenter
        lblListEmpty.Visible = False
        '
        'pnlSearch
        '
        pnlSearch.Controls.Add(txtSearch)
        pnlSearch.Dock = DockStyle.Top
        pnlSearch.Location = New Point(14, 56)
        pnlSearch.Name = "pnlSearch"
        pnlSearch.Padding = New Padding(0, 0, 0, 10)
        pnlSearch.Size = New Size(272, 50)
        pnlSearch.TabIndex = 0
        '
        'txtSearch
        '
        txtSearch.Dock = DockStyle.Top
        txtSearch.IconKind = IconKind.Search
        txtSearch.Location = New Point(0, 0)
        txtSearch.Name = "txtSearch"
        txtSearch.PlaceholderText = "ค้นหา LAB เช่น egfr, hba1c (Ctrl+F)"
        txtSearch.Size = New Size(272, 38)
        txtSearch.TabIndex = 0
        '
        'cardFerritin
        '
        cardFerritin.Controls.Add(lstFerritin)
        cardFerritin.Controls.Add(lblNoFerritin)
        cardFerritin.Dock = DockStyle.Fill
        cardFerritin.IconKind = IconKind.Droplet
        cardFerritin.IconLevel = AlertLevel.Danger
        cardFerritin.Location = New Point(0, 396)
        cardFerritin.Margin = New Padding(0, 12, 0, 0)
        cardFerritin.Name = "cardFerritin"
        cardFerritin.Padding = New Padding(16, 16, 16, 8)
        cardFerritin.Size = New Size(300, 138)
        cardFerritin.TabIndex = 1
        cardFerritin.Title = "Ferritin ล่าสุด"
        '
        'lstFerritin
        '
        lstFerritin.Dock = DockStyle.Fill
        lstFerritin.Location = New Point(16, 56)
        lstFerritin.Name = "lstFerritin"
        lstFerritin.RowHeight = 30
        lstFerritin.Size = New Size(268, 74)
        lstFerritin.TabIndex = 0
        '
        'lblNoFerritin
        '
        lblNoFerritin.Dock = DockStyle.Fill
        lblNoFerritin.ForeColor = Color.FromArgb(CByte(148), CByte(163), CByte(184))
        lblNoFerritin.Location = New Point(16, 56)
        lblNoFerritin.Name = "lblNoFerritin"
        lblNoFerritin.Size = New Size(268, 74)
        lblNoFerritin.TabIndex = 1
        lblNoFerritin.Text = "ไม่มีผล Ferritin"
        lblNoFerritin.TextAlign = ContentAlignment.MiddleCenter
        lblNoFerritin.Visible = False
        '
        'tlpRight
        '
        tlpRight.ColumnCount = 1
        tlpRight.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        tlpRight.Controls.Add(pnlBar, 0, 0)
        tlpRight.Controls.Add(cardResult, 0, 1)
        tlpRight.Dock = DockStyle.Fill
        tlpRight.Location = New Point(314, 0)
        tlpRight.Margin = New Padding(0)
        tlpRight.Name = "tlpRight"
        tlpRight.RowCount = 2
        tlpRight.RowStyles.Add(New RowStyle(SizeType.Absolute, 112.0F))
        tlpRight.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        tlpRight.Size = New Size(586, 534)
        tlpRight.TabIndex = 1
        '
        'pnlBar
        '
        pnlBar.Controls.Add(btnPrint)
        pnlBar.Controls.Add(segView)
        pnlBar.Controls.Add(segPeriod)
        pnlBar.Controls.Add(lblResultInfo)
        pnlBar.Controls.Add(lblLabName)
        pnlBar.Dock = DockStyle.Fill
        pnlBar.Location = New Point(0, 0)
        pnlBar.Margin = New Padding(0)
        pnlBar.Name = "pnlBar"
        pnlBar.Size = New Size(586, 112)
        pnlBar.TabIndex = 0
        '
        'lblLabName
        '
        lblLabName.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        lblLabName.AutoEllipsis = True
        lblLabName.Font = New Font("Leelawadee UI", 15.0F, FontStyle.Bold)
        lblLabName.ForeColor = Color.FromArgb(CByte(15), CByte(23), CByte(42))
        lblLabName.Location = New Point(0, 0)
        lblLabName.Name = "lblLabName"
        lblLabName.Size = New Size(584, 30)
        lblLabName.TabIndex = 0
        lblLabName.Text = "เลือก LAB จากรายการทางซ้าย"
        '
        'lblResultInfo
        '
        lblResultInfo.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        lblResultInfo.AutoEllipsis = True
        lblResultInfo.Font = New Font("Leelawadee UI", 9.5F)
        lblResultInfo.ForeColor = Color.FromArgb(CByte(71), CByte(85), CByte(105))
        lblResultInfo.Location = New Point(1, 32)
        lblResultInfo.Name = "lblResultInfo"
        lblResultInfo.Size = New Size(583, 20)
        lblResultInfo.TabIndex = 1
        '
        'segPeriod
        '
        segPeriod.Items = New String() {"1 ปี", "3 ปี", "5 ปี", "ทั้งหมด"}
        segPeriod.Location = New Point(0, 62)
        segPeriod.Name = "segPeriod"
        segPeriod.Size = New Size(280, 38)
        segPeriod.TabIndex = 2
        '
        'segView
        '
        segView.Items = New String() {"ตาราง", "กราฟ"}
        segView.Location = New Point(294, 62)
        segView.Name = "segView"
        segView.Size = New Size(170, 38)
        segView.TabIndex = 3
        '
        'btnPrint
        '
        btnPrint.Anchor = AnchorStyles.Top Or AnchorStyles.Right
        btnPrint.IconKind = IconKind.Printer
        btnPrint.Kind = ButtonVariant.Secondary
        btnPrint.Location = New Point(486, 62)
        btnPrint.Name = "btnPrint"
        btnPrint.Size = New Size(98, 38)
        btnPrint.TabIndex = 4
        btnPrint.Text = "พิมพ์"
        '
        'cardResult
        '
        cardResult.Controls.Add(dgvLab)
        cardResult.Controls.Add(chartLab)
        cardResult.Controls.Add(emptyLab)
        cardResult.Dock = DockStyle.Fill
        cardResult.Location = New Point(0, 112)
        cardResult.Margin = New Padding(0)
        cardResult.Name = "cardResult"
        cardResult.Padding = New Padding(10)
        cardResult.Size = New Size(586, 422)
        cardResult.TabIndex = 1
        '
        'dgvLab
        '
        dgvLab.Dock = DockStyle.Fill
        dgvLab.Location = New Point(10, 10)
        dgvLab.Name = "dgvLab"
        dgvLab.Size = New Size(566, 402)
        dgvLab.TabIndex = 0
        dgvLab.Visible = False
        '
        'chartLab
        '
        chartLab.Dock = DockStyle.Fill
        chartLab.Location = New Point(10, 10)
        chartLab.Name = "chartLab"
        chartLab.Size = New Size(566, 402)
        chartLab.TabIndex = 1
        chartLab.Visible = False
        '
        'emptyLab
        '
        emptyLab.BackColor = Color.White
        emptyLab.Description = "พิมพ์ชื่อ LAB ในช่องค้นหาแล้วกด Enter หรือคลิกที่รายการ ผลจะแสดงทันที"
        emptyLab.Dock = DockStyle.Fill
        emptyLab.IconKind = IconKind.Flask
        emptyLab.Location = New Point(10, 10)
        emptyLab.Name = "emptyLab"
        emptyLab.Size = New Size(566, 402)
        emptyLab.TabIndex = 2
        emptyLab.Title = "เลือกรายการ LAB ทางซ้าย"
        '
        'tmrSelect
        '
        tmrSelect.Interval = 250
        '
        'LabPage
        '
        AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        AutoScaleMode = AutoScaleMode.Dpi
        AutoScroll = True
        AutoScrollMinSize = New Size(860, 500)
        BackColor = Color.FromArgb(CByte(244), CByte(246), CByte(250))
        Controls.Add(tlpMain)
        Controls.Add(pnlPageHeader)
        Font = New Font("Leelawadee UI", 10.0F)
        Name = "LabPage"
        Size = New Size(900, 600)
        pnlPageHeader.ResumeLayout(False)
        pnlPageHeader.PerformLayout()
        tlpMain.ResumeLayout(False)
        tlpLeft.ResumeLayout(False)
        cardList.ResumeLayout(False)
        pnlSearch.ResumeLayout(False)
        cardFerritin.ResumeLayout(False)
        tlpRight.ResumeLayout(False)
        pnlBar.ResumeLayout(False)
        cardResult.ResumeLayout(False)
        CType(dgvLab, System.ComponentModel.ISupportInitialize).EndInit()
        ResumeLayout(False)
    End Sub

    Friend WithEvents pnlPageHeader As Panel
    Friend WithEvents lblSubtitle As Label
    Friend WithEvents lblTitle As Label
    Friend WithEvents tlpMain As TableLayoutPanel
    Friend WithEvents tlpLeft As TableLayoutPanel
    Friend WithEvents cardList As CardPanel
    Friend WithEvents lstLab As ModernListBox
    Friend WithEvents lblListEmpty As Label
    Friend WithEvents pnlSearch As Panel
    Friend WithEvents txtSearch As ModernTextBox
    Friend WithEvents cardFerritin As CardPanel
    Friend WithEvents lstFerritin As ModernListBox
    Friend WithEvents lblNoFerritin As Label
    Friend WithEvents tlpRight As TableLayoutPanel
    Friend WithEvents pnlBar As Panel
    Friend WithEvents lblLabName As Label
    Friend WithEvents lblResultInfo As Label
    Friend WithEvents segPeriod As SegmentedControl
    Friend WithEvents segView As SegmentedControl
    Friend WithEvents btnPrint As ModernButton
    Friend WithEvents cardResult As CardPanel
    Friend WithEvents dgvLab As DataGridView
    Friend WithEvents chartLab As LineChart
    Friend WithEvents emptyLab As EmptyState
    Friend WithEvents tmrSelect As Timer
End Class
