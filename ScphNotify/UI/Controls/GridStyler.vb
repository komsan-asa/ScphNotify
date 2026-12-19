Imports System.Reflection

''' <summary>ตกแต่ง DataGridView ให้เป็นตารางแบบเรียบ ทันสมัย (ไม่มีเส้นตั้ง, หัวตารางสีอ่อน, แถวสูง)</summary>
Public NotInheritable Class GridStyler

    Private Sub New()
    End Sub

    Public Shared Sub Apply(grid As DataGridView)
        With grid
            .BorderStyle = BorderStyle.None
            .BackgroundColor = Theme.Surface
            .GridColor = Theme.Border
            .CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
            .ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None
            .EnableHeadersVisualStyles = False
            .RowHeadersVisible = False
            .AllowUserToAddRows = False
            .AllowUserToDeleteRows = False
            .AllowUserToResizeRows = False
            .AllowUserToOrderColumns = False
            .ReadOnly = True
            .MultiSelect = False
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            .ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            .ColumnHeadersHeight = Theme.Scale(grid, 40)
            .RowTemplate.Height = Theme.Scale(grid, 38)
            .StandardTab = True

            With .ColumnHeadersDefaultCellStyle
                .BackColor = Theme.SurfaceAlt
                .ForeColor = Theme.TextSecondary
                .SelectionBackColor = Theme.SurfaceAlt
                .SelectionForeColor = Theme.TextSecondary
                .Font = Theme.UiFont(9.0F, FontStyle.Bold)
                .Padding = New Padding(8, 0, 8, 0)
                .Alignment = DataGridViewContentAlignment.MiddleLeft
                .WrapMode = DataGridViewTriState.False
            End With

            With .DefaultCellStyle
                .BackColor = Theme.Surface
                .ForeColor = Theme.TextPrimary
                .SelectionBackColor = Theme.PrimarySoft
                .SelectionForeColor = Theme.TextPrimary
                .Font = Theme.UiFont(9.75F)
                .Padding = New Padding(8, 0, 8, 0)
                .WrapMode = DataGridViewTriState.False
            End With

            .AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 251, 253)
        End With
        EnableDoubleBuffer(grid)
    End Sub

    ''' <summary>ลดการกระพริบตอนเลื่อนตาราง</summary>
    Public Shared Sub EnableDoubleBuffer(c As Control)
        Try
            Dim pi = GetType(Control).GetProperty("DoubleBuffered", BindingFlags.Instance Or BindingFlags.NonPublic)
            pi?.SetValue(c, True, Nothing)
        Catch
        End Try
    End Sub

    ''' <summary>เพิ่มคอลัมน์ข้อความ</summary>
    Public Shared Function AddTextColumn(grid As DataGridView, name As String, header As String, fillWeight As Single,
                                         Optional align As DataGridViewContentAlignment = DataGridViewContentAlignment.MiddleLeft,
                                         Optional minWidth As Integer = 60) As DataGridViewTextBoxColumn
        Dim col As New DataGridViewTextBoxColumn() With {
            .Name = name,
            .HeaderText = header,
            .FillWeight = fillWeight,
            .MinimumWidth = Theme.Scale(grid, minWidth),
            .SortMode = DataGridViewColumnSortMode.NotSortable
        }
        col.DefaultCellStyle.Alignment = align
        col.HeaderCell.Style.Alignment = align
        grid.Columns.Add(col)
        Return col
    End Function

    ''' <summary>
    ''' ขยายความกว้างขั้นต่ำของคอลัมน์ให้พอดีข้อมูลที่ใส่แล้ว (รวมตัวหนาจาก CellFormatting)
    ''' ตาราง Fill ปกติบีบคอลัมน์ตามสัดส่วน ตัวเลขยาว ๆ จึงถูกตัดเป็น "1..." — เรียกหลังใส่แถวเสร็จ
    ''' ช่องรวมเกินความกว้างตาราง = มีแถบเลื่อนแนวนอนแทนการตัดตัวเลข · names ว่าง = ทุกคอลัมน์
    ''' </summary>
    Public Shared Sub FitToContent(grid As DataGridView, ParamArray names As String())
        If grid.Rows.Count = 0 Then Return
        Dim maxW = Theme.Scale(grid, 420)
        For Each col As DataGridViewColumn In grid.Columns
            If names IsNot Nothing AndAlso names.Length > 0 AndAlso Not names.Contains(col.Name) Then Continue For
            If Not col.Visible Then Continue For
            Dim need = col.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, True) + Theme.Scale(grid, 8)
            If need > col.MinimumWidth Then col.MinimumWidth = Math.Min(need, maxW)
        Next
    End Sub

End Class
