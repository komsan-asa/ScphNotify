''' <summary>
''' ข้อความบรรทัดเดียวบนแถบสถานะ — ยาวกว่าช่องแล้ว "วิ่ง" (marquee) แทนการยืดแถบออก
''' (คัดจาก LabEncode Controls\BarControls.vb · แถบของทุกโปรแกรมในชุดกว้างคงที่ 518 px ข้อความที่ไม่พอดีช่องจึงต้องวิ่ง)
''' สีตัวอักษร/พื้นใช้ ForeColor/BackColor ปกติ โค้ดเดิมที่ตั้ง lblMeta.ForeColor จึงใช้ต่อได้
''' ตัวนับการเลื่อนอยู่ที่ฟอร์มเจ้าของ (NotifierWidget) เรียก Scroll ทุก ~40 มิลลิวินาทีเฉพาะตอนที่มีข้อความต้องวิ่ง
''' </summary>
Public Class MarqueeText
    Inherits Control

    Private _offset As Integer
    Private _textWidth As Integer = -1

    Public Sub New()
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
        SetStyle(ControlStyles.Selectable, False)
        TabStop = False
        BackColor = Theme.Surface
        ForeColor = Theme.TextPrimary
    End Sub

    Protected Overrides Sub OnTextChanged(e As EventArgs)
        MyBase.OnTextChanged(e)
        _textWidth = -1
        _offset = 0
        Invalidate()
    End Sub

    Protected Overrides Sub OnFontChanged(e As EventArgs)
        MyBase.OnFontChanged(e)
        _textWidth = -1
        Invalidate()
    End Sub

    ''' <summary>ความกว้างของข้อความทั้งบรรทัด (พิกเซล)</summary>
    Public ReadOnly Property TextWidth As Integer
        Get
            If _textWidth < 0 Then
                _textWidth = If(String.IsNullOrEmpty(Text), 0,
                                TextRenderer.MeasureText(Text, Font, New Size(Integer.MaxValue, Integer.MaxValue),
                                                         TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine).Width + 2)
            End If
            Return _textWidth
        End Get
    End Property

    ''' <summary>ความสูงหนึ่งบรรทัดของฟอนต์นี้ รวมสระบน สระล่าง และวรรณยุกต์ของภาษาไทย</summary>
    Public Shared Function LineHeight(f As Font) As Integer
        Return TextRenderer.MeasureText("ทดสอบ ปู่ญ์ Ag", f, New Size(Integer.MaxValue, Integer.MaxValue),
                                        TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine).Height + 1
    End Function

    ''' <summary>ข้อความยาวกว่าช่อง ต้องวิ่ง</summary>
    Public ReadOnly Property NeedsScroll As Boolean
        Get
            Return TextWidth > Width
        End Get
    End Property

    Public Sub ResetScroll()
        If _offset = 0 Then Return
        _offset = 0
        Invalidate()
    End Sub

    ''' <summary>เลื่อนข้อความไปทางซ้าย หลุดขอบซ้ายหมดแล้วเริ่มใหม่จากขอบขวา</summary>
    Public Sub Scroll(stepPx As Integer)
        If Not NeedsScroll Then
            ResetScroll()
            Return
        End If
        _offset -= stepPx
        If _offset + TextWidth < 0 Then _offset = Width
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
        Using b As New SolidBrush(BackColor)
            e.Graphics.FillRectangle(b, ClientRectangle)
        End Using
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        If String.IsNullOrEmpty(Text) Then Return
        Dim g = e.Graphics
        g.TextRenderingHint = Drawing.Text.TextRenderingHint.ClearTypeGridFit
        Dim r As New Rectangle(_offset, 0, Math.Max(TextWidth, Width) + 4, Height)
        TextRenderer.DrawText(g, Text, Font, r, ForeColor, BackColor,
                              TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or
                              TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine Or TextFormatFlags.NoPrefix)
    End Sub

End Class
