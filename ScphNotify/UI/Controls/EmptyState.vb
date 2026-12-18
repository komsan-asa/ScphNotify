Imports System.ComponentModel

''' <summary>
''' ข้อความ "ยังไม่มีข้อมูล" กลางพื้นที่ พร้อมไอคอน
''' Busy = True → มีวงแหวนหมุนรอบไอคอน ใช้บอกว่ากำลังค้นหา / โหลดข้อมูลอยู่ (เพิ่ม 18 ธ.ค. 2569)
''' </summary>
Public Class EmptyState
    Inherits Control

    Private _icon As IconKind = IconKind.Info
    Private _title As String = "ยังไม่มีข้อมูล"
    Private _description As String = ""
    Private _level As AlertLevel = AlertLevel.Primary
    Private _busy As Boolean
    Private _angle As Single
    Private _spin As Timer

    Public Sub New()
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or ControlStyles.UserPaint Or ControlStyles.SupportsTransparentBackColor, True)
        SetStyle(ControlStyles.Selectable, False)
        Size = New Size(360, 220)
    End Sub

    <Category("Appearance"), DefaultValue(GetType(IconKind), "Info")>
    Public Property IconKind As IconKind
        Get
            Return _icon
        End Get
        Set(value As IconKind)
            _icon = value
            Invalidate()
        End Set
    End Property

    <Category("Appearance"), DefaultValue("ยังไม่มีข้อมูล")>
    Public Property Title As String
        Get
            Return _title
        End Get
        Set(value As String)
            _title = If(value, "")
            Invalidate()
        End Set
    End Property

    <Category("Appearance"), DefaultValue("")>
    Public Property Description As String
        Get
            Return _description
        End Get
        Set(value As String)
            _description = If(value, "")
            Invalidate()
        End Set
    End Property

    <Category("Appearance"), DefaultValue(GetType(AlertLevel), "Primary")>
    Public Property Level As AlertLevel
        Get
            Return _level
        End Get
        Set(value As AlertLevel)
            _level = value
            Invalidate()
        End Set
    End Property

    ''' <summary>True = กำลังโหลด — วาดวงแหวนหมุนรอบไอคอน (หมุนเฉพาะตอนมองเห็น)</summary>
    <Category("Appearance"), DefaultValue(False)>
    Public Property Busy As Boolean
        Get
            Return _busy
        End Get
        Set(value As Boolean)
            If _busy = value Then Return
            _busy = value
            UpdateSpin()
            Invalidate()
        End Set
    End Property

    ''' <summary>แสดงสถานะกำลังโหลด (ไอคอน + ข้อความ + วงแหวนหมุน) ในคำสั่งเดียว</summary>
    Public Sub ShowBusy(title As String, Optional description As String = "", Optional icon As IconKind = IconKind.Search)
        _icon = icon
        _title = If(title, "")
        _description = If(description, "")
        _level = AlertLevel.Primary
        Busy = True
        Invalidate()
    End Sub

    Private Sub UpdateSpin()
        Dim run = _busy AndAlso Visible AndAlso Not IsDisposed
        If run AndAlso _spin Is Nothing Then
            _spin = New Timer() With {.Interval = 30}
            AddHandler _spin.Tick, Sub()
                                       _angle = (_angle + 8.0F) Mod 360.0F
                                       Invalidate()
                                   End Sub
        End If
        If _spin IsNot Nothing Then _spin.Enabled = run
    End Sub

    Protected Overrides Sub OnVisibleChanged(e As EventArgs)
        MyBase.OnVisibleChanged(e)
        UpdateSpin()
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing AndAlso _spin IsNot Nothing Then
            _spin.Stop()
            _spin.Dispose()
            _spin = Nothing
        End If
        MyBase.Dispose(disposing)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        Using b As New SolidBrush(BackColor)
            g.FillRectangle(b, ClientRectangle)
        End Using
        Gfx.HighQuality(g)

        Dim back As Color, fore As Color, accent As Color
        Theme.GetLevelColors(_level, back, fore, accent)

        Dim circle = Theme.Scale(Me, 72)
        Dim titleF = Theme.UiFont(13.0F, FontStyle.Bold)
        Dim descF = Theme.UiFont(9.75F)
        Dim maxTextW = Math.Min(Width - 40, Theme.Scale(Me, 460))
        Dim descH = If(_description = "", 0,
                       TextRenderer.MeasureText(_description, descF, New Size(maxTextW, 1000), TextFormatFlags.WordBreak Or TextFormatFlags.HorizontalCenter).Height)
        Dim totalH = circle + Theme.Scale(Me, 18) + Gfx.Measure(_title, titleF).Height + If(descH > 0, descH + Theme.Scale(Me, 6), 0)
        Dim y = Math.Max(8, (Height - totalH) \ 2)

        Dim cr As New RectangleF((Width - circle) / 2.0F, y, circle, circle)
        Using br As New SolidBrush(back)
            g.FillEllipse(br, cr)
        End Using
        Dim inset = circle * If(_busy, 0.34F, 0.28F)
        IconPainter.Draw(g, _icon, RectangleF.Inflate(cr, -inset, -inset), accent, 1.8F)
        If _busy Then
            ' วงแหวนหมุน: รางจาง ๆ + เส้นโค้งสีหลักยาว 100° หมุนรอบวงกลม
            Dim w = Theme.ScaleF(Me, 4)
            Dim ring = RectangleF.Inflate(cr, -w / 2.0F - Theme.ScaleF(Me, 3), -w / 2.0F - Theme.ScaleF(Me, 3))
            Using track As New Pen(Theme.WithAlpha(accent, 40), w), arc As New Pen(accent, w)
                arc.StartCap = Drawing2D.LineCap.Round
                arc.EndCap = Drawing2D.LineCap.Round
                g.DrawEllipse(track, ring)
                g.DrawArc(arc, ring, _angle - 90.0F, 100.0F)
            End Using
        End If

        y += circle + Theme.Scale(Me, 18)
        Dim th = Gfx.Measure(_title, titleF).Height
        Gfx.Text(g, _title, titleF, New Rectangle(0, y, Width, th + 2), Theme.TextPrimary, TextFormatFlags.HorizontalCenter Or TextFormatFlags.Top)
        y += th + Theme.Scale(Me, 6)
        If descH > 0 Then
            TextRenderer.DrawText(g, _description, descF, New Rectangle((Width - maxTextW) \ 2, y, maxTextW, descH + 4), Theme.TextSecondary,
                                  TextFormatFlags.WordBreak Or TextFormatFlags.HorizontalCenter Or TextFormatFlags.NoPrefix)
        End If
    End Sub

End Class
