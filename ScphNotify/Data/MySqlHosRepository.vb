Imports MySqlConnector

''' <summary>
''' เข้าถึงฐานข้อมูล HOSxP ผ่าน MySqlConnector
''' SQL ทุกคำสั่งย้ายมาจาก classNcdClinic / classOvst / classPatient / classLab / classLogin / classOccupational
''' ของโปรแกรมเดิม — เปลี่ยนจากการต่อ string เป็น parameter (@hn ...) เพื่อป้องกัน SQL Injection
''' </summary>
Partial Public Class MySqlHosRepository
    Implements IHosRepository

    Private ReadOnly _settings As DatabaseSettings
    Private ReadOnly _cs As String

    Public Sub New(settings As DatabaseSettings)
        _settings = settings.Clone()
        _cs = BuildConnectionString(_settings)
    End Sub

    Public Shared Function BuildConnectionString(s As DatabaseSettings) As String
        Dim b As New MySqlConnectionStringBuilder()
        b.Server = s.Server
        b.Port = CUInt(If(s.Port > 0, s.Port, 3306))
        b.Database = s.Database
        b.UserID = s.UserName
        b.Password = s.GetPassword()
        b.ConnectionTimeout = CUInt(Math.Max(3, s.ConnectTimeoutSeconds))
        b.DefaultCommandTimeout = CUInt(Math.Max(5, s.CommandTimeoutSeconds))
        b.SslMode = If(s.UseSsl, MySqlSslMode.Preferred, MySqlSslMode.None)
        b.ConvertZeroDateTime = True          ' HOSxP มีวันที่ 0000-00-00
        ' หมายเหตุ: MySqlConnector รับ-ส่งข้อความเป็น utf8mb4 เสมอ เซิร์ฟเวอร์จะแปลงคอลัมน์ tis620 ให้อัตโนมัติ
        Return b.ConnectionString
    End Function

    Public ReadOnly Property Description As String Implements IHosRepository.Description
        Get
            Return _settings.DisplayName
        End Get
    End Property

    Public ReadOnly Property IsDemo As Boolean Implements IHosRepository.IsDemo
        Get
            Return False
        End Get
    End Property

    '──────────────────────── Helpers ────────────────────────

    Private Shared Function P(name As String, value As Object) As MySqlParameter
        Return New MySqlParameter(name, If(value, DBNull.Value))
    End Function

    Private Async Function QueryAsync(Of T)(sql As String, map As Func(Of IDataRecord, T), ParamArray ps As MySqlParameter()) As Task(Of List(Of T))
        Dim list As New List(Of T)
        Try
            Using conn As New MySqlConnection(_cs)
                Await conn.OpenAsync().ConfigureAwait(False)
                Using cmd As New MySqlCommand(sql, conn)
                    If ps IsNot Nothing Then
                        For Each prm In ps
                            cmd.Parameters.Add(prm)
                        Next
                    End If
                    Using reader = Await cmd.ExecuteReaderAsync().ConfigureAwait(False)
                        While Await reader.ReadAsync().ConfigureAwait(False)
                            list.Add(map(reader))
                        End While
                    End Using
                End Using
            End Using
        Catch ex As Exception
            Throw New HosQueryException(ex.Message, sql, ex)
        End Try
        Return list
    End Function

    Private Async Function ExecuteAsync(sql As String, ParamArray ps As MySqlParameter()) As Task(Of Integer)
        Try
            Using conn As New MySqlConnection(_cs)
                Await conn.OpenAsync().ConfigureAwait(False)
                Using cmd As New MySqlCommand(sql, conn)
                    For Each prm In ps
                        cmd.Parameters.Add(prm)
                    Next
                    Return Await cmd.ExecuteNonQueryAsync().ConfigureAwait(False)
                End Using
            End Using
        Catch ex As Exception
            Throw New HosQueryException(ex.Message, sql, ex)
        End Try
    End Function

    Private Async Function FirstStringAsync(sql As String, column As String, ParamArray ps As MySqlParameter()) As Task(Of String)
        Dim rows = Await QueryAsync(sql, Function(r) StrOf(r, column), ps).ConfigureAwait(False)
        Return If(rows.Count > 0, rows(0), "")
    End Function

    '──────────────────────── Connection ────────────────────────

    Public Async Function TestConnectionAsync() As Task Implements IHosRepository.TestConnectionAsync
        Try
            Using conn As New MySqlConnection(_cs)
                Await conn.OpenAsync().ConfigureAwait(False)
            End Using
        Catch ex As Exception
            Throw New HosQueryException(ex.Message, "(open connection)", ex)
        End Try
    End Function

    '──────────────────────── ผู้ป่วยที่ล็อกไว้ ────────────────────────

    ' classOvst.getDataLockVnByComputer
    Public Function GetLockedVnAsync(computerName As String) As Task(Of String) Implements IHosRepository.GetLockedVnAsync
        Return FirstStringAsync(
            "SELECT vn FROM `vn_lock` WHERE lock_computer = @computer LIMIT 1",
            "vn", P("@computer", computerName))
    End Function

    ' classOvst.getDataPateintByVn
    Public Async Function GetPatientByVnAsync(vn As String) As Task(Of PatientHeader) Implements IHosRepository.GetPatientByVnAsync
        Const sql As String =
            "SELECT CONCAT(p.pname, p.fname, ' ', p.lname) AS pt_name, o.hn, v.age_y
               FROM ovst o
               LEFT OUTER JOIN vn_stat v ON v.vn = o.vn
               LEFT OUTER JOIN patient p ON p.hn = o.hn
              WHERE o.vn = @vn
              LIMIT 1"
        Dim rows = Await QueryAsync(sql,
            Function(r) New PatientHeader With {
                .Hn = StrOf(r, "hn"),
                .Name = StrOf(r, "pt_name"),
                .AgeYears = IntOf(r, "age_y")
            }, P("@vn", vn)).ConfigureAwait(False)
        Return rows.FirstOrDefault()
    End Function

    '──────────────────────── ค้นหาผู้ป่วยเอง (โหมด Manual) ────────────────────────

    ''' <summary>
    ''' ค้นด้วยชื่อ / ชื่อ-สกุล / HN / เลขบัตรประชาชน (ไม่จำกัดว่าต้องมารับบริการวันนี้)
    '''  - HN  : พิมพ์ไม่ครบหลักได้ โปรแกรมจะเติม 0 นำหน้าให้เองทุกความยาวที่เป็นไปได้
    '''  - CID : ต้องครบ 13 หลักจึงจะนำมาค้น
    ''' </summary>
    Public Async Function SearchPatientsAsync(keyword As String, maxRows As Integer) As Task(Of List(Of PatientSearchResult)) Implements IHosRepository.SearchPatientsAsync
        Dim q = If(keyword, "").Trim()
        If q = "" Then Return New List(Of PatientSearchResult)

        Dim digits = New String(q.Where(AddressOf Char.IsDigit).ToArray())
        Dim digitsOnly = digits.Length > 0 AndAlso digits.Length = q.Length

        Dim ps As New List(Of MySqlParameter)
        Dim conds As New List(Of String)

        ' HN — เทียบแบบเท่ากับ (ใช้ index ได้) โดยลองทุกความยาวที่เติม 0 นำหน้า
        If digits <> "" Then
            Dim names As New List(Of String)
            Dim candidates = HnCandidates(digits)
            For i = 0 To candidates.Count - 1
                Dim nm = "@hn" & i.ToString(Globalization.CultureInfo.InvariantCulture)
                names.Add(nm)
                ps.Add(P(nm, candidates(i)))
            Next
            conds.Add($"p.hn IN ({String.Join(", ", names)})")
        End If

        ' เลขบัตรประชาชน — ต้องครบ 13 หลัก
        If digits.Length = 13 Then
            conds.Add("p.cid = @cid")
            ps.Add(P("@cid", digits))
        End If

        ' ชื่อ / ชื่อ-สกุล (ข้ามเมื่อผู้ใช้พิมพ์เป็นตัวเลขล้วน จะได้ไม่ต้องสแกนทั้งตาราง)
        If Not digitsOnly Then
            conds.Add("(p.fname LIKE @like OR p.lname LIKE @like" &
                      " OR CONCAT(p.fname, ' ', p.lname) LIKE @like" &
                      " OR CONCAT(p.pname, p.fname, ' ', p.lname) LIKE @like)")
            ps.Add(P("@like", "%" & q & "%"))
        End If

        If conds.Count = 0 Then Return New List(Of PatientSearchResult)

        Dim sql =
            "SELECT p.hn, p.cid, p.birthday,
                    CONCAT(p.pname, p.fname, ' ', p.lname) AS pt_name,
                    TIMESTAMPDIFF(YEAR, p.birthday, CURDATE()) AS age_y,
                    (SELECT MAX(o.vstdate) FROM ovst o WHERE o.hn = p.hn) AS last_visit
               FROM patient p
              WHERE " & String.Join(" OR ", conds) & "
              ORDER BY last_visit DESC, p.fname, p.lname
              LIMIT " & Math.Max(1, Math.Min(500, maxRows)).ToString(Globalization.CultureInfo.InvariantCulture)

        Return Await QueryAsync(sql,
            Function(r) New PatientSearchResult With {
                .Hn = StrOf(r, "hn"),
                .Cid = StrOf(r, "cid"),
                .Name = StrOf(r, "pt_name"),
                .Birthday = DateOf(r, "birthday"),
                .AgeYears = IntOf(r, "age_y"),
                .LastVisitDate = DateOf(r, "last_visit")
            }, ps.ToArray()).ConfigureAwait(False)
    End Function

    ''' <summary>
    ''' HN ที่เป็นไปได้จากตัวเลขที่ผู้ใช้พิมพ์ — เช่น "100407" จะได้ 100407, 0100407, 00100407, 000100407, ...
    ''' (HOSxP แต่ละโรงพยาบาลใช้ความยาว HN ไม่เท่ากัน จึงลองทุกความยาวจนถึง 13 หลัก)
    ''' </summary>
    Friend Shared Function HnCandidates(digits As String) As List(Of String)
        Dim list As New List(Of String)
        If String.IsNullOrEmpty(digits) Then Return list
        Dim core = digits.TrimStart("0"c)
        If core = "" Then core = "0"
        list.Add(digits)
        For length = core.Length To 13
            Dim padded = core.PadLeft(length, "0"c)
            If Not list.Contains(padded) Then list.Add(padded)
        Next
        Return list
    End Function

    Public Async Function GetPatientByHnAsync(hn As String) As Task(Of PatientHeader) Implements IHosRepository.GetPatientByHnAsync
        Const sql As String =
            "SELECT p.hn, CONCAT(p.pname, p.fname, ' ', p.lname) AS pt_name,
                    TIMESTAMPDIFF(YEAR, p.birthday, CURDATE()) AS age_y
               FROM patient p
              WHERE p.hn = @hn
              LIMIT 1"
        Dim rows = Await QueryAsync(sql,
            Function(r) New PatientHeader With {
                .Hn = StrOf(r, "hn"),
                .Name = StrOf(r, "pt_name"),
                .AgeYears = IntOf(r, "age_y")
            }, P("@hn", hn)).ConfigureAwait(False)
        Return rows.FirstOrDefault()
    End Function

    Public Async Function GetLastVisitDateAsync(hn As String) As Task(Of Date?) Implements IHosRepository.GetLastVisitDateAsync
        Dim rows = Await QueryAsync("SELECT MAX(vstdate) AS last_visit FROM ovst WHERE hn = @hn",
                                    Function(r) DateOf(r, "last_visit"), P("@hn", hn)).ConfigureAwait(False)
        Return If(rows.Count > 0, rows(0), Nothing)
    End Function

    Public Function GetTodayVnAsync(hn As String) As Task(Of String) Implements IHosRepository.GetTodayVnAsync
        Return FirstStringAsync("SELECT vn FROM ovst WHERE hn = @hn AND vstdate = CURDATE() ORDER BY vsttime DESC LIMIT 1",
                                "vn", P("@hn", hn))
    End Function

    '──────────────────────── Medical care ────────────────────────

    ' classNcdClinic.getDataHtDmClinicCode
    Public Function GetClinicCodeAsync(sysName As String) As Task(Of String) Implements IHosRepository.GetClinicCodeAsync
        Return FirstStringAsync("SELECT sys_value AS code FROM sys_var WHERE sys_name = @name", "code", P("@name", sysName))
    End Function

    ' classNcdClinic.getDataHtDmCheckLabCompleteByHn
    Public Function GetScreeningTextAsync(hn As String) As Task(Of String) Implements IHosRepository.GetScreeningTextAsync
        Return FirstStringAsync("SELECT HtDmCheckLabComplete(@hn) AS dd", "dd", P("@hn", hn))
    End Function

    ' classNcdClinic.getDataEfgrByHn
    Public Function GetEgfrBelow60Async(hn As String) As Task(Of List(Of String)) Implements IHosRepository.GetEgfrBelow60Async
        Dim sql =
            "SELECT CONCAT(lo.lab_order_result, ' (', ThaiDateShort(lh.report_date), ')') AS eGFR
               FROM lab_order lo
               LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
               LEFT OUTER JOIN lab_items li ON li.lab_items_code = lo.lab_items_code
              WHERE " & CodeCond(MappingCatalog.LabEgfr, "lo.lab_items_code", "li.lab_items_name IN ('eGFR') AND li.lab_items_name IS NOT NULL") & "
                AND lh.hn = @hn
                AND lo.lab_order_result < 60
                AND lh.report_date BETWEEN DATE(DATE_SUB(NOW(), INTERVAL 1 YEAR)) AND DATE(NOW())
              ORDER BY report_date DESC
              LIMIT 3"
        Return QueryNonEmptyStringsAsync(sql, "eGFR", P("@hn", hn))
    End Function

    ' classNcdClinic.getDataFerritinByHn
    Public Function GetFerritinAsync(hn As String) As Task(Of List(Of String)) Implements IHosRepository.GetFerritinAsync
        Dim sql =
            "SELECT CONCAT(lo.lab_order_result, ' (', ThaiDateShort(lh.report_date), ')') AS ferritin
               FROM lab_order lo
               LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
               LEFT OUTER JOIN lab_items li ON li.lab_items_code = lo.lab_items_code
              WHERE " & CodeCond(MappingCatalog.LabFerritin, "lo.lab_items_code", "UPPER(li.lab_items_name) LIKE UPPER('%Ferritin%') AND li.lab_items_name IS NOT NULL") & "
                AND lh.hn = @hn
              ORDER BY report_date DESC, report_time DESC
              LIMIT 3"
        Return QueryNonEmptyStringsAsync(sql, "ferritin", P("@hn", hn))
    End Function

    Private Async Function QueryNonEmptyStringsAsync(sql As String, column As String, ParamArray ps As MySqlParameter()) As Task(Of List(Of String))
        Dim rows = Await QueryAsync(sql, Function(r) StrOf(r, column).Trim(), ps).ConfigureAwait(False)
        Return rows.Where(Function(s) s <> "").ToList()
    End Function

    ' classNcdClinic.getDataChkHdCaseByHn
    Public Async Function GetCaseHdAsync(hn As String) As Task(Of String) Implements IHosRepository.GetCaseHdAsync
        Dim sql =
            "SELECT IF((SELECT COUNT(i1.vstdate)
                          FROM opitemrece i1
                          LEFT OUTER JOIN nondrugitems n ON n.icode = i1.icode
                         WHERE " & CodeCond(MappingCatalog.NonDrugHd, "i1.icode", "n.`name` LIKE '%Hemodialysis%'") & "
                           AND i1.hn = @hn) >= 1, 'Case HD',
                    IF((SELECT COUNT(i2.vstdate)
                          FROM opitemrece i2
                          LEFT OUTER JOIN nondrugitems n ON n.icode = i2.icode
                         WHERE " & CodeCond(MappingCatalog.NonDrugCapd, "i2.icode", "n.`name` LIKE '%CAPD%'") & "
                           AND i2.hn = @hn) >= 1, 'Case CAPD', ' ')) AS case_hd"
        Return (Await FirstStringAsync(sql, "case_hd", P("@hn", hn)).ConfigureAwait(False)).Trim()
    End Function

    ' classNcdClinic.getDataChkDmDxGreenByHn
    Public Async Function HasDmDiagnosisAsync(hn As String) As Task(Of Boolean) Implements IHosRepository.HasDmDiagnosisAsync
        Dim sql =
            "SELECT 1 AS dm_dx FROM `ovstdiag`
              WHERE hn = @hn AND icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdDm, "^(E1[1234][123456789])") & "'
                AND vstdate BETWEEN DATE(DATE_SUB(NOW(), INTERVAL 1 YEAR)) AND DATE(NOW())
              ORDER BY vstdate DESC
              LIMIT 1"
        Return (Await FirstStringAsync(sql, "dm_dx", P("@hn", hn)).ConfigureAwait(False)) = "1"
    End Function

    ' classNcdClinic.getDataChkHtDxGreenByHn
    Public Async Function HasHtDiagnosisAsync(hn As String) As Task(Of Boolean) Implements IHosRepository.HasHtDiagnosisAsync
        Dim sql =
            "SELECT 1 AS ht_dx FROM `ovstdiag`
              WHERE hn = @hn AND icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdHt, "^I10") & "'
                AND vstdate BETWEEN DATE(DATE_SUB(NOW(), INTERVAL 1 YEAR)) AND DATE(NOW())
              ORDER BY vstdate DESC
              LIMIT 1"
        Return (Await FirstStringAsync(sql, "ht_dx", P("@hn", hn)).ConfigureAwait(False)) = "1"
    End Function

    ' classNcdClinic.getDataChkRegisterByClinicByHn
    Public Async Function IsClinicMemberAsync(hn As String, clinic As String) As Task(Of Boolean) Implements IHosRepository.IsClinicMemberAsync
        Dim rows = Await QueryAsync("SELECT clinic FROM clinicmember WHERE hn = @hn AND clinic = @clinic LIMIT 1",
                                    Function(r) Not IsNullOf(r, "clinic"), P("@hn", hn), P("@clinic", clinic)).ConfigureAwait(False)
        Return rows.Count > 0 AndAlso rows(0)
    End Function

    ''' <summary>
    ''' พอร์ตจาก frmMain.getChkDmQualify01ByHn … getChkDmQualify05ByHn
    ''' คืนค่าข้อความชุดเดิมทุกตัว (ดูหมายเหตุใน ClinicalRules.vb)
    ''' </summary>
    Public Async Function GetDmQualifyAsync(hn As String, index As Integer) As Task(Of String) Implements IHosRepository.GetDmQualifyAsync
        Dim sql As String
        Dim column = $"qualify_0{index}"
        Dim hitValue = $"dm_qualify_0{index}"
        Dim nullValue As String
        Dim noRowValue As String

        Select Case index
            Case 1  ' classNcdClinic.getDataChkDmQualify01ByHn
                sql = "SELECT 'in_qualify_01' AS qualify_01 FROM lab_head lh
                         LEFT OUTER JOIN `lab_order` lo ON lo.lab_order_number = lh.lab_order_number
                         LEFT OUTER JOIN lab_items li ON li.lab_items_code = lo.lab_items_code
                         LEFT OUTER JOIN patient pt ON pt.hn = lh.hn
                        WHERE 1
                          AND " & CodeCond(MappingCatalog.LabHbA1c, "lo.lab_items_code", "li.lab_items_name LIKE '%HbA1C%'") & "
                          AND lo.lab_order_result < 7
                          AND (lo.lab_order_result < 8 AND TIMESTAMPDIFF(YEAR, pt.birthday, NOW()) >= 75)
                          AND (lo.lab_order_result < 8 AND lh.hn IN (
                                SELECT DISTINCT hn FROM ovstdiag
                                 WHERE hn = lh.hn
                                   AND icd10 REGEXP '^(I2[012][0-9])|(I50)|(I6[0-9])|(N18[45])|(G4[01])'
                                   AND vstdate BETWEEN DATE(DATE_SUB(NOW(), INTERVAL 1 YEAR)) AND DATE(NOW())))
                          AND lh.hn IN (SELECT hn FROM `ovstdiag` WHERE 1
                                           AND hn = @hn
                                           AND icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdDm, "^(E1[1234][123456789])") & "'
                                           AND vstdate BETWEEN DATE(DATE_SUB(NOW(), INTERVAL 1 YEAR)) AND DATE(NOW())
                                         GROUP BY hn)
                        LIMIT 1"
                nullValue = "not_in_dm_qualify_01" : noRowValue = "not_in_qualify_01"
            Case 2  ' classNcdClinic.getDataChkHtDmQualify02ByHn
                sql = "SELECT IF(lo.lab_order_result <= 30.00, 'in_qualify_02', '') AS qualify_02, lo.lab_order_result
                         FROM lab_order lo
                         LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
                         LEFT OUTER JOIN lab_items li ON li.lab_items_code = lo.lab_items_code
                        WHERE " & CodeCond(MappingCatalog.LabEgfr, "lo.lab_items_code", "li.lab_items_name IN ('eGFR') AND li.lab_items_name IS NOT NULL") & "
                          AND lh.hn = @hn
                        ORDER BY report_date DESC, report_time DESC
                        LIMIT 1"
                nullValue = "not_in_dm_qualify_02" : noRowValue = "not_in_qualify_02"
            Case 3  ' classNcdClinic.getDataChkHtDmQualify03ByHn
                sql = "SELECT IF(icd10 <> NULL, 'in_qualify_03', '') AS qualify_03, icd10
                         FROM `ovstdiag`
                        WHERE 1
                          AND hn = @hn
                          AND icd10 REGEXP '^(I50[019])|(I48)|(N80[45])'
                          AND vstdate BETWEEN DATE(DATE_SUB(NOW(), INTERVAL 1 YEAR)) AND DATE(NOW())
                        ORDER BY vstdate DESC LIMIT 1"
                nullValue = "not_in_dm_qualify_03" : noRowValue = "not_in_dm_qualify_03"
            Case 4  ' classNcdClinic.getDataChkDmQualify04ByHn
                sql = "SELECT IF(i.icode, 'in_qualify_04', '') AS qualify_04, GROUP_CONCAT(d.name) AS d_name
                         FROM opitemrece i
                         LEFT OUTER JOIN drugitems d ON d.icode = i.icode
                        WHERE 1
                          AND i.hn = @hn
                          AND " & If(Map.IsMapped(MappingCatalog.DrugQualify04), CodeCond(MappingCatalog.DrugQualify04, "i.icode", ""), "d.icode IN (SELECT icode FROM drugitems
                                           WHERE UPPER(name) LIKE UPPER('%TELMISARTAN%')
                                              OR UPPER(name) LIKE UPPER('%Manidipine%')
                                              OR UPPER(name) LIKE UPPER('%ATORVASTATIN%')
                                              OR UPPER(name) LIKE UPPER('%CARVEDILOL%')
                                              OR UPPER(name) LIKE UPPER('%BISOPROLOL%')
                                              OR UPPER(name) LIKE UPPER('%Gliclazide%')
                                              OR UPPER(name) LIKE UPPER('%Vildagliptin%')
                                              OR UPPER(name) LIKE UPPER('%HUMULIN-70/30 100%')
                                              OR UPPER(name) LIKE UPPER('%HUMULIN-N 100%')
                                              OR UPPER(name) LIKE UPPER('%INSULIN GARGINE%')
                                              OR UPPER(name) LIKE UPPER('%dapagliflozin%'))") & "
                          AND vstdate BETWEEN DATE(DATE_SUB(NOW(), INTERVAL 1 YEAR)) AND DATE(NOW())"
                nullValue = "not_in_dm_qualify_04" : noRowValue = "not_in_dm_qualify_04"
            Case 5  ' classNcdClinic.getDataChkDmQualify05ByHn
                sql = "SELECT 'not_in_qualify_05' AS qualify_05"
                nullValue = "not_in_qualify_05" : noRowValue = "not_in_dm_qualify_05"
            Case Else
                Throw New ArgumentOutOfRangeException(NameOf(index))
        End Select

        Dim rows = Await QueryAsync(sql, Function(r) Not IsNullOf(r, column), P("@hn", hn)).ConfigureAwait(False)
        If rows.Count = 0 Then Return noRowValue
        Return If(rows(0), hitValue, nullValue)
    End Function

    ' frmMain.getChkHtQualify01ByHn + classNcdClinic.getDataChkHtQualify01ByHn (ตรวจค่า BP 2 ครั้ง: offset 0 และ 2 ตามโค้ดเดิม)
    Public Async Function GetHtQualify01Async(hn As String) As Task(Of String) Implements IHosRepository.GetHtQualify01Async
        Const sql As String =
            "SELECT IF(bps <= 140, IF(bpd <= 90, 1, 0), 0) AS qualify_01 FROM opdscreen
              WHERE 1 AND hn = @hn ORDER BY vn DESC LIMIT @offset, 1"
        Dim pass1 = Await QueryAsync(sql, Function(r) IntOf(r, "qualify_01").GetValueOrDefault(), P("@hn", hn), P("@offset", 0)).ConfigureAwait(False)
        Dim pass2 = Await QueryAsync(sql, Function(r) IntOf(r, "qualify_01").GetValueOrDefault(), P("@hn", hn), P("@offset", 2)).ConfigureAwait(False)
        Dim ok1 = pass1.Count > 0 AndAlso pass1(0) = 1
        Dim ok2 = pass2.Count > 0 AndAlso pass2(0) = 1
        Return If(ok1 AndAlso ok2, "ht_qualify_01", "not_in_ht_qualify_01")
    End Function

    ' classPatient.getDataNextOappDateByHn
    Public Function GetNextAppointmentsAsync(hn As String) As Task(Of List(Of String)) Implements IHosRepository.GetNextAppointmentsAsync
        Const sql As String =
            "SELECT CONCAT(SUBSTR(oa.nextdate, 9, 2) * 1, '/', SUBSTR(oa.nextdate, 6, 2) * 1, '/', LEFT(oa.nextdate, 4) + 543,
                           ' (', IFNULL(d.department, '-'), ')') AS next_date
               FROM oapp oa
               LEFT OUTER JOIN kskdepartment d ON d.depcode = oa.depcode
              WHERE oa.hn = @hn
                AND nextdate > DATE(NOW())
              ORDER BY nextdate"
        Return QueryNonEmptyStringsAsync(sql, "next_date", P("@hn", hn))
    End Function

    ''' <summary>
    ''' classNcdClinic.getDataCvdRiskByHn
    ''' แก้ไข: เงื่อนไข CASE เดิมเขียนแบบ "10 &lt;= score &lt; 20" ซึ่ง MySQL ตีความผิด (ทุกค่าที่ ≥10 กลายเป็น Yellow)
    ''' จึงเปลี่ยนเป็น "score &gt;= 10 AND score &lt; 20" ให้ตรงกับตารางสีบนหน้าจอ
    ''' </summary>
    Public Function GetCvdRiskAsync(hn As String) As Task(Of List(Of CvdRiskEntry)) Implements IHosRepository.GetCvdRiskAsync
        Const sql As String =
            "SELECT CASE
                        WHEN score < 10 THEN '1-Green'
                        WHEN score >= 10 AND score < 20 THEN '2-Yellow'
                        WHEN score >= 20 AND score < 30 THEN '3-Orange'
                        WHEN score >= 30 AND score < 40 THEN '4-Red'
                        WHEN score >= 40 THEN '5-Maroon'
                        ELSE 'Not Color'
                    END AS color,
                    z.*
               FROM (
                    SELECT ThaiCVRiskCal(a.age, a.sex, a.dm, a.smoking, a.bps, a.cholesterol, a.hdl, a.ldl, a.waist, a.height) AS score,
                           a.vstdate, a.bps,
                           CONCAT('Chol:', IFNULL(ROUND(a.cholesterol, 2), '-'), ' ', ' LDL:', IFNULL(ROUND(a.ldl, 2), '-'), ' ', 'HDL: ', IFNULL(ROUND(a.hdl, 2), '-')) AS lab,
                           IF(a.dm = 1, 'Y', 'N') AS ncd,
                           IF(a.smoking = 1, 'Y', 'N') AS smoke,
                           a.age
                      FROM (
                            SELECT v.vstdate,
                                   v.age_y AS age,
                                   IF(v.sex = 1, 1, 0) AS sex,
                                   IF(c.clinic = 'dm+', 1, 0) AS dm,
                                   IF(s.smoking_type_id IN (2, 3), 1, 0) AS smoking,
                                   s.bps,
                                   s.tc AS cholesterol,
                                   s.hdl,
                                   s.ldl,
                                   s.waist,
                                   s.height
                              FROM vn_stat AS v
                             INNER JOIN opdscreen AS s ON (v.vn = s.vn)
                             INNER JOIN clinic_visit AS c ON (v.vn = c.vn)
                             WHERE v.hn = @hn
                             GROUP BY v.vstdate, v.vn
                             ORDER BY v.vstdate DESC
                             LIMIT @limit
                           ) AS a
                    ) AS z
              WHERE lab NOT IN ('Chol:-  LDL:- HDL: -', 'Chol:0.00  LDL:0.00 HDL: 0.00')"
        Return QueryAsync(sql,
            Function(r) New CvdRiskEntry With {
                .VisitDate = DateOf(r, "vstdate"),
                .Score = DblOf(r, "score"),
                .Bps = DblOf(r, "bps"),
                .LabText = StrOf(r, "lab"),
                .IsDm = StrOf(r, "ncd") = "Y",
                .IsSmoker = StrOf(r, "smoke") = "Y",
                .Age = IntOf(r, "age")
            }, P("@hn", hn), P("@limit", 10))
    End Function

    '──────────────────────── LAB ────────────────────────

    ' classLab.getDataLastYear
    Public Function GetBuddhistYearsAsync() As Task(Of List(Of Integer)) Implements IHosRepository.GetBuddhistYearsAsync
        Const sql As String =
            "SELECT YEAR(vstdate) + 543 AS nyear
               FROM ovst
              WHERE vstdate IS NOT NULL
                AND vstdate > DATE_SUB(NOW(), INTERVAL @last - 1 YEAR)
              GROUP BY YEAR(vstdate)
              ORDER BY nyear ASC
              LIMIT @last"
        Return QueryAsync(sql, Function(r) IntOf(r, "nyear").GetValueOrDefault(), P("@last", 10))
    End Function

    ' classLab.getDataLabList
    Public Function GetLabItemNamesAsync(search As String, hn As String) As Task(Of List(Of String)) Implements IHosRepository.GetLabItemNamesAsync
        Dim sql = "SELECT li.lab_items_name
                     FROM `lab_items` li
                     LEFT OUTER JOIN lab_order lo ON lo.lab_items_code = li.lab_items_code
                     LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
                    WHERE 1
                      AND li.lab_items_group NOT IN ('04')"
        Dim ps As New List(Of MySqlParameter)
        If Not String.IsNullOrWhiteSpace(search) Then
            sql &= " AND UPPER(lab_items_name) LIKE UPPER(@search)"
            ps.Add(P("@search", "%" & search.Trim() & "%"))
        End If
        If Not String.IsNullOrWhiteSpace(hn) Then
            sql &= " AND lh.hn = @hn"
            ps.Add(P("@hn", hn))
        End If
        sql &= " GROUP BY li.lab_items_name ORDER BY li.lab_items_name"
        Return QueryNonEmptyStringsAsync(sql, "lab_items_name", ps.ToArray())
    End Function

    ''' <summary>
    ''' ใหม่ (หน้าผล LAB แบบรายการด้านซ้าย): LAB ทุกรายการที่ผู้ป่วยเคยตรวจ ใช้ชื่อ lab_items_name_ref
    ''' ตัวเดียวกับที่ GetLabResultsAsync ค้น · ผลล่าสุดเอาจาก GROUP_CONCAT เรียงวันที่ใหม่สุดก่อนแล้วตัดตัวแรก
    ''' </summary>
    Public Function GetPatientLabSummaryAsync(hn As String) As Task(Of List(Of LabSummaryItem)) Implements IHosRepository.GetPatientLabSummaryAsync
        Const sql As String =
            "SELECT lo.lab_items_name_ref AS lab_name,
                    COUNT(*) AS n,
                    MAX(lh.report_date) AS last_date,
                    SUBSTRING_INDEX(GROUP_CONCAT(NULLIF(TRIM(lo.lab_order_result), '')
                                    ORDER BY lh.report_date DESC, lo.lab_order_number DESC SEPARATOR '|~|'), '|~|', 1) AS last_result
               FROM lab_order lo
               INNER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
               LEFT OUTER JOIN lab_items li ON li.lab_items_code = lo.lab_items_code
              WHERE lh.hn = @hn
                AND IFNULL(li.lab_items_group, '') NOT IN ('04')
                AND IFNULL(lo.lab_items_name_ref, '') <> ''
              GROUP BY lo.lab_items_name_ref
              ORDER BY last_date DESC, lab_name"
        Return QueryAsync(sql,
            Function(r) New LabSummaryItem With {
                .Name = StrOf(r, "lab_name"),
                .Count = If(IntOf(r, "n"), 0),
                .LastDate = DateOf(r, "last_date"),
                .LastResult = StrOf(r, "last_result")
            }, P("@hn", hn))
    End Function

    ' classLab.getDataLabByHnByLabName → ย้ายไป MySqlHosRepository.Gateway.vb (ธงจาก LAB Gateway ต่อแยกเครื่องได้)

    ' classLab.getDataChartLabByHnByLabName
    Public Function GetLabChartAsync(hn As String, yearFrom As Integer, yearTo As Integer, labName As String) As Task(Of List(Of LabPoint)) Implements IHosRepository.GetLabChartAsync
        Const sql As String =
            "SELECT lo.lab_items_name_ref AS lab_name, lh.report_date, lo.lab_order_result
               FROM lab_order lo
               LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
              WHERE 1
                AND lh.hn = @hn
                AND YEAR(receive_date) + 543 BETWEEN @y1 AND @y2
                AND UPPER(lo.lab_items_name_ref) = UPPER(@lab)
              ORDER BY lo.lab_order_number DESC
              LIMIT 20"
        Return QueryAsync(Of LabPoint)(sql, AddressOf MapLabPoint, P("@hn", hn), P("@y1", yearFrom), P("@y2", yearTo), P("@lab", labName))
    End Function

    ''' <summary>ใหม่: ใช้กับหน้า LAB Crosstab (ของเดิมยังทำไม่เสร็จ)</summary>
    Public Function GetLabHistoryAsync(hn As String, labNames As IList(Of String)) As Task(Of List(Of LabPoint)) Implements IHosRepository.GetLabHistoryAsync
        If labNames Is Nothing OrElse labNames.Count = 0 Then Return Task.FromResult(New List(Of LabPoint))
        Dim ps As New List(Of MySqlParameter) From {P("@hn", hn)}
        Dim names As New List(Of String)
        For i = 0 To labNames.Count - 1
            names.Add($"UPPER(@lab{i})")
            ps.Add(P($"@lab{i}", labNames(i)))
        Next
        Dim sql = "SELECT lo.lab_items_name_ref AS lab_name, lh.report_date, lo.lab_order_result
                     FROM lab_order lo
                     LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
                    WHERE lh.hn = @hn
                      AND UPPER(lo.lab_items_name_ref) IN (" & String.Join(", ", names) & ")
                    ORDER BY lh.report_date DESC, lo.lab_order_number DESC
                    LIMIT 3000"
        Return QueryAsync(Of LabPoint)(sql, AddressOf MapLabPoint, ps.ToArray())
    End Function

    '──────────────────────── LAB Template Hemodialysis ────────────────────────
    ' เทียบเท่าหน้า QHis2  emr_html/fcontent_lab_hd.php
    '   - ไม่เลือกช่วงวันที่ : แสดงผลตรวจล่าสุด N วันย้อนหลัง (ค่าเริ่มต้น 10)
    '   - เลือกช่วงวันที่    : แสดงผลตรวจล่าสุด N วันย้อนหลังจากวันสุดท้ายที่เลือก

    Private Shared Function LabNameFilter(labNames As IList(Of String), ps As List(Of MySqlParameter)) As String
        Dim names As New List(Of String)
        For i = 0 To labNames.Count - 1
            names.Add($"UPPER(@lab{i.ToString(Globalization.CultureInfo.InvariantCulture)})")
            ps.Add(P($"@lab{i.ToString(Globalization.CultureInfo.InvariantCulture)}", labNames(i)))
        Next
        Return "UPPER(lo.lab_items_name_ref) IN (" & String.Join(", ", names) & ")"
    End Function

    ''' <summary>วันที่รายงานล่าสุด (มากสุด maxDates วัน) ที่มีผลของรายการในเทมเพลต</summary>
    Public Async Function GetLabTemplateDatesAsync(hn As String, labNames As IList(Of String),
                                                   fromDate As Date?, toDate As Date?,
                                                   maxDates As Integer) As Task(Of List(Of Date)) Implements IHosRepository.GetLabTemplateDatesAsync
        If labNames Is Nothing OrElse labNames.Count = 0 Then Return New List(Of Date)
        Dim ps As New List(Of MySqlParameter) From {P("@hn", hn)}
        Dim filter = LabNameFilter(labNames, ps)

        Dim range = ""
        If fromDate.HasValue Then
            range &= " AND lh.report_date >= @from"
            ps.Add(P("@from", fromDate.Value.Date))
        End If
        If toDate.HasValue Then
            range &= " AND lh.report_date <= @to"
            ps.Add(P("@to", toDate.Value.Date))
        End If

        Dim sql = "SELECT DISTINCT lh.report_date AS d
                     FROM lab_order lo
                     LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
                    WHERE lh.hn = @hn
                      AND lh.report_date IS NOT NULL
                      AND " & filter & range & "
                    ORDER BY d DESC
                    LIMIT " & Math.Max(1, Math.Min(60, maxDates)).ToString(Globalization.CultureInfo.InvariantCulture)

        Dim rows = Await QueryAsync(sql, Function(r) DateOf(r, "d"), ps.ToArray()).ConfigureAwait(False)
        Return rows.Where(Function(d) d.HasValue).Select(Function(d) d.Value.Date).Distinct().OrderBy(Function(d) d).ToList()
    End Function

    ''' <summary>ผลตรวจของรายการในเทมเพลต ภายในช่วงวันที่ที่ระบุ</summary>
    Public Function GetLabTemplateResultsAsync(hn As String, labNames As IList(Of String),
                                               fromDate As Date, toDate As Date) As Task(Of List(Of LabPoint)) Implements IHosRepository.GetLabTemplateResultsAsync
        If labNames Is Nothing OrElse labNames.Count = 0 Then Return Task.FromResult(New List(Of LabPoint))
        Dim ps As New List(Of MySqlParameter) From {P("@hn", hn), P("@from", fromDate.Date), P("@to", toDate.Date)}
        Dim filter = LabNameFilter(labNames, ps)

        Dim sql = "SELECT lo.lab_items_name_ref AS lab_name, lh.report_date, lo.lab_order_result
                     FROM lab_order lo
                     LEFT OUTER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number
                    WHERE lh.hn = @hn
                      AND lh.report_date BETWEEN @from AND @to
                      AND " & filter & "
                    ORDER BY lh.report_date, lo.lab_order_number
                    LIMIT 5000"
        Return QueryAsync(Of LabPoint)(sql, AddressOf MapLabPoint, ps.ToArray())
    End Function

    Private Shared Function MapLabPoint(r As IDataRecord) As LabPoint
        Return New LabPoint With {
            .LabName = StrOf(r, "lab_name"),
            .ReportDate = DateOf(r, "report_date"),
            .ResultText = StrOf(r, "lab_order_result")
        }
    End Function

    '──────────────────────── HD/CAPD Care ────────────────────────
    ' ข้อมูลกลุ่ม A ทั้งหมดมาจากตารางมาตรฐานของ HOSxP ไม่ต้องสร้างตารางเพิ่ม
    '   - รอบล้างไต : opitemrece + nondrugitems (รายการค่าบริการ — วิธีเดียวกับ getCaseHd เดิม)
    '   - น้ำหนัก/ความดัน : ovst + opdscreen
    '   - ยา : opitemrece + drugitems

    ''' <summary>เงื่อนไข LIKE ของชื่อรายการ (คืน "" ถ้าไม่มีคำค้น)</summary>
    Private Shared Function LikeAnyFilter(column As String, keywords As IList(Of String),
                                          prefix As String, ps As List(Of MySqlParameter)) As String
        If keywords Is Nothing OrElse keywords.Count = 0 Then Return ""
        Dim parts As New List(Of String)
        For i = 0 To keywords.Count - 1
            Dim name = $"@{prefix}{i.ToString(Globalization.CultureInfo.InvariantCulture)}"
            parts.Add($"{column} LIKE {name}")
            ps.Add(P(name, "%" & keywords(i) & "%"))
        Next
        Return "(" & String.Join(" OR ", parts) & ")"
    End Function

    Public Async Function GetDialysisSessionsAsync(hn As String, fromDate As Date,
                                                   hdKeywords As IList(Of String), pdKeywords As IList(Of String)) _
                                                   As Task(Of List(Of DialysisSession)) Implements IHosRepository.GetDialysisSessionsAsync
        Dim ps As New List(Of MySqlParameter) From {P("@hn", hn), P("@from", fromDate.Date)}
        ' จับคู่รหัสค่าบริการไว้ (หน้า "จับคู่รหัส") = ใช้รหัสแทนคำค้นในชื่อ
        Dim hd = If(Map.IsMapped(MappingCatalog.NonDrugHd), CodeCond(MappingCatalog.NonDrugHd, "i.icode", ""), LikeAnyFilter("n.`name`", hdKeywords, "hd", ps))
        Dim pd = If(Map.IsMapped(MappingCatalog.NonDrugCapd), CodeCond(MappingCatalog.NonDrugCapd, "i.icode", ""), LikeAnyFilter("n.`name`", pdKeywords, "pd", ps))
        Dim both = String.Join(" OR ", {hd, pd}.Where(Function(s) s <> ""))
        If both = "" Then Return New List(Of DialysisSession)

        Dim sql = "SELECT i.vstdate AS d, i.icode, n.`name` AS item_name
                     FROM opitemrece i
                     INNER JOIN nondrugitems n ON n.icode = i.icode
                    WHERE i.hn = @hn AND i.vstdate >= @from AND (" & both & ")
                    GROUP BY i.vstdate, i.icode, n.`name`
                    ORDER BY i.vstdate DESC
                    LIMIT 500"

        Dim hdList = If(hdKeywords, CType(New List(Of String)(), IList(Of String)))
        Dim pdList = If(pdKeywords, CType(New List(Of String)(), IList(Of String)))
        Dim rows = Await QueryAsync(Of DialysisSession)(sql,
            Function(r)
                Dim name = StrOf(r, "item_name")
                Dim icode = StrOf(r, "icode")
                Dim modality As DialysisModality
                If Map.Contains(MappingCatalog.NonDrugCapd, icode) Then
                    modality = DialysisModality.Pd
                ElseIf Map.Contains(MappingCatalog.NonDrugHd, icode) Then
                    modality = DialysisModality.Hd
                Else
                    modality = ClassifyModality(name, hdList, pdList)
                End If
                Return New DialysisSession With {
                    .SessionDate = If(DateOf(r, "d"), Date.MinValue),
                    .ItemName = name,
                    .Modality = modality}
            End Function, ps.ToArray()).ConfigureAwait(False)
        Return rows.Where(Function(s) s.SessionDate > Date.MinValue).ToList()
    End Function

    ''' <summary>ชื่อรายการนี้เป็น HD หรือ PD (ตรวจ PD ก่อน เพราะบางที่ชื่อรายการ CAPD มีคำว่า dialysis ปนอยู่)</summary>
    Friend Shared Function ClassifyModality(itemName As String, hdKeywords As IList(Of String),
                                            pdKeywords As IList(Of String)) As DialysisModality
        Dim name = If(itemName, "")
        If pdKeywords IsNot Nothing Then
            For Each k In pdKeywords
                If name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0 Then Return DialysisModality.Pd
            Next
        End If
        If hdKeywords IsNot Nothing Then
            For Each k In hdKeywords
                If name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0 Then Return DialysisModality.Hd
            Next
        End If
        Return DialysisModality.Unknown
    End Function

    Public Function GetVitalHistoryAsync(hn As String, fromDate As Date, maxRows As Integer) _
                                         As Task(Of List(Of VitalPoint)) Implements IHosRepository.GetVitalHistoryAsync
        Dim limit = Math.Max(1, Math.Min(500, maxRows))
        Dim sql = "SELECT v.vstdate AS d, s.bw, s.bps, s.bpd, s.pulse
                     FROM ovst v
                     INNER JOIN opdscreen s ON s.vn = v.vn
                    WHERE v.hn = @hn AND v.vstdate >= @from
                      AND (s.bw > 0 OR s.bps > 0)
                    ORDER BY v.vstdate DESC
                    LIMIT " & limit.ToString(Globalization.CultureInfo.InvariantCulture)
        Return QueryAsync(Of VitalPoint)(sql,
            Function(r) New VitalPoint With {
                .VisitDate = If(DateOf(r, "d"), Date.MinValue),
                .BodyWeight = Positive(DblOf(r, "bw")),
                .Systolic = Positive(DblOf(r, "bps")),
                .Diastolic = Positive(DblOf(r, "bpd")),
                .Pulse = Positive(DblOf(r, "pulse"))},
            P("@hn", hn), P("@from", fromDate.Date))
    End Function

    ''' <summary>HOSxP เก็บค่าที่ไม่ได้วัดเป็น 0 — ถือว่าไม่มีค่า</summary>
    Private Shared Function Positive(value As Double?) As Double?
        If Not value.HasValue OrElse value.Value <= 0 Then Return Nothing
        Return value
    End Function

    Public Function GetDialysisDrugsAsync(hn As String, fromDate As Date, keywords As IList(Of String)) _
                                          As Task(Of List(Of DrugUsage)) Implements IHosRepository.GetDialysisDrugsAsync
        If keywords Is Nothing OrElse keywords.Count = 0 Then Return Task.FromResult(New List(Of DrugUsage))
        Dim ps As New List(Of MySqlParameter) From {P("@hn", hn), P("@from", fromDate.Date)}
        Dim filter = LikeAnyFilter("d.`name`", keywords, "dg", ps)

        Dim sql = "SELECT d.`name` AS drug_name, MAX(i.vstdate) AS last_date, COUNT(DISTINCT i.vstdate) AS times
                     FROM opitemrece i
                     INNER JOIN drugitems d ON d.icode = i.icode
                    WHERE i.hn = @hn AND i.vstdate >= @from AND " & filter & "
                    GROUP BY d.`name`
                    ORDER BY last_date DESC
                    LIMIT 60"
        Return QueryAsync(Of DrugUsage)(sql,
            Function(r) New DrugUsage With {
                .DrugName = StrOf(r, "drug_name"),
                .LastDate = DateOf(r, "last_date"),
                .Times = If(IntOf(r, "times"), 0)},
            ps.ToArray())
    End Function

    '──────────────────────── ตรวจโครงสร้างฐานข้อมูล ────────────────────────
    ' อ่านจาก information_schema ของ MySQL/MariaDB ไม่แตะข้อมูลคนไข้
    ' ใช้ DATABASE() แทนชื่อฐานที่ตั้งไว้ เผื่อ connection string ถูกเปลี่ยนระหว่างทาง

    Private Async Function NameSetAsync(sql As String, column As String, ParamArray ps As MySqlParameter()) As Task(Of HashSet(Of String))
        Dim rows = Await QueryAsync(sql, Function(r) StrOf(r, column), ps).ConfigureAwait(False)
        Return New HashSet(Of String)(rows.Select(Function(s) s.Trim().ToLowerInvariant()), StringComparer.Ordinal)
    End Function

    Public Function GetTableNamesAsync() As Task(Of HashSet(Of String)) Implements IHosRepository.GetTableNamesAsync
        Return NameSetAsync("SELECT table_name AS n FROM information_schema.tables WHERE table_schema = DATABASE()", "n")
    End Function

    Public Function GetColumnNamesAsync(table As String) As Task(Of HashSet(Of String)) Implements IHosRepository.GetColumnNamesAsync
        Return NameSetAsync(
            "SELECT column_name AS n FROM information_schema.columns
              WHERE table_schema = DATABASE() AND table_name = @t", "n", P("@t", table))
    End Function

    Public Function GetRoutineNamesAsync() As Task(Of HashSet(Of String)) Implements IHosRepository.GetRoutineNamesAsync
        Return NameSetAsync("SELECT routine_name AS n FROM information_schema.routines WHERE routine_schema = DATABASE()", "n")
    End Function

    Public Function GetSchemaNamesAsync() As Task(Of HashSet(Of String)) Implements IHosRepository.GetSchemaNamesAsync
        Return NameSetAsync("SELECT schema_name AS n FROM information_schema.schemata", "n")
    End Function

    Public Async Function ExecuteSchemaDdlAsync(sql As String) As Task Implements IHosRepository.ExecuteSchemaDdlAsync
        Await ExecuteAsync(sql).ConfigureAwait(False)
    End Function

    '──────────────────────── app_storage ────────────────────────

    ' classLogin.sqlSelectDefaultSetting — คืนค่า Nothing ถ้าไม่พบ
    Public Async Function GetStorageValueAsync(computerName As String, section As String, key As String) As Task(Of String) Implements IHosRepository.GetStorageValueAsync
        Const sql As String =
            "SELECT storage_value FROM `app_storage`
              WHERE computer_name = UPPER(@computer) AND storage_section = @section AND storage_key = @key
              LIMIT 1"
        Dim rows = Await QueryAsync(sql, Function(r) StrOf(r, "storage_value"), P("@computer", computerName), P("@section", section), P("@key", key)).ConfigureAwait(False)
        Return rows.FirstOrDefault()
    End Function

    ' stdFunction.updateAppStorage (+ classLogin.sqlchk/sqlUpdate/sqlInsertDefaultSetting)
    Public Async Function SaveStorageValueAsync(computerName As String, section As String, key As String, value As String) As Task(Of Boolean) Implements IHosRepository.SaveStorageValueAsync
        Dim ids = Await QueryAsync(
            "SELECT app_storage_id AS id FROM `app_storage`
              WHERE computer_name = @computer AND storage_section = @section AND storage_key = @key",
            Function(r) StrOf(r, "id"), P("@computer", computerName), P("@section", section), P("@key", key)).ConfigureAwait(False)

        Dim affected As Integer
        If ids.Count > 0 AndAlso ids(0) <> "" Then
            affected = Await ExecuteAsync(
                "UPDATE `app_storage`
                    SET computer_name = @computer, storage_section = @section, storage_key = @key, storage_value = @value
                  WHERE app_storage_id = @id",
                P("@computer", computerName), P("@section", section), P("@key", key), P("@value", value), P("@id", ids(0))).ConfigureAwait(False)
        Else
            affected = Await ExecuteAsync(
                "INSERT INTO app_storage (app_storage_id, computer_name, storage_section, storage_key, storage_value)
                 VALUES (get_serialnumber('app_storage_id'), @computer, @section, @key, @value)",
                P("@computer", computerName), P("@section", section), P("@key", key), P("@value", value)).ConfigureAwait(False)
        End If
        Return affected > 0
    End Function

    '──────────────────────── คัดกรองโรคจากการทำงาน ────────────────────────

    ' classOccupational.getDataLockVnShowOccupationalByComputer
    Public Async Function GetOccupationalTargetAsync(computerName As String) As Task(Of OccupationalTarget) Implements IHosRepository.GetOccupationalTargetAsync
        Const sql As String =
            "SELECT dop.show_screen, ou.kskloginname AS staff, vn.hn, vl.vn
               FROM `vn_lock` vl
               LEFT OUTER JOIN onlineuser ou ON ou.servername = vl.lock_computer
               LEFT OUTER JOIN kskdepartment d ON d.department = ou.department
               LEFT OUTER JOIN depcode_occupational dop ON dop.depcode = d.depcode
               LEFT OUTER JOIN vn_stat vn ON vn.vn = vl.vn
              WHERE 1 = 1
                AND dop.show_screen = 'Y'
                AND vn.age_y BETWEEN '15' AND '59'
                AND vl.lock_computer = @computer
              LIMIT 1"
        Dim rows = Await QueryAsync(sql,
            Function(r) New OccupationalTarget With {
                .Hn = StrOf(r, "hn"),
                .Vn = StrOf(r, "vn"),
                .Staff = StrOf(r, "staff")
            }, P("@computer", computerName)).ConfigureAwait(False)
        Return rows.FirstOrDefault()
    End Function

    ' classOccupational.getDataOccupationalByVn
    Public Async Function HasOccupationalScreeningAsync(vn As String) As Task(Of Boolean) Implements IHosRepository.HasOccupationalScreeningAsync
        Dim rows = Await QueryAsync("SELECT vn FROM `opdscreen_occupational` WHERE vn = @vn LIMIT 1",
                                    Function(r) StrOf(r, "vn"), P("@vn", vn)).ConfigureAwait(False)
        Return rows.Count > 0
    End Function

    '──────────────────────── LAB โรค NCD ────────────────────────

    ''' <summary>
    ''' ชื่อ LAB ที่หน้า LAB โรค NCD ใช้ (REGEXP กับ lab_items_name_ref) — รวมเป็นเงื่อนไขเดียว แล้วแยกเป็นรายการในหน้าจอ
    ''' Creatinine ใช้รหัส 1808 เหมือน HpiPatient (ชื่อ "Creatinine" ชนกับ Urine creatinine / Creatinine clearance)
    ''' </summary>
    Private Const NcdLabPattern As String =
        "FBS|Fasting|Blood sugar|Glucose|HbA1C|Glyco|malb|Micro ?alb|UACR|Cholesterol|LDL|HDL|Triglyceride|^TG$|eGFR|Creatinine|Potassium|^K$"

    Public Async Function GetNcdLabsAsync(hn As String) As Task(Of NcdLabData) Implements IHosRepository.GetNcdLabsAsync
        Dim data As New NcdLabData()
        ' LAB ที่จับคู่รหัสไว้ (หน้า "จับคู่รหัส") ดึงด้วยรหัสเพิ่มจากชื่อ — หน้าจอแยกรายการด้วยรหัสที่จับคู่
        Dim mappedCodes = MappingCatalog.NcdLabKeys.SelectMany(Function(k) Map.Codes(k)).Distinct().ToArray()
        Dim byCode = "lo.lab_items_code = '1808'" & If(mappedCodes.Length > 0, " OR lo.lab_items_code IN (" & CodeMap.SqlList(mappedCodes) & ")", "")
        ' ผลที่รายงานแล้ว 5 ปีย้อนหลัง เรียงแบบ HpiPatient: วันที่รายงาน > เวลารายงาน > เลขใบสั่ง (ใหม่สุดก่อน)
        data.Results = Await QueryAsync(
            "SELECT lo.lab_items_name_ref, lo.lab_items_code, lo.lab_order_result, lo.lab_items_normal_value_ref, lh.report_date
               FROM lab_head lh
               INNER JOIN lab_order lo ON lo.lab_order_number = lh.lab_order_number
              WHERE lh.hn = @hn
                AND lh.report_date IS NOT NULL
                AND lh.report_date >= CURDATE() - INTERVAL 5 YEAR
                AND lo.lab_order_result IS NOT NULL AND lo.lab_order_result <> ''
                AND (" & byCode & " OR lo.lab_items_name_ref REGEXP @re)
              ORDER BY lh.report_date DESC, lh.report_time DESC, lh.lab_order_number DESC
              LIMIT 1500",
            Function(r) New NcdLabResult With {
                .LabName = StrOf(r, "lab_items_name_ref"),
                .LabCode = StrOf(r, "lab_items_code"),
                .ResultText = StrOf(r, "lab_order_result"),
                .NormalValue = StrOf(r, "lab_items_normal_value_ref"),
                .ReportDate = DateOf(r, "report_date").GetValueOrDefault()
            }, P("@hn", hn), P("@re", NcdLabPattern)).ConfigureAwait(False)

        Try
            Dim cvd = Await QueryAsync(
                "SELECT percent_full_score, vstdate FROM cvd_risk_scph
                  WHERE hn = @hn AND vstdate BETWEEN CURDATE() - INTERVAL 1 YEAR AND CURDATE()
                  ORDER BY vstdate DESC LIMIT 1",
                Function(r) Tuple.Create(DblOf(r, "percent_full_score"), DateOf(r, "vstdate")), P("@hn", hn)).ConfigureAwait(False)
            If cvd.Count > 0 Then
                data.CvdPercent = cvd(0).Item1
                data.CvdDate = cvd(0).Item2
            End If
        Catch ex As Exception
            data.CvdError = ShortError(ex)
        End Try
        Return data
    End Function

    '──────────────────────── ที่ต้องคัดกรองในปี ────────────────────────
    ' ย้ายมาจาก SYS_VN_PRE_SCRIPT ของ HOSxP (สคริปต์ที่เด้ง showmessage ตอนเลือก VN)
    ' แต่ละเรื่องตรวจแยกกัน — ฐานข้อมูลไหนไม่มีฟังก์ชันใด เรื่องนั้นขึ้น "ตรวจไม่ได้" เรื่องอื่นยังแสดงตามปกติ
    ' ต่างจากสคริปต์เดิม: ไม่กรองตามแผนกที่ล็อกอิน (หน้านี้เปิดดูเองจึงแสดงทุกเรื่อง)

    Public Async Function GetYearScreeningAsync(hn As String, hosUser As String, enabled As Func(Of String, Boolean)) As Task(Of YearScreening) Implements IHosRepository.GetYearScreeningAsync
        Dim result As New YearScreening()
        ' ปีงบจากฐานข้อมูล ถามพร้อมกับเรื่องอื่น — ไม่ได้ / ช้า = คำนวณเอง
        Dim fyTask = TryQueryFirstAsync("SELECT YearBudgetString(CURDATE()) AS y", Function(r) StrOf(r, "y"))

        ' ตรวจทุกเรื่องพร้อมกัน (เดิมทีละเรื่อง ~30 คำสั่งต่อกัน) และแต่ละเรื่องรอไม่เกิน ScreeningTimeoutSeconds
        ' เรื่องที่ช้าเกินขึ้น "ตรวจไม่ได้ — ฐานข้อมูลตอบช้า" เรื่องอื่นแสดงตามปกติ ไม่ต้องรอกันทั้งหน้า
        ' เรื่องที่ปิดไว้ในหน้าตั้งค่า (การแจ้งเตือน) ไม่ต้องตรวจเลย
        Dim all As New List(Of Tuple(Of String, String, Func(Of Task(Of ScreeningCheck)))) From {
            Tuple.Create("dmrem", "ส่งลงทะเบียน DM Remission", CType(Function() CheckDmRemissionAsync(hn), Func(Of Task(Of ScreeningCheck)))),
            Tuple.Create("dmht", "คลินิกเบาหวาน / ความดัน — ตรวจประจำปี", CType(Function() CheckDmHtAsync(hn), Func(Of Task(Of ScreeningCheck)))),
            Tuple.Create("cxr", "คัดกรอง Chest X-Ray", CType(Function() CheckChestXrayAsync(hn), Func(Of Task(Of ScreeningCheck)))),
            Tuple.Create("hbv", "ไวรัสตับอักเสบบี (HBV) — ตรวจ HBsAg", CType(Function() CheckHbvAsync(hn), Func(Of Task(Of ScreeningCheck)))),
            Tuple.Create("hcv", "ไวรัสตับอักเสบซี (HCV) — ตรวจ Anti-HCV", CType(Function() CheckHcvAsync(hn), Func(Of Task(Of ScreeningCheck)))),
            Tuple.Create("clozapine", "ยา Clozapine — ตรวจ CBC ในรอบปี", CType(Function() CheckClozapineCbcAsync(hn), Func(Of Task(Of ScreeningCheck)))),
            Tuple.Create("hbtyping", "Hb Typing", CType(Function() CheckHbTypingAsync(hn), Func(Of Task(Of ScreeningCheck)))),
            Tuple.Create("psych", "คลินิกจิตเวช — ประเมินการทำร้ายตนเอง", CType(Function() CheckHurtYourselfAsync(hn, hosUser), Func(Of Task(Of ScreeningCheck))))}
        Dim wanted = all.Where(Function(x) enabled Is Nothing OrElse enabled(x.Item1)).ToList()
        Dim checks = Await Task.WhenAll(wanted.Select(Function(x) TimedCheckAsync(x.Item1, x.Item2, x.Item3))).ConfigureAwait(False)
        result.Checks.AddRange(checks)

        If fyTask.IsCompleted AndAlso fyTask.Result.Item1 IsNot Nothing Then result.FiscalYear = fyTask.Result.Item1.Trim()
        If result.FiscalYear = "" Then
            Dim t = Date.Today
            result.FiscalYear = (If(t.Month >= 10, t.Year + 1, t.Year) + 543).ToString(Globalization.CultureInfo.InvariantCulture)
        End If
        Return result
    End Function

    ''' <summary>รอผลแต่ละเรื่องได้นานสุดเท่านี้ (คำสั่งที่ค้างอยู่ปล่อยให้หมดเวลาเองเบื้องหลัง)</summary>
    Private Const ScreeningTimeoutSeconds As Integer = 20

    Private Shared Async Function TimedCheckAsync(key As String, title As String, run As Func(Of Task(Of ScreeningCheck))) As Task(Of ScreeningCheck)
        Dim sw = Diagnostics.Stopwatch.StartNew()
        Dim work = Task.Run(run)
        Dim done = Await Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(ScreeningTimeoutSeconds))).ConfigureAwait(False)
        Dim c As ScreeningCheck
        If done Is work Then
            Try
                c = Await work.ConfigureAwait(False)
            Catch ex As Exception
                c = Unavailable(New ScreeningCheck With {.Key = key, .Title = title}, ex)
            End Try
        Else
            c = New ScreeningCheck With {
                .Key = key, .Title = title, .Status = ScreeningStatus.Unavailable,
                .Detail = $"ตรวจไม่ได้ — ฐานข้อมูลตอบช้าเกิน {ScreeningTimeoutSeconds} วินาที กด ""ตรวจใหม่"" เพื่อลองอีกครั้ง"}
        End If
        c.ElapsedSeconds = sw.Elapsed.TotalSeconds
        Return c
    End Function

    Private Shared Function Unavailable(c As ScreeningCheck, ex As Exception) As ScreeningCheck
        c.Status = ScreeningStatus.Unavailable
        Dim msg = If(ex.InnerException IsNot Nothing, ex.InnerException.Message, ex.Message)
        c.Detail = "ตรวจไม่ได้ — " & msg
        Return c
    End Function

    ''' <summary>คลินิก HT/DM (011, 012): ตา ไต เท้า และ LAB ประจำปี จาก HtDmCheckLabComplete</summary>
    Private Async Function CheckDmHtAsync(hn As String) As Task(Of ScreeningCheck)
        Dim c As New ScreeningCheck With {
            .Key = "dmht", .Title = "คลินิกเบาหวาน / ความดัน — ตรวจประจำปี",
            .Rule = "สมาชิกคลินิก " & String.Join(", ", ClinicCodes(MappingCatalog.ClinicDm, "011", MappingCatalog.ClinicHt, "012")) &
                    " · ตรวจตา ไต เท้า และ LAB ประจำปีงบ (HtDmCheckLabComplete)"}
        Try
            Dim clinics = CodeMap.SqlList(ClinicCodes(MappingCatalog.ClinicDm, "011", MappingCatalog.ClinicHt, "012"))
            Dim n = Await FirstStringAsync("SELECT COUNT(clinic) AS n FROM clinicmember WHERE clinic IN (" & clinics & ") AND hn = @hn",
                                           "n", P("@hn", hn)).ConfigureAwait(False)
            If n = "" OrElse n = "0" Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = "ไม่ได้ลงทะเบียนคลินิกเบาหวาน / ความดัน"
                Return c
            End If
            Dim text = (Await FirstStringAsync("SELECT HtDmCheckLabComplete(@hn) AS dd", "dd", P("@hn", hn)).ConfigureAwait(False)).Trim()
            If text = "" Then
                c.Status = ScreeningStatus.Done
                c.Detail = "ตรวจครบแล้วในปีงบนี้"
            Else
                c.Status = ScreeningStatus.Due
                c.Items = ParseDmHtText(text)
                c.Detail = If(c.Items.Count = 0, text, "")
            End If
        Catch ex As Exception
            Return Unavailable(c, ex)
        End Try
        Return c
    End Function

    ''' <summary>
    ''' แปลงข้อความของ HtDmCheckLabComplete เช่น "not Screen Eye,   LAB not Check :: Urine Microalbumin,"
    ''' เป็นรายการย่อยภาษาไทย — รูปแบบที่ไม่รู้จักคงข้อความเดิมไว้
    ''' </summary>
    Friend Shared Function ParseDmHtText(text As String) As List(Of String)
        Dim items As New List(Of String)
        Dim inLab = False
        For Each raw In text.Split(","c)
            Dim part = raw.Trim()
            If part = "" Then Continue For
            Dim labIdx = part.IndexOf("not Check", StringComparison.OrdinalIgnoreCase)
            If labIdx >= 0 Then
                Dim rest = part.Substring(labIdx + "not Check".Length).Trim().TrimStart(":"c).Trim()
                items.Add("ยังไม่ได้ตรวจ LAB: " & If(rest = "", part, rest))
                inLab = True
            ElseIf part.StartsWith("not Screen", StringComparison.OrdinalIgnoreCase) Then
                Dim what = part.Substring("not Screen".Length).Trim()
                Dim th As String
                Select Case what.ToUpperInvariant()
                    Case "EYE" : th = "ตา (Eye)"
                    Case "FOOT" : th = "เท้า (Foot)"
                    Case "KIDNEY" : th = "ไต (Kidney)"
                    Case "TEETH", "DENTAL", "ORAL" : th = "ช่องปาก (" & what & ")"
                    Case Else : th = what
                End Select
                items.Add("ยังไม่ได้คัดกรอง" & th)
                inLab = False
            ElseIf inLab Then
                items.Add("ยังไม่ได้ตรวจ LAB: " & part)
            Else
                items.Add(part)
            End If
        Next
        Return items
    End Function

    ''' <summary>
    ''' คัดกรอง Chest X-Ray — เขียนตามฟังก์ชัน patientRequiredChestXrayScreening ของ HOSxP ทุกเงื่อนไข
    ''' แต่ตรวจครบทั้ง 8 กลุ่ม (ฟังก์ชันเดิมหยุดที่กลุ่มแรกที่เจอ และคืนแค่ required / not required)
    ''' จึงบอกได้ว่าเป็นกลุ่มเสี่ยงอะไร และถ่าย CXR ไปแล้วเมื่อไร · ตาราง/เงื่อนไขไหนตรวจไม่ได้ ข้ามไปข้อถัดไป
    ''' </summary>
    Private Async Function CheckChestXrayAsync(hn As String) As Task(Of ScreeningCheck)
        Dim c As New ScreeningCheck With {
            .Key = "cxr", .Title = "คัดกรอง Chest X-Ray",
            .Rule = "กลุ่มเสี่ยง 8 กลุ่ม (ตามฟังก์ชัน patientRequiredChestXrayScreening) · ถ่าย Chest X-Ray ในปีงบนี้แล้วถือว่าครบ"}

        Dim dxText As Func(Of IDataRecord, String) =
            Function(r) StrOf(r, "icd10") & If(DateOf(r, "vstdate").HasValue, " (" & ThaiDate.ShortDate(DateOf(r, "vstdate").Value) & ")", "")
        Dim since2022 = " AND vstdate >= '2022-01-01'"
        Dim criteria As New List(Of Tuple(Of String, String, Func(Of IDataRecord, String))) From {
            Tuple.Create("1. วินิจฉัยโรคที่ต้องคัดกรอง CXR",
                "SELECT icd10, vstdate FROM ovstdiag WHERE hn = @hn AND icd10 IN (SELECT icd10 FROM icd_tb_screen_cxr) ORDER BY vstdate DESC LIMIT 1",
                dxText),
            Tuple.Create("2. ผู้ต้องขัง (สิทธิการรักษาวันนี้)",
                "SELECT p.name FROM ovst o LEFT OUTER JOIN pttype p ON p.pttype = o.pttype
                  WHERE o.vstdate = CURDATE() AND o.hn = @hn AND " & PrisonerCond("o.pttype", "p.name") & " LIMIT 1",
                CType(Function(r As IDataRecord) "สิทธิ " & StrOf(r, "name"), Func(Of IDataRecord, String))),
            Tuple.Create("3. ผู้ติดเชื้อ HIV (B20–B24)",
                "SELECT icd10, vstdate FROM ovstdiag WHERE hn = @hn" & since2022 & " AND icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdHiv, "B2[0-4]") & "' ORDER BY vstdate DESC LIMIT 1",
                dxText),
            Tuple.Create("4. ภูมิคุ้มกันบกพร่อง / โรคภูมิต้านตนเอง (R75, D8x, M32, M34, M05, M06)",
                "SELECT icd10, vstdate FROM ovstdiag WHERE hn = @hn" & since2022 & " AND icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdImmuno, "R75|D8|M3[24]|M0[56]") & "' ORDER BY vstdate DESC LIMIT 1",
                dxText),
            Tuple.Create("5. อายุ 65 ปีขึ้นไป (มารับบริการวันนี้)",
                "SELECT age_y FROM vn_stat WHERE hn = @hn AND age_y >= 65 AND vstdate = CURDATE() LIMIT 1",
                CType(Function(r As IDataRecord) "อายุ " & StrOf(r, "age_y") & " ปี", Func(Of IDataRecord, String))),
            Tuple.Create("6. ใช้สารเสพติด / สุรา (F10–F19)",
                "SELECT icd10, vstdate FROM ovstdiag WHERE hn = @hn" & since2022 & " AND icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdSubstance, "^F1[0-9]") & "' ORDER BY vstdate DESC LIMIT 1",
                dxText),
            Tuple.Create("7. บุคลากรสาธารณสุข (มารับบริการวันนี้)",
                "SELECT pt.hn FROM ovst o LEFT OUTER JOIN patient pt ON pt.hn = o.hn
                  WHERE o.vstdate = CURDATE() AND pt.hn = @hn
                    AND pt.cid IN (SELECT HR_CID FROM hr_person WHERE HR_CID > 1 AND HR_STATUS_ID IN ('01', '03', '13', '14'))
                  LIMIT 1",
                CType(Function(r As IDataRecord) "อยู่ในทะเบียนบุคลากร (hr_person)", Func(Of IDataRecord, String))),
            Tuple.Create("8. ผู้สัมผัสวัณโรค / มาตรวจคัดกรองวัณโรค (Z20.1, Z11.1, Z03.0)",
                "SELECT icd10, vstdate FROM ovstdiag WHERE hn = @hn AND " &
                If(Map.IsMapped(MappingCatalog.IcdTbContact), "icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdTbContact, "") & "'", "icd10 IN ('Z201', 'Z111', 'Z030')") &
                " ORDER BY vstdate DESC LIMIT 1",
                dxText)}

        Dim hits As New List(Of String)
        Dim errors As New List(Of String)
        ' 8 กลุ่มตรวจพร้อมกัน แล้วเรียงผลตามลำดับกลุ่มเดิม
        Dim crTasks = criteria.Select(Function(cr) TryQueryFirstAsync(cr.Item2, cr.Item3, P("@hn", hn), P("@prison", "%ขัง%"))).ToArray()
        Dim crResults = Await Task.WhenAll(crTasks).ConfigureAwait(False)
        For i = 0 To criteria.Count - 1
            Dim cr = criteria(i)
            If crResults(i).Item2 <> "" Then
                errors.Add(cr.Item1.Substring(0, cr.Item1.IndexOf("."c) + 1) & " ตรวจไม่ได้: " & crResults(i).Item2)
            ElseIf crResults(i).Item1 IsNot Nothing Then
                hits.Add(cr.Item1 & " — " & crResults(i).Item1)
            End If
        Next

        ' ถ่าย Chest X-Ray แล้วในปีงบนี้หรือยัง (ปีงบ = 1 ต.ค. – 30 ก.ย. แบบเดียวกับฟังก์ชันเดิม)
        Dim t = Date.Today
        Dim fyStart = New Date(t.AddMonths(-9).Year, 10, 1)
        Dim fyEnd = New Date(t.AddMonths(3).Year, 9, 30)
        Dim cxrDone As String = Nothing
        Dim cxrError As String = Nothing
        Try
            Dim rows = Await QueryAsync(
                "SELECT xr.xn, xr.report_date
                   FROM xray_report xr
                  WHERE xr.hn = @hn
                    AND xr.xray_items_code IN (SELECT xray_items_code FROM xray_items WHERE xray_items_name LIKE '%Chest%')
                    AND xr.report_date BETWEEN @d1 AND @d2
                  ORDER BY xr.report_date DESC
                  LIMIT 1",
                Function(r) If(DateOf(r, "report_date").HasValue, ThaiDate.MediumDate(DateOf(r, "report_date").Value), "-") &
                            If(StrOf(r, "xn") <> "", " (XN " & StrOf(r, "xn") & ")", ""),
                P("@hn", hn), P("@d1", fyStart), P("@d2", fyEnd.AddDays(1).AddSeconds(-1))).ConfigureAwait(False)
            If rows.Count > 0 Then cxrDone = rows(0)
        Catch ex As Exception
            cxrError = "ตรวจประวัติ X-Ray ไม่ได้: " & ShortError(ex)
        End Try

        If errors.Count = criteria.Count Then
            c.Status = ScreeningStatus.Unavailable
            c.Detail = "ตรวจไม่ได้ — " & errors(0)
            Return c
        End If

        If hits.Count = 0 Then
            c.Status = ScreeningStatus.NotRequired
            c.Detail = "ไม่เข้ากลุ่มเสี่ยงที่ต้องคัดกรอง Chest X-Ray"
        ElseIf cxrDone IsNot Nothing Then
            c.Status = ScreeningStatus.Done
            c.Detail = $"ถ่าย Chest X-Ray แล้วในปีงบนี้ เมื่อ {cxrDone}" & Environment.NewLine & "เป็นกลุ่มเสี่ยง:"
            c.Items.AddRange(hits)
        Else
            c.Status = ScreeningStatus.Due
            c.Detail = $"เป็นกลุ่มเสี่ยง {hits.Count} ข้อ และยังไม่ได้ถ่าย Chest X-Ray ในปีงบนี้" &
                       $" ({ThaiDate.ShortDate(fyStart)} – {ThaiDate.ShortDate(fyEnd)}):"
            c.Items.AddRange(hits)
        End If
        If cxrError IsNot Nothing Then c.Items.Add(cxrError)
        c.Items.AddRange(errors)
        Return c
    End Function

    ''' <summary>แถวแรกของคำสั่ง (Nothing = ไม่มีแถว) หรือข้อความผิดพลาดสั้น ๆ — ไม่โยน exception ใช้รันหลายคำสั่งพร้อมกัน</summary>
    Private Async Function TryQueryFirstAsync(sql As String, map As Func(Of IDataRecord, String), ParamArray ps As MySqlParameter()) As Task(Of Tuple(Of String, String))
        Try
            Dim rows = Await QueryAsync(sql, map, ps).ConfigureAwait(False)
            Return Tuple.Create(If(rows.Count > 0, rows(0), Nothing), "")
        Catch ex As Exception
            Return Tuple.Create(CType(Nothing, String), ShortError(ex))
        End Try
    End Function

    Private Shared Function ShortError(ex As Exception) As String
        Dim msg = If(ex.InnerException IsNot Nothing, ex.InnerException.Message, ex.Message)
        Return If(msg.Length > 120, msg.Substring(0, 120) & "…", msg)
    End Function

    '──────── ไวรัสตับอักเสบบี / ซี (เกณฑ์กรมควบคุมโรค: ประชากรกลุ่มเป้าหมาย ดำเนินการคัดกรอง) ────────

    ''' <summary>ชื่อ LAB ที่นับเป็นการตรวจคัดกรอง (เทียบแบบ REGEXP กับ lab_items_name_ref)</summary>
    Private Const HbsAgPattern As String = "HBs ?Ag"
    Private Const AntiHcvPattern As String = "Anti[- ]?HCV|HCV[- ]?Ab"
    ''' <summary>เกิดก่อนปี พ.ศ. 2535 = เกิดก่อน 1 ม.ค. 1992</summary>
    Private Shared ReadOnly Born2535 As New Date(1992, 1, 1)

    Private Shared Sub FiscalRange(ByRef fyStart As Date, ByRef fyEnd As Date)
        Dim t = Date.Today
        fyStart = New Date(t.AddMonths(-9).Year, 10, 1)
        fyEnd = New Date(t.AddMonths(3).Year, 9, 30)
    End Sub

    Private Async Function GetBirthdayAsync(hn As String) As Task(Of Date?)
        Dim rows = Await QueryAsync("SELECT birthday FROM patient WHERE hn = @hn LIMIT 1",
                                    Function(r) DateOf(r, "birthday"), P("@hn", hn)).ConfigureAwait(False)
        Return If(rows.Count > 0, rows(0), Nothing)
    End Function

    ''' <summary>รหัส LABTEST (ICD10-TM) ตามเอกสาร — เก็บใน lab_items.provis_labcode</summary>
    Private Shared ReadOnly HbsAgCodes As String() = {"0746299"}
    Private Shared ReadOnly AntiHcvCodes As String() = {"0741699"}
    ''' <summary>ตรวจยืนยันหลังคัดกรองเป็นบวก: HBV viral load, HBeAg / HCV RNA test, HCV viral load, HCV core Antigen</summary>
    Private Shared ReadOnly HbvConfirmCodes As String() = {"0749303", "0746298"}
    Private Shared ReadOnly HcvConfirmCodes As String() = {"0749103", "0749302", "0749305"}
    ''' <summary>ฐานข้อมูลนี้ไม่มีคอลัมน์ provis_labcode — จับจากชื่ออย่างเดียว (จำไว้ไม่ต้องลองซ้ำ)</summary>
    Private _noProvisLabcode As Boolean

    ''' <summary>
    ''' ผล LAB คัดกรอง (ใหม่สุดก่อน) — จับจากรหัส lab_items.provis_labcode เป็นหลัก หรือชื่อรายการตรงกับ pattern
    ''' (รายการที่โรงพยาบาลยังไม่ได้ใส่รหัส) · ระบุช่วงวันที่ได้
    ''' </summary>
    Private Async Function FindLabsAsync(hn As String, pattern As String, codes As String(),
                                         Optional fromDate As Date? = Nothing, Optional toDate As Date? = Nothing,
                                         Optional mapKey As String = Nothing) As Task(Of List(Of LabPoint))
        ' จับคู่รหัส LAB ไว้ (หน้า "จับคู่รหัส") = ใช้ lab_items_code ที่จับคู่อย่างเดียว
        If mapKey IsNot Nothing AndAlso Map.IsMapped(mapKey) Then
            Return Await FindLabsCoreAsync(hn, pattern, Nothing, fromDate, toDate, Map.Codes(mapKey)).ConfigureAwait(False)
        End If
        If Not _noProvisLabcode AndAlso codes IsNot Nothing AndAlso codes.Length > 0 Then
            Try
                Return Await FindLabsCoreAsync(hn, pattern, codes, fromDate, toDate).ConfigureAwait(False)
            Catch ex As Exception When ex.ToString().IndexOf("provis_labcode", StringComparison.OrdinalIgnoreCase) >= 0
                _noProvisLabcode = True
            End Try
        End If
        Return Await FindLabsCoreAsync(hn, pattern, Nothing, fromDate, toDate).ConfigureAwait(False)
    End Function

    Private Function FindLabsCoreAsync(hn As String, pattern As String, codes As String(), fromDate As Date?, toDate As Date?,
                                       Optional itemCodes As String() = Nothing) As Task(Of List(Of LabPoint))
        Dim ps As New List(Of MySqlParameter) From {P("@hn", hn), P("@re", pattern)}
        Dim match = "lo.lab_items_name_ref REGEXP @re"
        Dim joinSql = ""
        If itemCodes IsNot Nothing AndAlso itemCodes.Length > 0 Then
            match = "lo.lab_items_code IN (" & CodeMap.SqlList(itemCodes) & ")"
        ElseIf codes IsNot Nothing AndAlso codes.Length > 0 Then
            joinSql = " LEFT OUTER JOIN lab_items li ON li.lab_items_code = lo.lab_items_code"
            Dim names As New List(Of String)
            For i = 0 To codes.Length - 1
                Dim n = "@code" & i.ToString(Globalization.CultureInfo.InvariantCulture)
                names.Add(n)
                ps.Add(P(n, codes(i)))
            Next
            match = $"(li.provis_labcode IN ({String.Join(", ", names)}) OR {match})"
        End If
        Dim sql = "SELECT lo.lab_items_name_ref AS lab_name, lh.order_date AS report_date, lo.lab_order_result
                     FROM lab_order lo
                     INNER JOIN lab_head lh ON lh.lab_order_number = lo.lab_order_number" & joinSql & "
                    WHERE lh.hn = @hn AND " & match
        If fromDate.HasValue Then
            sql &= " AND lh.order_date BETWEEN @d1 AND @d2"
            ps.Add(P("@d1", fromDate.Value))
            ps.Add(P("@d2", toDate.GetValueOrDefault(Date.Today).AddDays(1).AddSeconds(-1)))
        End If
        sql &= " ORDER BY lh.order_date DESC, lo.lab_order_number DESC LIMIT 20"
        Return QueryAsync(Of LabPoint)(sql, AddressOf MapLabPoint, ps.ToArray())
    End Function

    Private Shared Function LabLine(p As LabPoint) As String
        Dim d = If(p.ReportDate.HasValue, ThaiDate.MediumDate(p.ReportDate.Value), "-")
        Dim res = p.ResultText.Trim()
        Return $"{p.LabName} {d}" & If(res = "", " (รอผล)", " ผล " & res)
    End Function

    Private Shared Function BeYear(d As Date) As String
        Return (d.Year + 543).ToString(Globalization.CultureInfo.InvariantCulture)
    End Function

    ''' <summary>รหัสคัดกรอง (ใส่ใน ovstdiag.icd10) ตามเอกสาร "รหัสที่เกี่ยวข้องกับโรคไวรัสตับอักเสบ บี และ ซี"</summary>
    Private Shared ReadOnly HbvScreenPositive As String() = {"1B0100"}
    Private Shared ReadOnly HbvScreenCodes As String() = {"1B0100", "1B0101"}
    Private Shared ReadOnly HcvScreenPositive As String() = {"1B0110"}
    Private Shared ReadOnly HcvScreenCodes As String() = {"1B0110", "1B0111"}
    ''' <summary>วินิจฉัยเรื้อรังแล้ว = ไม่ต้องคัดกรอง (B18.0, B18.1x / B18.2)</summary>
    Private Const HbvChronicPattern As String = "^B18[01]"
    Private Const HcvChronicPattern As String = "^B182"
    ''' <summary>ตรวจยืนยันหลังคัดกรองเป็นบวก</summary>
    Private Const HbvConfirmPattern As String = "HBV.*(viral|DNA)|HBeAg"
    Private Const HcvConfirmPattern As String = "HCV.*(RNA|viral)|HCV[- ]?core|HCV[- ]?Ag"

    ''' <summary>เหตุการณ์คัดกรอง 1 ครั้ง (จาก LAB หรือรหัสคัดกรองใน ovstdiag)</summary>
    Private Class ScreenEvent
        Public Property [Date] As Date
        Public Property Text As String = ""
        Public Property Positive As Boolean
    End Class

    ''' <summary>ผล LAB คัดกรองเป็นบวก — Positive / Reactive / Detected / "1" (ไม่นับ Non-reactive, Not detected)</summary>
    Private Shared Function IsPositiveResult(result As String) As Boolean
        Dim t = If(result, "").Trim().ToUpperInvariant()
        If t = "" Then Return False
        If t.Contains("NEG") OrElse t.Contains("NON") OrElse t.Contains("NOT ") Then Return False
        Return t = "1" OrElse t.StartsWith("POS") OrElse t.Contains("REACTIVE") OrElse t.Contains("DETECTED") OrElse t = "+"
    End Function

    Private Async Function FindDiagAsync(hn As String, pattern As String) As Task(Of List(Of LabPoint))
        Return Await QueryAsync(Of LabPoint)(
            "SELECT icd10 AS lab_name, vstdate AS report_date, '' AS lab_order_result
               FROM ovstdiag WHERE hn = @hn AND icd10 REGEXP @re ORDER BY vstdate DESC LIMIT 20",
            AddressOf MapLabPoint, P("@hn", hn), P("@re", pattern)).ConfigureAwait(False)
    End Function

    ''' <summary>รวมการคัดกรองจาก LAB และรหัสคัดกรอง (ใหม่สุดก่อน)</summary>
    Private Async Function ScreenEventsAsync(hn As String, labPattern As String, labCodes As String(), codes As String(), positiveCodes As String(), labMapKey As String) As Task(Of List(Of ScreenEvent))
        Dim list As New List(Of ScreenEvent)
        For Each l In Await FindLabsAsync(hn, labPattern, labCodes, mapKey:=labMapKey).ConfigureAwait(False)
            If Not l.ReportDate.HasValue Then Continue For
            list.Add(New ScreenEvent With {.Date = l.ReportDate.Value.Date, .Text = LabLine(l), .Positive = IsPositiveResult(l.ResultText)})
        Next
        For Each d In Await FindDiagAsync(hn, "^(" & String.Join("|", codes) & ")").ConfigureAwait(False)
            If Not d.ReportDate.HasValue Then Continue For
            Dim pos = positiveCodes.Contains(d.LabName.Trim().ToUpperInvariant())
            list.Add(New ScreenEvent With {.Date = d.ReportDate.Value.Date, .Positive = pos,
                     .Text = $"รหัสคัดกรอง {d.LabName} ({If(pos, "ผลบวก", "ผลลบ")}) {ThaiDate.MediumDate(d.ReportDate.Value)}"})
        Next
        Return list.OrderByDescending(Function(e) e.Date).ToList()
    End Function

    ''' <summary>คัดกรองเป็นบวกแล้ว → ตรวจยืนยันหรือยัง · คืนข้อความเตือน หรือ "" ถ้าไม่ต้องเตือน</summary>
    Private Async Function PositiveFollowUpAsync(hn As String, events As List(Of ScreenEvent), confirmPattern As String, confirmCodes As String(), confirmName As String, confirmMapKey As String) As Task(Of String)
        Dim pos = events.FirstOrDefault(Function(e) e.Positive)
        If pos Is Nothing Then Return ""
        Dim confirm = (Await FindLabsAsync(hn, confirmPattern, confirmCodes, mapKey:=confirmMapKey).ConfigureAwait(False)).
                      FirstOrDefault(Function(l) l.ReportDate.HasValue AndAlso l.ReportDate.Value.Date >= pos.Date)
        If confirm IsNot Nothing Then Return ""
        Return $"ผลคัดกรองเป็นบวก ({pos.Text}) ยังไม่มีการตรวจยืนยัน — ส่งพบแพทย์ / ตรวจ {confirmName}"
    End Function

    ''' <summary>HBV: ประชากรที่เกิดก่อนปี พ.ศ. 2535 ตรวจ HBsAg 1 ครั้งตลอดชีวิต</summary>
    Private Async Function CheckHbvAsync(hn As String) As Task(Of ScreeningCheck)
        Dim c As New ScreeningCheck With {
            .Key = "hbv", .Title = "ไวรัสตับอักเสบบี (HBV) — ตรวจ HBsAg",
            .Rule = "เกิดก่อนปี พ.ศ. 2535 ตรวจ HBsAg 1 ครั้งตลอดชีวิต · นับ LAB HBsAg (0746299) และรหัสคัดกรอง 1B0100 / 1B0101"}
        Try
            Dim chronic = Await FindDiagAsync(hn, IcdPattern(MappingCatalog.IcdHbvChronic, HbvChronicPattern)).ConfigureAwait(False)
            If chronic.Count > 0 Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = $"วินิจฉัยตับอักเสบบีเรื้อรังแล้ว ({chronic(0).LabName} {ThaiDate.MediumDate(chronic(0).ReportDate)}) — ไม่ต้องคัดกรอง ติดตามการรักษา"
                Return c
            End If
            Dim bd = Await GetBirthdayAsync(hn).ConfigureAwait(False)
            Dim events = Await ScreenEventsAsync(hn, HbsAgPattern, HbsAgCodes, HbvScreenCodes, HbvScreenPositive, MappingCatalog.LabHbsAg).ConfigureAwait(False)
            Dim followUp = Await PositiveFollowUpAsync(hn, events, HbvConfirmPattern, HbvConfirmCodes, "HBV viral load", MappingCatalog.LabHbvConfirm).ConfigureAwait(False)

            If followUp <> "" Then
                c.Status = ScreeningStatus.Notice
                c.Detail = followUp
            ElseIf events.Count > 0 Then
                c.Status = ScreeningStatus.Done
                c.Detail = "คัดกรองแล้ว: " & events(0).Text
            ElseIf Not bd.HasValue Then
                c.Status = ScreeningStatus.Unavailable
                c.Detail = "ตรวจไม่ได้ — ไม่มีวันเกิดในทะเบียนผู้ป่วย"
            ElseIf bd.Value >= Born2535 Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = $"เกิดปี พ.ศ. {BeYear(bd.Value)} ไม่อยู่ในกลุ่มเป้าหมาย"
            Else
                c.Status = ScreeningStatus.Due
                c.Detail = $"เกิดปี พ.ศ. {BeYear(bd.Value)} (ก่อน 2535) ยังไม่เคยคัดกรอง HBsAg — ตรวจ 1 ครั้งตลอดชีวิต"
            End If
        Catch ex As Exception
            Return Unavailable(c, ex)
        End Try
        Return c
    End Function

    ''' <summary>
    ''' HCV: ประชากรที่เกิดก่อนปี พ.ศ. 2535 ตรวจ Anti-HCV 1 ครั้งตลอดชีวิต
    ''' และ 5 กลุ่มเสี่ยงตรวจทุกปี (ผู้ต้องขัง 3 ครั้งต่อปี) — MSM ไม่มีข้อมูลใน HOSxP ให้ตรวจจับ
    ''' </summary>
    Private Async Function CheckHcvAsync(hn As String) As Task(Of ScreeningCheck)
        Dim c As New ScreeningCheck With {
            .Key = "hcv", .Title = "ไวรัสตับอักเสบซี (HCV) — ตรวจ Anti-HCV",
            .Rule = "เกิดก่อนปี พ.ศ. 2535 ตรวจ 1 ครั้งตลอดชีวิต · กลุ่มเสี่ยงตรวจ 1 ครั้งต่อปี (ผู้ต้องขัง 3 ครั้งต่อปี) · นับ LAB Anti-HCV (0741699) และรหัส 1B0110 / 1B0111 · MSM ต้องซักประวัติเอง"}
        Try
            Dim chronic = Await FindDiagAsync(hn, IcdPattern(MappingCatalog.IcdHcvChronic, HcvChronicPattern)).ConfigureAwait(False)
            If chronic.Count > 0 Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = $"วินิจฉัยตับอักเสบซีเรื้อรังแล้ว ({chronic(0).LabName} {ThaiDate.MediumDate(chronic(0).ReportDate)}) — ไม่ต้องคัดกรอง ติดตามการรักษา"
                Return c
            End If

            Dim fyStart, fyEnd As Date
            FiscalRange(fyStart, fyEnd)

            ' กลุ่มเสี่ยงที่ตรวจจากข้อมูลได้ (MSM ไม่มีข้อมูลใน HOSxP)
            Dim risks As New List(Of String)
            Dim errors As New List(Of String)
            Dim isPrisoner = False
            Dim riskSql As New List(Of Tuple(Of String, String)) From {
                Tuple.Create("ผู้ติดเชื้อเอชไอวี (PLHIV)",
                    "SELECT icd10 AS v FROM ovstdiag WHERE hn = @hn AND icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdHiv, "B2[0-4]") & "' ORDER BY vstdate DESC LIMIT 1"),
                Tuple.Create("ผู้ใช้ยาเสพติด (PWID — ประมาณจาก F11–F19)",
                    "SELECT icd10 AS v FROM ovstdiag WHERE hn = @hn AND vstdate >= '2022-01-01' AND icd10 REGEXP '" & IcdPattern(MappingCatalog.IcdSubstance, "^F1[1-9]") & "' ORDER BY vstdate DESC LIMIT 1"),
                Tuple.Create("ผู้ต้องขัง (prisoner)",
                    "SELECT p.name AS v FROM ovst o LEFT OUTER JOIN pttype p ON p.pttype = o.pttype
                      WHERE o.vstdate = CURDATE() AND o.hn = @hn AND " & PrisonerCond("o.pttype", "p.name") & " LIMIT 1"),
                Tuple.Create("บุคลากรทางการแพทย์ (Health Personnel)",
                    "SELECT 'hr_person' AS v FROM patient pt
                      WHERE pt.hn = @hn
                        AND pt.cid IN (SELECT HR_CID FROM hr_person WHERE HR_CID > 1 AND HR_STATUS_ID IN ('01', '03', '13', '14'))
                      LIMIT 1")}
            Dim valueOf As Func(Of IDataRecord, String) = Function(r) StrOf(r, "v")
            Dim rsResults = Await Task.WhenAll(riskSql.Select(Function(rs) TryQueryFirstAsync(rs.Item2, valueOf, P("@hn", hn), P("@prison", "%ขัง%")))).ConfigureAwait(False)
            For i = 0 To riskSql.Count - 1
                Dim rs = riskSql(i)
                If rsResults(i).Item2 <> "" Then
                    errors.Add(rs.Item1 & " ตรวจไม่ได้: " & rsResults(i).Item2)
                ElseIf rsResults(i).Item1 IsNot Nothing Then
                    risks.Add(rs.Item1 & " — " & rsResults(i).Item1)
                    If rs.Item1.StartsWith("ผู้ต้องขัง") Then isPrisoner = True
                End If
            Next

            Dim bd = Await GetBirthdayAsync(hn).ConfigureAwait(False)
            Dim lifetimeTarget = bd.HasValue AndAlso bd.Value < Born2535
            Dim events = Await ScreenEventsAsync(hn, AntiHcvPattern, AntiHcvCodes, HcvScreenCodes, HcvScreenPositive, MappingCatalog.LabAntiHcv).ConfigureAwait(False)
            ' LAB กับรหัสคัดกรองวันเดียวกัน นับเป็นครั้งเดียว
            Dim yearDates = events.Where(Function(e) e.Date >= fyStart AndAlso e.Date <= fyEnd).Select(Function(e) e.Date).Distinct().Count()
            Dim yearNeeded = If(isPrisoner, 3, 1)
            Dim followUp = Await PositiveFollowUpAsync(hn, events, HcvConfirmPattern, HcvConfirmCodes, "HCV RNA / HCV viral load", MappingCatalog.LabHcvConfirm).ConfigureAwait(False)

            Dim dueReasons As New List(Of String)
            Dim doneReasons As New List(Of String)
            If lifetimeTarget Then
                If events.Count = 0 Then
                    dueReasons.Add($"เกิดปี พ.ศ. {BeYear(bd.Value)} (ก่อน 2535) ยังไม่เคยคัดกรอง Anti-HCV — ตรวจ 1 ครั้งตลอดชีวิต")
                Else
                    doneReasons.Add("เกิดก่อนปี 2535 คัดกรองแล้ว: " & events(0).Text)
                End If
            End If
            If risks.Count > 0 Then
                If yearDates < yearNeeded Then
                    dueReasons.Add($"เป็นกลุ่มเสี่ยง ต้องตรวจ {yearNeeded} ครั้งในปีงบนี้ ตรวจแล้ว {yearDates} ครั้ง")
                Else
                    doneReasons.Add($"กลุ่มเสี่ยง ตรวจในปีงบนี้ครบ {yearDates} ครั้ง (ล่าสุด {events(0).Text})")
                End If
            End If

            If dueReasons.Count > 0 Then
                c.Status = ScreeningStatus.Due
                c.Detail = String.Join(Environment.NewLine, dueReasons.Concat(doneReasons))
                If followUp <> "" Then c.Detail &= Environment.NewLine & followUp
            ElseIf followUp <> "" Then
                c.Status = ScreeningStatus.Notice
                c.Detail = followUp
            ElseIf doneReasons.Count > 0 Then
                c.Status = ScreeningStatus.Done
                c.Detail = String.Join(Environment.NewLine, doneReasons)
            ElseIf events.Count > 0 Then
                c.Status = ScreeningStatus.Done
                c.Detail = "คัดกรองแล้ว: " & events(0).Text
            ElseIf Not bd.HasValue AndAlso errors.Count = riskSql.Count Then
                c.Status = ScreeningStatus.Unavailable
                c.Detail = "ตรวจไม่ได้ — ไม่มีวันเกิดในทะเบียน และตรวจกลุ่มเสี่ยงไม่ได้"
            Else
                c.Status = ScreeningStatus.NotRequired
                c.Detail = If(bd.HasValue, $"เกิดปี พ.ศ. {BeYear(bd.Value)} และ", "") & "ไม่พบกลุ่มเสี่ยงจากข้อมูลในระบบ (MSM ต้องซักประวัติเอง)"
            End If
            If risks.Count > 0 Then
                c.Detail &= Environment.NewLine & "กลุ่มเสี่ยง:"
                c.Items.AddRange(risks)
            End If
            c.Items.AddRange(errors)
        Catch ex As Exception
            Return Unavailable(c, ex)
        End Try
        Return c
    End Function

    '──────── DM Remission (เพิ่ม 21 ธ.ค. 2569) ────────
    ' เคสเบาหวานที่ HbA1C < 6.5 และหยุดยาเบาหวานได้หมด → เขียน "ส่งลงทะเบียน DM Remission" ในใบนำทาง และนัด HbA1C อีก 3 เดือน
    ' ครบ 3 เดือน HbA1C ยัง < 6.5 = ได้เงินเพิ่ม 4,000 บาท/เคส · ลงทะเบียนแล้วอยู่คลินิก 071 (NCDs Remission clinic)

    Private Const DmClinic As String = "011"
    Private Const RemissionClinic As String = "071"
    Private Const RemissionHbA1c As Double = 6.5
    ''' <summary>ไม่ได้รับยาเบาหวานย้อนหลังกี่เดือน จึงถือว่าหยุดยาได้หมด</summary>
    Private Const RemissionOffDrugMonths As Integer = 3
    ''' <summary>ยาเบาหวาน (generic_name / name ของ drugitems) — รวมอินซูลิน, DPP-4 (-gliptin), SGLT2 (-gliflozin), GLP-1 (-glutide)</summary>
    Private Const DmDrugPattern As String =
        "metformin|glucophage|glipizide|glibenclamide|gliclazide|glimepiride|pioglitazone|gliptin|gliflozin|acarbose|repaglinide|glutide|insulin|mixtard|actrapid|humulin|lantus|levemir|novorapid|novomix|toujeo|tresiba"

    Private Async Function CheckDmRemissionAsync(hn As String) As Task(Of ScreeningCheck)
        Dim c As New ScreeningCheck With {
            .Key = "dmrem", .Title = "ส่งลงทะเบียน DM Remission",
            .Rule = $"เบาหวาน HbA1C < {RemissionHbA1c:0.0} และหยุดยาเบาหวานได้หมด (ไม่ได้รับยา {RemissionOffDrugMonths} เดือน) · ครบ 3 เดือน HbA1C ยัง < {RemissionHbA1c:0.0} ได้เงินเพิ่ม 4,000 บาท/เคส"}
        Try
            Dim counts = Await QueryAsync(
                "SELECT (SELECT COUNT(*) FROM clinicmember WHERE hn = @hn AND clinic IN (" & CodeListSql(MappingCatalog.ClinicDm, DmClinic) & ")) AS dm,
                        (SELECT COUNT(*) FROM clinicmember WHERE hn = @hn AND clinic IN (" & CodeListSql(MappingCatalog.ClinicRemission, RemissionClinic) & ")) AS rem",
                Function(r) Tuple.Create(If(IntOf(r, "dm"), 0), If(IntOf(r, "rem"), 0)),
                P("@hn", hn)).ConfigureAwait(False)
            Dim isDm = counts.Count > 0 AndAlso counts(0).Item1 > 0
            Dim registered = counts.Count > 0 AndAlso counts(0).Item2 > 0
            If Not isDm AndAlso Not registered Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = "ไม่ได้เป็นสมาชิกคลินิกเบาหวาน"
                Return c
            End If

            Dim hba1c = (Await FindLabsAsync(hn, "HbA1C|Glyco", Nothing, mapKey:=MappingCatalog.LabHbA1c).ConfigureAwait(False)).
                        Where(Function(p) p.ReportDate.HasValue AndAlso p.NumericValue.HasValue).ToList()
            Dim drugs = Await QueryAsync(
                "SELECT d.name AS drug, MAX(i.vstdate) AS last_date
                   FROM opitemrece i
                   INNER JOIN drugitems d ON d.icode = i.icode
                  WHERE i.hn = @hn
                    AND i.vstdate >= CURDATE() - INTERVAL " & RemissionOffDrugMonths.ToString(Globalization.CultureInfo.InvariantCulture) & " MONTH
                    AND " & CodeCond(MappingCatalog.DrugDm, "i.icode", "(d.generic_name REGEXP @re OR d.name REGEXP @re)") & "
                  GROUP BY d.name
                  ORDER BY last_date DESC
                  LIMIT 6",
                Function(r) StrOf(r, "drug") & If(DateOf(r, "last_date").HasValue, " (" & ThaiDate.ShortDate(DateOf(r, "last_date").Value) & ")", ""),
                P("@hn", hn), P("@re", DmDrugPattern)).ConfigureAwait(False)

            If registered Then
                Return Await RemissionFollowUpAsync(c, hn, hba1c, drugs).ConfigureAwait(False)
            End If

            If hba1c.Count = 0 Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = "ไม่มีผล HbA1C"
                Return c
            End If
            Dim latest = hba1c(0)
            Dim latestText = $"HbA1C ล่าสุด {latest.ResultText.Trim()} ({ThaiDate.MediumDate(latest.ReportDate)})"
            If latest.NumericValue.Value >= RemissionHbA1c Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = $"{latestText} — ยังไม่เข้าเกณฑ์ (ต้อง < {RemissionHbA1c:0.0})"
                Return c
            End If
            If drugs.Count > 0 Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = $"{latestText} < {RemissionHbA1c:0.0} แต่ยังได้รับยาเบาหวานใน {RemissionOffDrugMonths} เดือน — ยังไม่เข้าเกณฑ์"
                c.Items.AddRange(drugs)
                Return c
            End If

            c.Status = ScreeningStatus.Due
            c.Detail = $"{latestText} < {RemissionHbA1c:0.0} และไม่ได้รับยาเบาหวานใน {RemissionOffDrugMonths} เดือน — เข้าเกณฑ์ DM Remission"
            c.Items.Add("เขียน ""ส่งลงทะเบียน DM Remission"" ในใบนำทาง")
            c.Items.Add($"นัดตรวจ HbA1C อีก 3 เดือน (ประมาณ {ThaiDate.MediumDate(Date.Today.AddMonths(3))})")
            c.Items.Add($"ครบ 3 เดือน HbA1C ยัง < {RemissionHbA1c:0.0} ได้เงินเพิ่ม 4,000 บาท/เคส")
        Catch ex As Exception
            Return Unavailable(c, ex)
        End Try
        Return c
    End Function

    ''' <summary>ลงทะเบียนคลินิก 071 แล้ว — ติดตาม HbA1C ครบ 3 เดือนหลังลงทะเบียน</summary>
    Private Async Function RemissionFollowUpAsync(c As ScreeningCheck, hn As String, hba1c As List(Of LabPoint), drugs As List(Of String)) As Task(Of ScreeningCheck)
        Dim regDate As Date? = Nothing
        Try
            Dim rows = Await QueryAsync("SELECT MIN(regdate) AS regdate FROM clinicmember WHERE hn = @hn AND clinic IN (" & CodeListSql(MappingCatalog.ClinicRemission, RemissionClinic) & ")",
                                        Function(r) DateOf(r, "regdate"), P("@hn", hn)).ConfigureAwait(False)
            If rows.Count > 0 Then regDate = rows(0)
        Catch
            regDate = Nothing   ' ฐานที่ไม่มีคอลัมน์ regdate — บอกผล HbA1C ล่าสุดแทน
        End Try

        If drugs.Count > 0 Then c.Items.Add("กลับมาได้รับยาเบาหวาน: " & String.Join(", ", drugs))

        If Not regDate.HasValue Then
            c.Status = ScreeningStatus.Done
            c.Detail = "ลงทะเบียน DM Remission แล้ว (คลินิก " & CodeMappingService.FirstCode(MappingCatalog.ClinicRemission, RemissionClinic) & ")" &
                       If(hba1c.Count > 0, $" · HbA1C ล่าสุด {hba1c(0).ResultText.Trim()} ({ThaiDate.MediumDate(hba1c(0).ReportDate)})", "")
            Return c
        End If

        Dim dueDate = regDate.Value.AddMonths(3)
        ' ผลที่นับเป็น "ครบ 3 เดือน": ตรวจตั้งแต่ 2 สัปดาห์ก่อนวันครบกำหนด
        Dim follow = hba1c.FirstOrDefault(Function(p) p.ReportDate.Value.Date >= dueDate.AddDays(-14))
        Dim regText = $"ลงทะเบียน DM Remission เมื่อ {ThaiDate.MediumDate(regDate.Value)}"
        If follow IsNot Nothing Then
            Dim v = follow.NumericValue.Value
            Dim res = $"HbA1C ครบ 3 เดือน {follow.ResultText.Trim()} ({ThaiDate.MediumDate(follow.ReportDate)})"
            If v < RemissionHbA1c Then
                c.Status = ScreeningStatus.Done
                c.Detail = $"{regText} · {res} ยัง < {RemissionHbA1c:0.0} — เข้าเกณฑ์รับเงินเพิ่ม 4,000 บาท/เคส"
            Else
                c.Status = ScreeningStatus.Notice
                c.Detail = $"{regText} · {res} ≥ {RemissionHbA1c:0.0} — ไม่เข้าเกณฑ์ DM Remission"
            End If
        ElseIf Date.Today >= dueDate.AddDays(-7) Then
            c.Status = ScreeningStatus.Due
            c.Detail = $"{regText} — ครบ 3 เดือน ({ThaiDate.MediumDate(dueDate)}) แล้ว ยังไม่มีผล HbA1C"
            c.Items.Insert(0, "สั่งตรวจ HbA1C (ครบ 3 เดือน) — ยัง < " & RemissionHbA1c.ToString("0.0", Globalization.CultureInfo.InvariantCulture) & " ได้เงินเพิ่ม 4,000 บาท/เคส")
        Else
            c.Status = ScreeningStatus.Done
            c.Detail = $"{regText} — นัดตรวจ HbA1C ครบ 3 เดือน ประมาณ {ThaiDate.MediumDate(dueDate)}"
        End If
        Return c
    End Function

    ''' <summary>ผู้ป่วยจิตเวชที่ได้ยา Clozapine ในรอบ 1 ปี ต้องตรวจ CBC + PLT. Count ในรอบปี</summary>
    Private Async Function CheckClozapineCbcAsync(hn As String) As Task(Of ScreeningCheck)
        Dim c As New ScreeningCheck With {
            .Key = "clozapine", .Title = "ยา Clozapine — ตรวจ CBC ในรอบปี",
            .Rule = "ได้ยา Clozapine ใน 1 ปีที่ผ่านมา ต้องมีผล LAB กลุ่ม ""CBC + PLT. Count"" ใน 1 ปี"}
        Try
            Dim n = Await FirstStringAsync(
                "SELECT COUNT(*) AS n
                   FROM opitemrece i
                   LEFT OUTER JOIN drugitems d ON d.icode = i.icode
                  WHERE " & CodeCond(MappingCatalog.DrugClozapine, "i.icode", "UPPER(d.generic_name) = 'CLOZAPINE'") & "
                    AND i.vstdate BETWEEN (NOW() - INTERVAL 1 YEAR) AND NOW()
                    AND i.hn = @hn", "n", P("@hn", hn)).ConfigureAwait(False)
            If n = "" OrElse n = "0" Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = "ไม่ได้รับยา Clozapine ใน 1 ปีที่ผ่านมา"
                Return c
            End If
            Dim rows = Await QueryAsync(
                "SELECT MAX(lh.order_date) AS last_cbc
                   FROM lab_head lh
                   LEFT OUTER JOIN lab_order lo ON lo.lab_order_number = lh.lab_order_number
                   LEFT OUTER JOIN lab_items_sub_group lisg ON lisg.lab_items_sub_group_code = lo.lab_items_sub_group_code
                  WHERE " & CodeCond(MappingCatalog.LabCbc, "lo.lab_items_code", "lisg.lab_items_sub_group_name = 'CBC + PLT. Count'") & "
                    AND lh.order_date BETWEEN (NOW() - INTERVAL 1 YEAR) AND NOW()
                    AND lh.hn = @hn",
                Function(r) DateOf(r, "last_cbc"), P("@hn", hn)).ConfigureAwait(False)
            Dim last = If(rows.Count > 0, rows(0), Nothing)
            If last.HasValue Then
                c.Status = ScreeningStatus.Done
                c.Detail = $"ตรวจ CBC ล่าสุด {ThaiDate.MediumDate(last.Value)}"
            Else
                c.Status = ScreeningStatus.Due
                c.Detail = "ผู้ป่วยเคสจิตเวช (ได้ยา Clozapine) ยังไม่ได้ตรวจ CBC ในรอบปี"
            End If
        Catch ex As Exception
            Return Unavailable(c, ex)
        End Try
        Return c
    End Function

    ''' <summary>ข้อความแจ้งเรื่อง Hb Typing (labHbTyping)</summary>
    Private Async Function CheckHbTypingAsync(hn As String) As Task(Of ScreeningCheck)
        Dim c As New ScreeningCheck With {
            .Key = "hbtyping", .Title = "Hb Typing",
            .Rule = "ข้อความแจ้งจากฟังก์ชัน labHbTyping ของ HOSxP"}
        Try
            Dim v = (Await FirstStringAsync("SELECT labHbTyping(@hn) AS r", "r", P("@hn", hn)).ConfigureAwait(False)).Trim()
            If v = "" Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = "ไม่มีข้อความแจ้ง"
            Else
                c.Status = ScreeningStatus.Notice
                c.Detail = v
            End If
        Catch ex As Exception
            Return Unavailable(c, ex)
        End Try
        Return c
    End Function

    ''' <summary>คลินิกจิตเวช — ประเมินการทำร้ายตนเอง (PsychiatricClinicCheckHurtYourself)</summary>
    Private Async Function CheckHurtYourselfAsync(hn As String, hosUser As String) As Task(Of ScreeningCheck)
        Dim c As New ScreeningCheck With {
            .Key = "psych", .Title = "คลินิกจิตเวช — ประเมินการทำร้ายตนเอง",
            .Rule = "ข้อความแจ้งจากฟังก์ชัน PsychiatricClinicCheckHurtYourself ของ HOSxP"}
        Try
            Dim v = (Await FirstStringAsync("SELECT PsychiatricClinicCheckHurtYourself(@hn, @user) AS r", "r",
                                            P("@hn", hn), P("@user", If(hosUser, ""))).ConfigureAwait(False)).Trim()
            If v = "" Then
                c.Status = ScreeningStatus.NotRequired
                c.Detail = "ไม่มีข้อความแจ้ง"
            Else
                c.Status = ScreeningStatus.Due
                c.Detail = v
            End If
        Catch ex As Exception
            Return Unavailable(c, ex)
        End Try
        Return c
    End Function

    ' classLogin.checkLoginOnComputer
    Public Function GetLoginOnComputerAsync(computerName As String) As Task(Of String) Implements IHosRepository.GetLoginOnComputerAsync
        Return FirstStringAsync("SELECT kskloginname FROM `onlineuser` WHERE 1 = 1 AND servername = UPPER(@computer) LIMIT 1",
                                "kskloginname", P("@computer", computerName))
    End Function

    ' classOccupational.sqlInsertOpdscreenOccupational
    Public Async Function SaveOccupationalScreeningAsync(vn As String, hn As String, injury As Boolean, moreSymptoms As Boolean, dustPm As Boolean, staff As String) As Task Implements IHosRepository.SaveOccupationalScreeningAsync
        Await ExecuteAsync(
            "INSERT INTO opdscreen_occupational (vn, hn, occupational_injury, have_more_symptoms, dust_pm, staff, date_time)
             VALUES (@vn, @hn, @injury, @more, @dust, @staff, NOW())",
            P("@vn", vn), P("@hn", hn),
            P("@injury", If(injury, "Y", "N")), P("@more", If(moreSymptoms, "Y", "N")), P("@dust", If(dustPm, "Y", "N")),
            P("@staff", staff)).ConfigureAwait(False)
    End Function

    ''' <summary>ทะเบียนผลคัดกรองโรคจากการทำงาน — ใหม่ในเวอร์ชัน 2026 (ของเดิมบันทึกอย่างเดียว ไม่มีหน้าดูย้อนหลัง)</summary>
    Public Async Function GetOccupationalRegistryAsync(fromDate As Date, toDate As Date, search As String, maxRows As Integer) As Task(Of List(Of OccupationalRecord)) Implements IHosRepository.GetOccupationalRegistryAsync
        Dim q = If(search, "").Trim()
        Dim sql =
            "SELECT o.date_time, o.vn, o.hn, o.occupational_injury, o.have_more_symptoms, o.dust_pm, o.staff,
                    CONCAT(p.pname, p.fname, ' ', p.lname) AS pt_name, v.age_y
               FROM opdscreen_occupational o
               LEFT OUTER JOIN patient p ON p.hn = o.hn
               LEFT OUTER JOIN vn_stat v ON v.vn = o.vn
              WHERE o.date_time >= @from AND o.date_time < @to
                AND (@q = ''
                     OR o.hn LIKE @like
                     OR o.vn LIKE @like
                     OR o.staff LIKE @like
                     OR CONCAT(p.pname, p.fname, ' ', p.lname) LIKE @like)
              ORDER BY o.date_time DESC
              LIMIT " & Math.Max(1, Math.Min(20000, maxRows)).ToString(Globalization.CultureInfo.InvariantCulture)

        Return Await QueryAsync(sql,
            Function(r) New OccupationalRecord With {
                .ScreenedAt = DateOf(r, "date_time"),
                .Vn = StrOf(r, "vn"),
                .Hn = StrOf(r, "hn"),
                .PatientName = StrOf(r, "pt_name"),
                .AgeYears = IntOf(r, "age_y"),
                .Injury = IsYes(StrOf(r, "occupational_injury")),
                .MoreSymptoms = IsYes(StrOf(r, "have_more_symptoms")),
                .DustPm = IsYes(StrOf(r, "dust_pm")),
                .Staff = StrOf(r, "staff")
            },
            P("@from", fromDate.Date), P("@to", toDate.Date.AddDays(1)),
            P("@q", q), P("@like", "%" & q & "%")).ConfigureAwait(False)
    End Function

    Private Shared Function IsYes(v As String) As Boolean
        Dim s = If(v, "").Trim()
        Return s.StartsWith("Y", StringComparison.OrdinalIgnoreCase) OrElse s = "1"
    End Function

    '──────────────────────── ล็อกอินผู้ดูแลระบบ (บัญชี HOSxP) ────────────────────────
    ' ใช้วิธีเดียวกับโปรแกรม Appoint2020 (D:\VB Project\Appoint2020)
    '   LoginForm.vb        : loginname = '...' AND passweb = md5('...')   ← ตาราง opduser
    '   classLogin.vb       : สิทธิ์แอดมิน = groupname = 'admin' OR accessright LIKE '%...%'
    '   selectFullNameStaff : SELECT name FROM opduser WHERE loginname = ...

    ''' <summary>อ่านบัญชีผู้ใช้ HOSxP โดยไม่ตรวจรหัสผ่าน</summary>
    Public Async Function GetHosUserAsync(loginName As String) As Task(Of HosUser) Implements IHosRepository.GetHosUserAsync
        Dim sec = AppConfig.Current.Security
        Dim t = SafeIdentifier(sec.UserTable, "opduser")
        Dim cLogin = SafeIdentifier(sec.LoginColumn, "loginname")
        Dim cName = SafeIdentifier(sec.NameColumn, "name")
        Dim cGroup = If(String.IsNullOrWhiteSpace(sec.GroupColumn), "", SafeIdentifier(sec.GroupColumn, ""))
        Dim cRight = If(String.IsNullOrWhiteSpace(sec.AccessRightColumn), "", SafeIdentifier(sec.AccessRightColumn, ""))

        ' HOSxP บางรุ่นอาจไม่มี groupname / accessright — ถ้าคำสั่งแรกพัง ให้ลดคอลัมน์ลงแล้วลองใหม่
        For attempt = 0 To 2
            Dim groupSel = If(attempt = 0 AndAlso cGroup <> "", "`" & cGroup & "`", "''") & " AS group_name"
            Dim rightSel = If(attempt <= 1 AndAlso cRight <> "", "`" & cRight & "`", "''") & " AS access_right"
            Dim sql = $"SELECT `{cLogin}` AS login_name, `{cName}` AS full_name, {groupSel}, {rightSel} FROM `{t}` WHERE `{cLogin}` = @u LIMIT 1"
            Try
                Dim rows = Await QueryAsync(sql,
                    Function(r) New HosUser With {
                        .LoginName = StrOf(r, "login_name"),
                        .FullName = StrOf(r, "full_name"),
                        .GroupName = StrOf(r, "group_name"),
                        .AccessRight = StrOf(r, "access_right")
                    }, P("@u", loginName)).ConfigureAwait(False)
                Dim found = rows.FirstOrDefault()
                If found IsNot Nothing Then found.IsAdmin = IsAdminUser(found)
                Return found
            Catch ex As HosQueryException
                If attempt = 2 Then Throw
            End Try
        Next
        Return Nothing
    End Function

    ''' <summary>ตรวจชื่อผู้ใช้ + รหัสผ่านกับตารางผู้ใช้ของ HOSxP</summary>
    Public Async Function AuthenticateAsync(loginName As String, password As String) As Task(Of AuthResult) Implements IHosRepository.AuthenticateAsync
        Dim sec = AppConfig.Current.Security
        Dim t = SafeIdentifier(sec.UserTable, "opduser")
        Dim cLogin = SafeIdentifier(sec.LoginColumn, "loginname")

        ' 1) มีชื่อผู้ใช้นี้หรือไม่ — แยกข้อความ "ไม่พบชื่อผู้ใช้" ออกจาก "รหัสผ่านไม่ถูกต้อง" เพื่อให้หาสาเหตุง่าย
        Dim user = Await GetHosUserAsync(loginName).ConfigureAwait(False)
        If user Is Nothing Then Return AuthResult.Fail(AuthStatus.UnknownUser)

        ' 2) ลองทุกคอลัมน์ × ทุกวิธีเข้ารหัส (HOSxP แต่ละรุ่น/แต่ละโรงพยาบาลตั้งไม่เหมือนกัน)
        Dim columns = If(sec.PasswordColumns IsNot Nothing AndAlso sec.PasswordColumns.Length > 0,
                         sec.PasswordColumns, New String() {"passweb"})
        Dim modes = If(sec.PasswordModes IsNot Nothing AndAlso sec.PasswordModes.Length > 0,
                       sec.PasswordModes, New String() {"Md5"})
        Dim usableColumns As New List(Of String)     ' คอลัมน์ที่มีจริงและมีค่าอยู่
        Dim emptyColumns As New List(Of String)      ' คอลัมน์ที่มีจริงแต่ค่าว่าง

        For Each rawCol In columns
            Dim c = SafeIdentifier(rawCol, "")
            If c = "" Then Continue For

            ' คอลัมน์นี้มีจริงไหม และของบัญชีนี้ว่างหรือเปล่า
            Dim filled As Integer? = Nothing
            Try
                Dim probe = Await QueryAsync($"SELECT LENGTH(TRIM(COALESCE(`{c}`, ''))) AS n FROM `{t}` WHERE `{cLogin}` = @u LIMIT 1",
                                             Function(r) IntOf(r, "n"), P("@u", loginName)).ConfigureAwait(False)
                filled = If(probe.Count > 0, probe(0), Nothing)
            Catch ex As HosQueryException
                Continue For        ' ไม่มีคอลัมน์นี้ในตาราง
            End Try
            If Not filled.HasValue OrElse filled.Value = 0 Then
                emptyColumns.Add(c)
                Continue For
            End If
            usableColumns.Add(c)

            For Each mode In modes
                Dim expr = PasswordExpression(mode, c)
                If expr = "" Then Continue For
                Try
                    Dim rows = Await QueryAsync($"SELECT `{cLogin}` AS login_name FROM `{t}` WHERE `{cLogin}` = @u AND {expr} LIMIT 1",
                                                Function(r) StrOf(r, "login_name"),
                                                P("@u", loginName), P("@p", password)).ConfigureAwait(False)
                    If rows.Count > 0 Then
                        user.IsAdmin = IsAdminUser(user)
                        If Not user.IsAdmin Then Return AuthResult.Fail(AuthStatus.NotAdmin, user.GroupName, user)
                        Return AuthResult.Ok(user)
                    End If
                Catch ex As HosQueryException
                    ' ฟังก์ชันที่ MySQL รุ่นนั้นไม่รองรับ (เช่น PASSWORD() ใน MySQL 8) → ลองวิธีถัดไป
                End Try
            Next
        Next

        ' 3) ไม่มีคอลัมน์ไหนที่ตั้งรหัสผ่านไว้เลย → บอกให้ชัดว่าต้องไปตั้งใน HOSxP
        If usableColumns.Count = 0 Then
            Return AuthResult.Fail(AuthStatus.PasswordNotSet, String.Join(", ", emptyColumns), user)
        End If
        Return AuthResult.Fail(AuthStatus.WrongPassword, String.Join(", ", usableColumns), user)
    End Function


    ''' <summary>groupname อยู่ในกลุ่มแอดมิน / อยู่ใน AdminLogins / accessright มีคำที่กำหนด</summary>
    Private Shared Function IsAdminUser(u As HosUser) As Boolean
        Dim sec = AppConfig.Current.Security
        If sec.IsAdminLogin(u.LoginName) Then Return True
        If sec.IsAdminGroup(u.GroupName) Then Return True
        Dim keyword = If(sec.AccessRightKeyword, "").Trim()
        If keyword <> "" AndAlso If(u.AccessRight, "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
        Return False
    End Function

    ''' <summary>นิพจน์เทียบรหัสผ่าน (@p = รหัสผ่านที่ผู้ใช้กรอก)</summary>
    Private Shared Function PasswordExpression(mode As String, passColumn As String) As String
        Dim c = "`" & passColumn & "`"
        Select Case If(mode, "").Trim().ToUpperInvariant()
            Case "MD5" : Return c & " = MD5(@p)"
            Case "PLAIN" : Return c & " = @p"
            Case "SHA1" : Return c & " = SHA1(@p)"
            Case "MYSQLPASSWORD" : Return c & " = PASSWORD(@p)"
            Case "ENCODEBMS" : Return c & " = ENCODE(@p, 'bms')"
            Case "ENCODEHOS" : Return c & " = ENCODE(@p, 'hos')"
            Case Else : Return ""
        End Select
    End Function

    ''' <summary>อนุญาตเฉพาะชื่อตาราง/คอลัมน์ที่เป็นตัวอักษร ตัวเลข และ _ (ค่ามาจากไฟล์ตั้งค่า ไม่ใช่จากผู้ใช้)</summary>
    Private Shared Function SafeIdentifier(value As String, fallback As String) As String
        Dim s = If(value, "").Trim()
        If s = "" Then Return fallback
        For Each ch In s
            If Not (Char.IsLetterOrDigit(ch) OrElse ch = "_"c) Then Return fallback
        Next
        Return s
    End Function

End Class
