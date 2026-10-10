''' <summary>
''' หน้าตาเมนูคลิกขวา / เมนู ⋮ ของแถบสถานะ และเมนูไอคอนที่ถาดระบบ — โทนเดียวกับการ์ด พื้นขาว แถบเลือกมุมโค้ง
''' (คัดจาก LabEncode Controls\AppMenu.vb ปรับให้ใช้ Theme ของโปรแกรมนี้ — ทุกโปรแกรมในชุดจะได้เมนูหน้าตาเดียวกัน)
''' รายการที่ Tag = DangerTag (ปิดโปรแกรม) เป็นตัวอักษรสีแดง
''' </summary>
Public Class AppMenuRenderer
    Inherits ToolStripProfessionalRenderer

    ''' <summary>ใส่ใน Tag ของรายการเมนูที่เป็นคำสั่งอันตราย (ปิดโปรแกรม) — ตัวอักษรสีแดง</summary>
    Public Const DangerTag As String = "danger"

    Public Sub New()
        MyBase.New(New AppMenuColors())
        RoundedEdges = False
    End Sub

    Protected Overrides Sub OnRenderToolStripBackground(e As ToolStripRenderEventArgs)
        Using b As New SolidBrush(Theme.Surface)
            e.Graphics.FillRectangle(b, e.AffectedBounds)
        End Using
    End Sub

    Protected Overrides Sub OnRenderToolStripBorder(e As ToolStripRenderEventArgs)
        Using p As New Pen(Theme.BorderStrong)
            e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1)
        End Using
    End Sub

    Protected Overrides Sub OnRenderImageMargin(e As ToolStripRenderEventArgs)
        ' ไม่มีแถบเทาข้างไอคอน — พื้นเดียวกับเมนู
    End Sub

    Protected Overrides Sub OnRenderMenuItemBackground(e As ToolStripItemRenderEventArgs)
        If Not e.Item.Selected OrElse Not e.Item.Enabled Then Return
        Dim g = e.Graphics
        Gfx.HighQuality(g)
        Dim r As New RectangleF(3, 1, e.Item.Width - 6, e.Item.Height - 2)
        Gfx.FillRounded(g, r, 5, If(IsDanger(e.Item), Theme.DangerSoft, Theme.PrimarySoft))
    End Sub

    Protected Overrides Sub OnRenderItemText(e As ToolStripItemTextRenderEventArgs)
        e.TextColor = If(Not e.Item.Enabled, Theme.TextMuted,
                         If(IsDanger(e.Item), Theme.DangerText, Theme.TextPrimary))
        MyBase.OnRenderItemText(e)
    End Sub

    Protected Overrides Sub OnRenderSeparator(e As ToolStripSeparatorRenderEventArgs)
        Dim y = e.Item.Height \ 2
        Using p As New Pen(Theme.Border)
            e.Graphics.DrawLine(p, 8, y, e.Item.Width - 8, y)
        End Using
    End Sub

    Protected Overrides Sub OnRenderArrow(e As ToolStripArrowRenderEventArgs)
        e.ArrowColor = Theme.TextSecondary
        MyBase.OnRenderArrow(e)
    End Sub

    ''' <summary>เครื่องหมายถูกของรายการที่ Checked (เมนูย่อยเลือกความถี่ตรวจสอบ)</summary>
    Protected Overrides Sub OnRenderItemCheck(e As ToolStripItemImageRenderEventArgs)
        Dim g = e.Graphics
        Gfx.HighQuality(g)
        Dim r = e.ImageRectangle
        Gfx.FillRounded(g, New RectangleF(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4), 5, Theme.PrimarySoft)
        IconPainter.Draw(g, IconKind.Check, New RectangleF(r.X, r.Y, r.Width, r.Height), Theme.Primary, 2.4F)
    End Sub

    Private Shared Function IsDanger(item As ToolStripItem) As Boolean
        Return TypeOf item.Tag Is String AndAlso String.Equals(CStr(item.Tag), DangerTag, StringComparison.Ordinal)
    End Function

    ''' <summary>
    ''' ไอคอนของรายการเมนู วาดตามขนาดที่เมนูใช้จริงตาม DPI
    ''' (ให้รูป 16 พิกเซลแล้วปล่อยให้เมนูขยายเองที่จอ 125% ไอคอนจะเบลอ)
    ''' </summary>
    Public Shared Function Icon(glyph As IconKind, px As Integer, c As Color) As Bitmap
        px = Math.Max(12, px)
        Dim bmp As New Bitmap(px, px)
        Using g = Graphics.FromImage(bmp)
            Gfx.HighQuality(g)
            g.Clear(Color.Transparent)
            Dim pad = Math.Max(1, px \ 10)
            IconPainter.Draw(g, glyph, New RectangleF(pad, pad, px - pad * 2, px - pad * 2), c)
        End Using
        Return bmp
    End Function

End Class

''' <summary>สีที่ตัววาดมาตรฐานยังอ่านอยู่ (เส้นขอบรายการ ฯลฯ) — ส่วนที่เหลือวาดเองใน AppMenuRenderer</summary>
Friend Class AppMenuColors
    Inherits ProfessionalColorTable

    Public Sub New()
        UseSystemColors = False
    End Sub

    Public Overrides ReadOnly Property MenuItemBorder As Color
        Get
            Return Color.Transparent
        End Get
    End Property

    Public Overrides ReadOnly Property MenuBorder As Color
        Get
            Return Theme.BorderStrong
        End Get
    End Property

    Public Overrides ReadOnly Property ToolStripDropDownBackground As Color
        Get
            Return Theme.Surface
        End Get
    End Property

    Public Overrides ReadOnly Property ImageMarginGradientBegin As Color
        Get
            Return Theme.Surface
        End Get
    End Property

    Public Overrides ReadOnly Property ImageMarginGradientMiddle As Color
        Get
            Return Theme.Surface
        End Get
    End Property

    Public Overrides ReadOnly Property ImageMarginGradientEnd As Color
        Get
            Return Theme.Surface
        End Get
    End Property

    Public Overrides ReadOnly Property SeparatorDark As Color
        Get
            Return Theme.Border
        End Get
    End Property

    Public Overrides ReadOnly Property SeparatorLight As Color
        Get
            Return Theme.Surface
        End Get
    End Property

End Class
