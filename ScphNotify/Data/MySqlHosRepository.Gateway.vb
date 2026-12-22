Imports MySqlConnector

''' <summary>
''' ผล LAB + ธงค่าผิดปกติจาก LAB Gateway (hosxp_gateway) — เพิ่ม 22 ธ.ค. 2569
''' เดิมอ่าน hosxp_gateway แบบข้ามฐานในคำสั่งเดียว (ต้องอยู่ MySQL เครื่องเดียวกับ hos และถ้าไม่มีฐานนี้ หน้าผล LAB error ทั้งหน้า)
''' ตอนนี้: เครื่องเดียวกัน = คำสั่งเดียวเหมือนเดิม (ล้มเหลว = ดึงซ้ำแบบไม่มีธง) · คนละเครื่อง = ดึงผลจาก hos แล้วถามธงจาก gateway ด้วยเลขใบสั่ง
''' </summary>
Partial Public Class MySqlHosRepository

    ''' <summary>ปัญหาล่าสุดของการอ่านธงจาก LAB Gateway ("" = ปกติ / ไม่ได้ใช้) — หน้าผล LAB แสดงต่อท้ายจำนวนผล</summary>
    Public Shared Property LastGatewayProblem As String = ""

    Private Shared ReadOnly Property GatewayConfig As GatewaySettings
        Get
            Return If(AppConfig.Current.Gateway, New GatewaySettings())
        End Get
    End Property

    ' classLab.getDataLabByHnByLabName
    Public Async Function GetLabResultsAsync(hn As String, yearFrom As Integer, yearTo As Integer, labName As String) As Task(Of List(Of LabResultRow)) Implements IHosRepository.GetLabResultsAsync
        Dim g = GatewayConfig
        If Not g.IsOff() AndAlso Not g.IsSeparate() Then
            Try
                Dim flag = "(SELECT s.lab_result_status_code
                               FROM `" & g.SafeSchemaName() & "`.lab_order lo2
                               LEFT OUTER JOIN `" & g.SafeSchemaName() & "`.lab_result_status s ON s.lab_result_status_id = lo2.lab_result_status
                              WHERE lo2.lab_order_number = lo.lab_order_number
                                AND lo2.lab_items_code = lo.lab_items_code LIMIT 1)"
                Dim withFlags = Await QueryLabResultsAsync(hn, yearFrom, yearTo, labName, flag).ConfigureAwait(False)
                LastGatewayProblem = ""
                Return withFlags.Select(Function(x) x.Item1).ToList()
            Catch ex As Exception
                ' ไม่มีฐาน hosxp_gateway / ไม่มีสิทธิ์ → ดึงใหม่แบบไม่มีธง (ข้อผิดพลาดอื่นจะเกิดซ้ำด้านล่างและแจ้งตามปกติ)
                LastGatewayProblem = ShortError(ex)
            End Try
        End If

        Dim rows = Await QueryLabResultsAsync(hn, yearFrom, yearTo, labName, "''").ConfigureAwait(False)
        If g.IsSeparate() Then
            Await FillFlagsFromGatewayAsync(rows, g).ConfigureAwait(False)
        ElseIf g.IsOff() Then
            LastGatewayProblem = ""
        End If
        Return rows.Select(Function(x) x.Item1).ToList()
    End Function

    ''' <summary>ผล LAB จาก hos — flagSql = นิพจน์ SQL ของคอลัมน์ flag ("''" = ไม่มีธง) · คืนคู่ (แถว, lab_items_code)</summary>
    Private Function QueryLabResultsAsync(hn As String, yearFrom As Integer, yearTo As Integer, labName As String, flagSql As String) As Task(Of List(Of Tuple(Of LabResultRow, String)))
        Dim sql =
            "SELECT lh.lab_order_number, lh.report_date, lo.lab_items_code, lo.lab_items_name_ref, lo.lab_order_result, lo.lab_items_normal_value_ref,
                    " & flagSql & " AS flag,
                    (SELECT lab_items_sub_group_name FROM `lab_items_sub_group`
                      WHERE lab_items_sub_group_code = lo.lab_items_sub_group_code LIMIT 1) AS sub_group_name
               FROM lab_order lo
               LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
              WHERE 1
                AND lh.hn = @hn
                AND YEAR(receive_date) + 543 BETWEEN @y1 AND @y2
                AND UPPER(lo.lab_items_name_ref) = UPPER(@lab)
              ORDER BY lo.lab_order_number DESC"
        Return QueryAsync(Of Tuple(Of LabResultRow, String))(sql,
            Function(r) Tuple.Create(New LabResultRow With {
                .OrderNumber = StrOf(r, "lab_order_number"),
                .ReportDate = DateOf(r, "report_date"),
                .ItemName = StrOf(r, "lab_items_name_ref"),
                .Result = StrOf(r, "lab_order_result"),
                .NormalValue = StrOf(r, "lab_items_normal_value_ref"),
                .Flag = StrOf(r, "flag"),
                .SubGroup = StrOf(r, "sub_group_name")
            }, StrOf(r, "lab_items_code").Trim()),
            P("@hn", hn), P("@y1", yearFrom), P("@y2", yearTo), P("@lab", labName))
    End Function

    ''' <summary>LAB Gateway คนละเครื่อง: ถามธงด้วยเลขใบสั่ง (ทีละไม่เกิน 500 ใบ) — ต่อไม่ได้ = ไม่มีธง ไม่โยนข้อผิดพลาด</summary>
    Private Shared Async Function FillFlagsFromGatewayAsync(rows As List(Of Tuple(Of LabResultRow, String)), g As GatewaySettings) As Task
        If rows.Count = 0 Then Return
        Dim orders = rows.Select(Function(x) CodeMap.SafeCode(x.Item1.OrderNumber)).Where(Function(o) o <> "").Distinct().ToList()
        If orders.Count = 0 Then Return
        Dim flags As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Try
            Using conn As New MySqlConnection(BuildConnectionString(g.Connection))
                Await conn.OpenAsync().ConfigureAwait(False)
                For i = 0 To orders.Count - 1 Step 500
                    Dim batch = orders.Skip(i).Take(500)
                    Dim sql = "SELECT lo2.lab_order_number, lo2.lab_items_code, s.lab_result_status_code
                                 FROM lab_order lo2
                                 LEFT OUTER JOIN lab_result_status s ON s.lab_result_status_id = lo2.lab_result_status
                                WHERE lo2.lab_order_number IN (" & CodeMap.SqlList(batch) & ")"
                    Using cmd As New MySqlCommand(sql, conn)
                        Using reader = Await cmd.ExecuteReaderAsync().ConfigureAwait(False)
                            While Await reader.ReadAsync().ConfigureAwait(False)
                                Dim key = StrOf(reader, "lab_order_number").Trim() & "|" & StrOf(reader, "lab_items_code").Trim()
                                Dim v = StrOf(reader, "lab_result_status_code").Trim()
                                If v <> "" AndAlso Not flags.ContainsKey(key) Then flags(key) = v
                            End While
                        End Using
                    End Using
                Next
            End Using
            LastGatewayProblem = ""
        Catch ex As Exception
            LastGatewayProblem = If(ex.InnerException IsNot Nothing, ex.InnerException.Message, ex.Message)
            Return
        End Try
        For Each x In rows
            Dim v As String = Nothing
            If flags.TryGetValue(x.Item1.OrderNumber.Trim() & "|" & x.Item2, v) Then x.Item1.Flag = v
        Next
    End Function

    ''' <summary>
    ''' ทดสอบ LAB Gateway ตามค่าที่ระบุ — คืน "" เมื่อใช้ได้ หรือข้อความปัญหา
    ''' same = ผ่านการเชื่อมต่อของ hos (hosSettings) · separate = ต่อแยก · off = "" เสมอ
    ''' </summary>
    Public Shared Async Function TestGatewayAsync(g As GatewaySettings, hosSettings As DatabaseSettings) As Task(Of String)
        If g Is Nothing OrElse g.IsOff() Then Return ""
        Dim cs As String
        Dim prefix As String
        If g.IsSeparate() Then
            If String.IsNullOrWhiteSpace(g.Connection?.Server) Then Return "ยังไม่ได้ระบุเซิร์ฟเวอร์ของ LAB Gateway"
            cs = BuildConnectionString(g.Connection)
            prefix = ""
        Else
            cs = BuildConnectionString(hosSettings)
            prefix = "`" & g.SafeSchemaName() & "`."
        End If
        Try
            Using conn As New MySqlConnection(cs)
                Await conn.OpenAsync().ConfigureAwait(False)
                Using cmd As New MySqlCommand(
                    "SELECT (SELECT COUNT(*) FROM " & prefix & "lab_result_status) AS n_status,
                            (SELECT lab_order_number FROM " & prefix & "lab_order LIMIT 1) AS one_order", conn)
                    Await cmd.ExecuteScalarAsync().ConfigureAwait(False)
                End Using
            End Using
            Return ""
        Catch ex As Exception
            Return If(ex.InnerException IsNot Nothing, ex.InnerException.Message, ex.Message)
        End Try
    End Function

End Class
