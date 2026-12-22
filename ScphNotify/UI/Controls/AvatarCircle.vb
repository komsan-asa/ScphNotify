Imports System.ComponentModel
Imports System.Drawing.Drawing2D

''' <summary>รูปวงกลมแทนผู้ป่วย (ไอคอนคนบนพื้นไล่สี)</summary>
Public Class AvatarCircle
    Inherits Control

    Private _active As Boolean = True
    Private _badge As String = ""
    Private _overflow As Integer

    Public Sub New()
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or ControlStyles.UserPaint Or ControlStyles.SupportsTransparentBackColor, True)
        SetStyle(ControlStyles.Selectable, False)
        Size = New Size(48, 48)
    End Sub

    ''' <summary>False = ไม่มีผู้ป่วย (สีเทา)</summary>
    <DefaultValue(True)>
    Public Property Active As Boolean
        Get
            Return _active
        End Get
        Set(value As Boolean)
            _active = value
            Invalidate()
        End Set
    End Property

    ''' <summary>ตัวเลขแจ้งเตือนวงกลมแดงลอยที่มุมขวาบนของรูปคน ("" = ไม่แสดง) — เพิ่ม 22 ธ.ค. 2569</summary>
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property BadgeText As String
        Get
            Return _badge
        End Get
        Set(value As String)
            _badge = If(value, "")
            Invalidate()
        End Set
    End Property

    ''' <summary>
    ''' พื้นที่เผื่อด้านบนและขวาให้ป้ายตัวเลขยื่นออกนอกวงกลม (พิกเซล) — วงกลมชิดซ้ายล่าง
    ''' 0 = วงกลมเต็มคอนโทรลแบบเดิม (หน้าต่างหลักใช้แบบนี้)
    ''' </summary>
    <Browsable(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property BadgeOverflow As Integer
        Get
            Return _overflow
        End Get
        Set(value As Integer)
            _overflow = Math.Max(0, value)
            Invalidate()
        End Set
    End Property

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        Gfx.PaintParentBackground(Me, g)
        Gfx.HighQuality(g)
        Dim s = Math.Min(Width, Height) - 1 - _overflow
        Dim r = If(_overflow = 0,
                   New RectangleF((Width - s) / 2.0F, (Height - s) / 2.0F, s, s),
                   New RectangleF(0, Height - s - 1, s, s))
        Dim c1 = If(_active, Color.FromArgb(20, 184, 166), Theme.BorderStrong)
        Dim c2 = If(_active, Color.FromArgb(13, 116, 144), Theme.TextMuted)
        Using br As New LinearGradientBrush(r, c1, c2, 45.0F)
            g.FillEllipse(br, r)
        End Using
        Dim inset = s * 0.26F
        IconPainter.Draw(g, IconKind.User, RectangleF.Inflate(r, -inset, -inset), Color.White, 2.0F)

        If _badge <> "" Then
            ' วงกลมแดง ขอบขาว มุมขวาบน (ข้อความยาวกว่า 1 หลัก = ยืดเป็นแคปซูล)
            Dim f = Theme.UiFont(7.5F, FontStyle.Bold)   ' ฟอนต์จากแคชของ Theme — ห้าม Dispose
            Dim ts = TextRenderer.MeasureText(_badge, f, New Size(Integer.MaxValue, Integer.MaxValue), TextFormatFlags.NoPadding)
            Dim bh = Math.Max(Theme.Scale(Me, 16), ts.Height + Theme.Scale(Me, 3))
            Dim bw = Math.Max(bh, ts.Width + Theme.Scale(Me, 8))
            Dim br As New RectangleF(Width - bw - 1, 0, bw, bh)
            Dim ring = Theme.ScaleF(Me, 1.5F)
            Gfx.FillRounded(g, RectangleF.Inflate(br, 0, 0), bh / 2.0F, Color.White)
            Gfx.FillRounded(g, RectangleF.Inflate(br, -ring, -ring), (bh - ring * 2) / 2.0F, Theme.Danger)
            TextRenderer.DrawText(g, _badge, f, Rectangle.Round(br), Color.White,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
        End If
    End Sub

End Class
