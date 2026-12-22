Imports System.Globalization
Imports System.Text.RegularExpressions
Imports MySqlConnector

''' <summary>
''' จับคู่รหัส (scph_notify_mapping) — อ่าน/บันทึก/ค้นรายการต้นทาง และตัวช่วยสร้างเงื่อนไข SQL
''' ทุกเงื่อนไข: หัวข้อที่จับคู่แล้วใช้รหัสที่จับคู่ · ยังไม่จับคู่ใช้เงื่อนไขเดิมของโปรแกรม (fallback)
''' </summary>
Partial Public Class MySqlHosRepository

    Private Const MappingTable As String = "scph_notify_mapping"

    Private Shared ReadOnly Property Map As CodeMap
        Get
            Return CodeMappingService.Current
        End Get
    End Property

    ''' <summary>จับคู่แล้ว = "column IN ('a', 'b')" · ยังไม่จับคู่ = fallback (เงื่อนไขเดิม)</summary>
    Private Shared Function CodeCond(key As String, column As String, fallback As String) As String
        Dim codes = Map.Codes(key)
        If codes.Length = 0 Then Return fallback
        Return $"{column} IN ({CodeMap.SqlList(codes)})"
    End Function

    ''' <summary>รายการรหัสสำหรับ IN (...) — จับคู่แล้วใช้รหัสที่จับคู่ ไม่งั้นใช้ค่าเริ่มต้น</summary>
    Private Shared Function CodeListSql(key As String, ParamArray defaults As String()) As String
        Dim codes = Map.Codes(key)
        Return CodeMap.SqlList(If(codes.Length > 0, codes, defaults))
    End Function

    ''' <summary>รหัสที่จับคู่ (หลายหัวข้อรวมกัน) หรือค่าเริ่มต้นของแต่ละหัวข้อ</summary>
    Private Shared Function ClinicCodes(ParamArray keyDefaults As String()) As String()
        Dim list As New List(Of String)
        For i = 0 To keyDefaults.Length - 2 Step 2
            Dim codes = Map.Codes(keyDefaults(i))
            If codes.Length > 0 Then list.AddRange(codes) Else list.Add(keyDefaults(i + 1))
        Next
        Return list.Where(Function(c) CodeMap.SafeCode(c) <> "").Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
    End Function

    ''' <summary>รูปแบบ REGEXP ของ ICD10 — จับคู่แล้ว = ขึ้นต้นด้วยรหัสที่จับคู่ (ตัดจุดออก E11.9 = E119)</summary>
    Private Shared Function IcdPattern(key As String, fallback As String) As String
        Dim codes = Map.Codes(key).
            Select(Function(c) Regex.Replace(c.ToUpperInvariant(), "[^A-Z0-9]", "")).
            Where(Function(c) c <> "").Distinct().ToArray()
        If codes.Length = 0 Then Return fallback
        Return "^(" & String.Join("|", codes) & ")"
    End Function

    ''' <summary>เงื่อนไขสิทธิผู้ต้องขัง — ยังไม่จับคู่ใช้ชื่อสิทธิ LIKE @prison (ผู้เรียกส่ง @prison = '%ขัง%')</summary>
    Private Shared Function PrisonerCond(pttypeColumn As String, nameColumn As String) As String
        Return CodeCond(MappingCatalog.PttypePrisoner, pttypeColumn, nameColumn & " LIKE @prison")
    End Function

    '──────────────────────── อ่าน / บันทึก ────────────────────────

    Public Async Function GetCodeMappingsAsync() As Task(Of CodeMap) Implements IHosRepository.GetCodeMappingsAsync
        Dim tables = Await GetTableNamesAsync().ConfigureAwait(False)
        If Not tables.Contains(MappingTable) Then Return New CodeMap(Nothing, False)
        Dim rows = Await QueryAsync(
            "SELECT map_key, item_code, item_name FROM `scph_notify_mapping` ORDER BY map_key, item_code",
            Function(r) Tuple.Create(StrOf(r, "map_key").Trim(), New MapItem With {.Code = StrOf(r, "item_code").Trim(), .Name = StrOf(r, "item_name").Trim()})).ConfigureAwait(False)
        Dim dict As New Dictionary(Of String, List(Of MapItem))(StringComparer.OrdinalIgnoreCase)
        For Each row In rows
            If row.Item1 = "" OrElse row.Item2.Code = "" Then Continue For
            Dim list As List(Of MapItem) = Nothing
            If Not dict.TryGetValue(row.Item1, list) Then
                list = New List(Of MapItem)
                dict(row.Item1) = list
            End If
            list.Add(row.Item2)
        Next
        Return New CodeMap(dict, True)
    End Function

    Public Async Function SaveCodeMappingAsync(key As String, items As IList(Of MapItem), updatedBy As String) As Task Implements IHosRepository.SaveCodeMappingAsync
        Dim clean = If(items, New List(Of MapItem)()).
            Where(Function(i) i IsNot Nothing AndAlso CodeMap.SafeCode(i.Code) <> "").
            GroupBy(Function(i) CodeMap.SafeCode(i.Code), StringComparer.OrdinalIgnoreCase).
            Select(Function(g) g.First()).ToList()
        Dim sql = "DELETE FROM `scph_notify_mapping` WHERE map_key = @k"
        Try
            Using conn As New MySqlConnection(_cs)
                Await conn.OpenAsync().ConfigureAwait(False)
                Using tx = Await conn.BeginTransactionAsync().ConfigureAwait(False)
                    Using cmd As New MySqlCommand(sql, conn, tx)
                        cmd.Parameters.Add(P("@k", key))
                        Await cmd.ExecuteNonQueryAsync().ConfigureAwait(False)
                    End Using
                    sql = "INSERT INTO `scph_notify_mapping` (map_key, item_code, item_name, updated_by, updated_at) VALUES (@k, @c, @n, @u, NOW())"
                    For Each item In clean
                        Using cmd As New MySqlCommand(sql, conn, tx)
                            cmd.Parameters.Add(P("@k", key))
                            cmd.Parameters.Add(P("@c", CodeMap.SafeCode(item.Code)))
                            cmd.Parameters.Add(P("@n", Clip(If(item.Name, ""), 250)))
                            cmd.Parameters.Add(P("@u", Clip(If(updatedBy, ""), 50)))
                            Await cmd.ExecuteNonQueryAsync().ConfigureAwait(False)
                        End Using
                    Next
                    Await tx.CommitAsync().ConfigureAwait(False)
                End Using
            End Using
        Catch ex As Exception
            Throw New HosQueryException(ex.Message, sql, ex)
        End Try
    End Function

    Private Shared Function Clip(s As String, n As Integer) As String
        Return If(s.Length > n, s.Substring(0, n), s)
    End Function

    Public Function SearchMapSourceAsync(group As MapGroup, search As String, maxRows As Integer) As Task(Of List(Of MapItem)) Implements IHosRepository.SearchMapSourceAsync
        Dim q = If(search, "").Trim()
        Dim limit = Math.Max(1, Math.Min(1000, maxRows)).ToString(CultureInfo.InvariantCulture)
        Dim sql As String
        Select Case group
            Case MapGroup.Lab
                sql = "SELECT lab_items_code AS code, lab_items_name AS name FROM lab_items
                        WHERE lab_items_name LIKE @q OR lab_items_code LIKE @p ORDER BY lab_items_name"
            Case MapGroup.Drug
                sql = "SELECT icode AS code,
                              CONCAT(IFNULL(name, ''), IF(IFNULL(generic_name, '') = '' OR generic_name = name, '', CONCAT(' (', generic_name, ')'))) AS name
                         FROM drugitems
                        WHERE name LIKE @q OR generic_name LIKE @q OR icode LIKE @p ORDER BY name"
            Case MapGroup.Clinic
                sql = "SELECT clinic AS code, name FROM clinic WHERE name LIKE @q OR clinic LIKE @p ORDER BY clinic"
            Case MapGroup.NonDrug
                sql = "SELECT icode AS code, name FROM nondrugitems WHERE name LIKE @q OR icode LIKE @p ORDER BY name"
            Case MapGroup.Icd10
                sql = "SELECT code, name FROM icd101 WHERE code LIKE @p OR name LIKE @q ORDER BY code"
            Case MapGroup.Pttype
                sql = "SELECT pttype AS code, name FROM pttype WHERE name LIKE @q OR pttype LIKE @p ORDER BY pttype"
            Case Else
                Return Task.FromResult(New List(Of MapItem))
        End Select
        sql &= " LIMIT " & limit
        Return QueryAsync(Of MapItem)(sql,
                          Function(r) New MapItem With {.Code = StrOf(r, "code").Trim(), .Name = StrOf(r, "name").Trim()},
                          P("@q", "%" & q & "%"), P("@p", q & "%"))
    End Function

End Class
