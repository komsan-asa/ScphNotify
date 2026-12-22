Imports System.Text

''' <summary>
''' ตรวจว่าฐานข้อมูลที่เชื่อมต่ออยู่มีตาราง คอลัมน์ และฟังก์ชันครบตามที่ ScphNotify ต้องใช้หรือไม่
'''
''' แบ่งหน้าที่ชัดเจน
'''   - ของ HOSxP        : ตรวจอย่างเดียว ถ้าขาดให้แจ้งผู้ดูแลระบบไปจัดการเอง
'''                        โปรแกรมไม่สร้างและไม่แก้ เพราะเสี่ยงทำระบบโรงพยาบาลพัง
'''   - ตารางเสริมของเรา : สร้างใหม่หรือเติมคอลัมน์ที่ขาดให้ได้ (opdscreen_occupational, depcode_occupational)
''' </summary>
Public NotInheritable Class DbSchemaChecker

    Private Sub New()
    End Sub

    Public Class Report
        Public Property Results As New List(Of DbCheckResult)
        Public Property FailedReason As String = ""

        Public ReadOnly Property Ok As Integer
            Get
                Return Results.Where(Function(r) r.Status = DbCheckStatus.Ok).Count()
            End Get
        End Property

        Public ReadOnly Property Missing As Integer
            Get
                Return Results.Where(Function(r) r.Status = DbCheckStatus.Missing).Count()
            End Get
        End Property

        Public ReadOnly Property Incomplete As Integer
            Get
                Return Results.Where(Function(r) r.Status = DbCheckStatus.MissingColumns).Count()
            End Get
        End Property

        Public ReadOnly Property Fixable As List(Of DbCheckResult)
            Get
                Return Results.Where(Function(r) r.Fixable).ToList()
            End Get
        End Property

        ''' <summary>รายการที่ขาดและโปรแกรมแก้เองไม่ได้ (ของ HOSxP) — ต้องให้ผู้ดูแลระบบจัดการ</summary>
        Public ReadOnly Property NeedsAdmin As List(Of DbCheckResult)
            Get
                Return Results.Where(Function(r) r.Status <> DbCheckStatus.Ok AndAlso Not r.Fixable).ToList()
            End Get
        End Property

        Public ReadOnly Property AllOk As Boolean
            Get
                Return Results.Count > 0 AndAlso Results.All(Function(r) r.Status = DbCheckStatus.Ok)
            End Get
        End Property
    End Class

    '──────────────── ตรวจ ────────────────

    Public Shared Async Function RunAsync(repo As IHosRepository) As Task(Of Report)
        Dim report As New Report()
        Dim specs = DbSchemaSpec.All()

        Dim tables As HashSet(Of String)
        Dim routines As HashSet(Of String)
        Dim schemas As HashSet(Of String)
        Try
            tables = Await repo.GetTableNamesAsync().ConfigureAwait(True)
            routines = Await repo.GetRoutineNamesAsync().ConfigureAwait(True)
            schemas = Await repo.GetSchemaNamesAsync().ConfigureAwait(True)
        Catch ex As Exception
            ' อ่าน information_schema ไม่ได้ = ต่อฐานข้อมูลไม่ได้ หรือบัญชีไม่มีสิทธิ์
            report.FailedReason = ex.Message
            For Each spec In specs
                report.Results.Add(New DbCheckResult With {.Spec = spec, .Status = DbCheckStatus.Unknown, .Detail = ex.Message})
            Next
            Return report
        End Try

        For Each spec In specs
            report.Results.Add(Await CheckOneAsync(repo, spec, tables, routines, schemas).ConfigureAwait(True))
        Next
        Return report
    End Function

    Private Shared Async Function CheckOneAsync(repo As IHosRepository, spec As DbObjectSpec,
                                                tables As HashSet(Of String), routines As HashSet(Of String),
                                                schemas As HashSet(Of String)) As Task(Of DbCheckResult)
        Dim result As New DbCheckResult With {.Spec = spec}
        Dim key = spec.Name.ToLowerInvariant()

        Select Case spec.Kind
            Case DbObjectKind.Schema
                If key = "hosxp_gateway" AndAlso Not repo.IsDemo Then
                    ' LAB Gateway ตั้งให้อยู่คนละเครื่อง / ชื่อฐานอื่น / ปิดได้ (Ctrl+F6 › LAB Gateway…) — ทดสอบตามค่าที่ตั้งจริง
                    Dim g = If(AppConfig.Current.Gateway, New GatewaySettings())
                    If g.IsOff() Then
                        result.Status = DbCheckStatus.Ok
                        result.Detail = "ปิดไว้ — หน้าผล LAB ไม่แสดงธงค่าผิดปกติ"
                    Else
                        Dim problem = Await MySqlHosRepository.TestGatewayAsync(g, AppConfig.Current.Database).ConfigureAwait(True)
                        result.Status = If(problem = "", DbCheckStatus.Ok, DbCheckStatus.Missing)
                        result.Detail = If(g.IsSeparate(),
                                           $"แยกเครื่อง {g.Connection.Server}:{g.Connection.Port} / {g.Connection.Database}",
                                           "เครื่องเดียวกับ hos (ฐาน " & g.SafeSchemaName() & ")") &
                                        If(problem = "", "", " — " & problem)
                    End If
                Else
                    result.Status = If(schemas.Contains(key), DbCheckStatus.Ok, DbCheckStatus.Missing)
                End If

            Case DbObjectKind.Routine
                result.Status = If(routines.Contains(key), DbCheckStatus.Ok, DbCheckStatus.Missing)

            Case Else
                If Not tables.Contains(key) Then
                    result.Status = DbCheckStatus.Missing
                ElseIf spec.Columns.Count = 0 Then
                    result.Status = DbCheckStatus.Ok
                Else
                    Try
                        Dim cols = Await repo.GetColumnNamesAsync(spec.Name).ConfigureAwait(True)
                        For Each c In spec.Columns
                            If Not cols.Contains(c.Name.ToLowerInvariant()) Then result.MissingColumns.Add(c)
                        Next
                        result.Status = If(result.MissingColumns.Count = 0, DbCheckStatus.Ok, DbCheckStatus.MissingColumns)
                        If result.MissingColumns.Count > 0 Then
                            result.Detail = String.Join(", ", result.MissingColumns.Select(Function(c) c.Name))
                        End If
                    Catch ex As Exception
                        result.Status = DbCheckStatus.Unknown
                        result.Detail = ex.Message
                    End Try
                End If
        End Select
        Return result
    End Function

    '──────────────── แก้ไข (เฉพาะตารางเสริมของเรา) ────────────────

    Public Class FixOutcome
        Public Property Applied As Integer
        Public Property Failed As New List(Of String)
    End Class

    ''' <summary>
    ''' รันคำสั่งแก้ของรายการที่แก้ได้ — กรอง Owner ซ้ำอีกชั้นตรงนี้
    ''' ต่อให้ตัวเรียกส่งรายการของ HOSxP มาผิด ก็จะไม่ถูกรัน
    ''' </summary>
    Public Shared Async Function ApplyFixesAsync(repo As IHosRepository, items As IList(Of DbCheckResult)) As Task(Of FixOutcome)
        Dim outcome As New FixOutcome()
        For Each item In items
            If item.Spec Is Nothing OrElse item.Spec.Owner <> DbObjectOwner.App Then Continue For
            Dim sql = item.FixSql().TrimEnd(";"c)
            If sql = "" Then Continue For
            Try
                Await repo.ExecuteSchemaDdlAsync(sql).ConfigureAwait(True)
                outcome.Applied += 1
            Catch ex As Exception
                outcome.Failed.Add($"{item.Spec.Name}: {ex.Message}")
            End Try
        Next
        Return outcome
    End Function

    '──────────────── สคริปต์ SQL สำหรับผู้ดูแลระบบ ────────────────

    ''' <summary>รวมคำสั่งที่ต้องรันทั้งหมดเป็นสคริปต์เดียว ให้ก๊อปไปรันใน Navicat / HeidiSQL ได้</summary>
    Public Shared Function BuildScript(report As Report, databaseName As String) As String
        Dim sb As New StringBuilder()
        sb.AppendLine("-- ScphNotify — คำสั่งปรับฐานข้อมูลให้ตรงกับที่ระบบต้องใช้")
        sb.AppendLine($"-- ฐานข้อมูล : {databaseName}")
        sb.AppendLine($"-- สร้างเมื่อ : {ThaiDate.LongDate(Date.Today)} {DateTime.Now:HH:mm} น.")
        sb.AppendLine()

        Dim fixable = report.Fixable
        If fixable.Count = 0 Then
            sb.AppendLine("-- ไม่มีตารางเสริมที่ต้องสร้างหรือปรับ")
        Else
            sb.AppendLine("-- ===== ตารางเสริมของระบบคัดกรอง (ไม่ใช่ตารางมาตรฐานของ HOSxP) =====")
            For Each item In fixable
                sb.AppendLine()
                sb.AppendLine($"-- {item.Spec.Name} : {item.Spec.Purpose}")
                sb.AppendLine(item.FixSql())
            Next
        End If

        Dim admin = report.NeedsAdmin
        If admin.Count > 0 Then
            sb.AppendLine()
            sb.AppendLine("-- ===== ต่อไปนี้เป็นของ HOSxP โปรแกรมไม่แก้ให้ =====")
            sb.AppendLine("-- ถ้าขาดแปลว่าต่อผิดฐานข้อมูล หรือ HOSxP คนละรุ่น")
            sb.AppendLine("-- ให้ผู้ดูแลระบบตรวจสอบเอง อย่าสร้างตารางของ HOSxP ขึ้นมาเองโดยไม่จำเป็น")
            For Each item In admin
                sb.AppendLine($"--   [{item.StatusText}] {item.Spec.KindText} {item.Spec.Name}" &
                              If(item.Detail = "", "", $" ({item.Detail})") & " — " & item.Spec.Purpose)
            Next
        End If
        Return sb.ToString()
    End Function

End Class
