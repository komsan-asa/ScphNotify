<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class NotifierWidget
    Inherits System.Windows.Forms.Form

    'Form overrides dispose to clean up the component list.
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
    '
    'ขนาด/ตำแหน่งในนี้เป็นค่าที่ 96 DPI — ตอนรัน LayoutBar() ตั้งขนาดจริงใหม่ทั้งหมดด้วย Theme.ScaleDpi
    'เมนูคลิกขวา/⋮/ถาดระบบไม่ได้สร้างที่นี่แล้ว — สร้างในโค้ดที่ NotifierWidget.Tray.vb (เมนูเดียวใช้ทั้งสามที่)
    <System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        components = New System.ComponentModel.Container()
        dotStatus = New StatusDot()
        avatar = New AvatarCircle()
        lblName = New MarqueeText()
        lblMeta = New MarqueeText()
        flpChips = New FlowLayoutPanel()
        ring = New CountdownRing()
        btnOpen = New ModernButton()
        btnMenu = New ModernButton()
        btnClose = New ModernButton()
        trayIcon = New NotifyIcon(components)
        tip = New ToolTip(components)
        flashTimer = New Timer(components)
        SuspendLayout()
        '
        'dotStatus
        '
        dotStatus.Location = New Point(10, 21)
        dotStatus.Name = "dotStatus"
        dotStatus.Size = New Size(10, 10)
        dotStatus.TabIndex = 0
        '
        'avatar
        '
        avatar.Active = False
        avatar.Location = New Point(27, 10)
        avatar.Name = "avatar"
        avatar.Size = New Size(32, 32)
        avatar.TabIndex = 1
        '
        'lblName
        '
        lblName.BackColor = Color.White
        lblName.Font = New Font("Leelawadee UI", 10.5F, FontStyle.Bold)
        lblName.ForeColor = Color.FromArgb(CByte(15), CByte(23), CByte(42))
        lblName.Location = New Point(67, 7)
        lblName.Name = "lblName"
        lblName.Size = New Size(142, 20)
        lblName.TabIndex = 2
        lblName.Text = "ระบบรอเรียกผู้ป่วย"
        '
        'lblMeta
        '
        lblMeta.BackColor = Color.White
        lblMeta.Font = New Font("Leelawadee UI", 8.5F)
        lblMeta.ForeColor = Color.FromArgb(CByte(71), CByte(85), CByte(105))
        lblMeta.Location = New Point(68, 27)
        lblMeta.Name = "lblMeta"
        lblMeta.Size = New Size(120, 16)
        lblMeta.TabIndex = 3
        lblMeta.Text = "กำลังเชื่อมต่อฐานข้อมูล..."
        '
        'flpChips
        '
        flpChips.BackColor = Color.White
        flpChips.Location = New Point(220, 16)
        flpChips.Name = "flpChips"
        flpChips.Size = New Size(0, 0)
        flpChips.TabIndex = 4
        flpChips.WrapContents = False
        '
        'ring
        '
        ring.Location = New Point(232, 12)
        ring.Name = "ring"
        ring.Size = New Size(28, 28)
        ring.TabIndex = 5
        '
        'btnOpen
        '
        btnOpen.Circular = True
        btnOpen.IconKind = IconKind.External
        btnOpen.Kind = ButtonVariant.Ghost
        btnOpen.Location = New Point(264, 12)
        btnOpen.Name = "btnOpen"
        btnOpen.Size = New Size(28, 28)
        btnOpen.TabIndex = 6
        btnOpen.TabStop = False
        '
        'btnMenu
        '
        btnMenu.Circular = True
        btnMenu.IconKind = IconKind.MoreVertical
        btnMenu.Kind = ButtonVariant.Ghost
        btnMenu.Location = New Point(293, 12)
        btnMenu.Name = "btnMenu"
        btnMenu.Size = New Size(28, 28)
        btnMenu.TabIndex = 7
        btnMenu.TabStop = False
        '
        'btnClose
        '
        btnClose.Circular = True
        btnClose.IconKind = IconKind.Close
        btnClose.Kind = ButtonVariant.Ghost
        btnClose.Location = New Point(322, 12)
        btnClose.Name = "btnClose"
        btnClose.Size = New Size(28, 28)
        btnClose.TabIndex = 8
        btnClose.TabStop = False
        '
        'trayIcon
        '
        trayIcon.Text = "SCPH Notify"
        trayIcon.Visible = True
        '
        'flashTimer
        '
        flashTimer.Interval = 60
        '
        'NotifierWidget
        '
        AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        AutoScaleMode = AutoScaleMode.Dpi
        BackColor = Color.White
        ClientSize = New Size(518, 52)
        Controls.Add(btnClose)
        Controls.Add(btnMenu)
        Controls.Add(btnOpen)
        Controls.Add(ring)
        Controls.Add(flpChips)
        Controls.Add(lblMeta)
        Controls.Add(lblName)
        Controls.Add(avatar)
        Controls.Add(dotStatus)
        Font = New Font("Leelawadee UI", 10.0F)
        FormBorderStyle = FormBorderStyle.None
        KeyPreview = True
        MaximizeBox = False
        MinimizeBox = False
        Name = "NotifierWidget"
        ShowInTaskbar = False
        StartPosition = FormStartPosition.Manual
        Text = "SCPH Notify"
        ResumeLayout(False)
        PerformLayout()
    End Sub

    Friend WithEvents dotStatus As StatusDot
    Friend WithEvents avatar As AvatarCircle
    Friend WithEvents lblName As MarqueeText
    Friend WithEvents lblMeta As MarqueeText
    Friend WithEvents flpChips As FlowLayoutPanel
    Friend WithEvents ring As CountdownRing
    Friend WithEvents btnOpen As ModernButton
    Friend WithEvents btnMenu As ModernButton
    Friend WithEvents btnClose As ModernButton
    Friend WithEvents trayIcon As NotifyIcon
    Friend WithEvents tip As ToolTip
    Friend WithEvents flashTimer As Timer
End Class
