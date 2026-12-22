''' <summary>ชนิดของสิ่งที่ตรวจในฐานข้อมูล</summary>
Public Enum DbObjectKind
    ''' <summary>ตารางในฐานข้อมูลที่เชื่อมต่ออยู่</summary>
    Table
    ''' <summary>ฐานข้อมูลอื่นบนเซิร์ฟเวอร์เดียวกัน (เช่น hosxp_gateway)</summary>
    Schema
    ''' <summary>ฟังก์ชัน / โพรซีเยอร์ของ HOSxP</summary>
    Routine
End Enum

''' <summary>ใครเป็นเจ้าของสิ่งนั้น — ตัดสินว่าโปรแกรมนี้มีสิทธิ์แก้ไขหรือไม่</summary>
Public Enum DbObjectOwner
    ''' <summary>
    ''' ของ HOSxP เอง — ตรวจอย่างเดียว ห้ามสร้างหรือแก้เด็ดขาด
    ''' ถ้าไม่มีแปลว่าต่อผิดฐานข้อมูล หรือ HOSxP คนละรุ่น ต้องให้ผู้ดูแลระบบจัดการ
    ''' </summary>
    Hosxp
    ''' <summary>
    ''' ตารางเสริมที่โรงพยาบาลสร้างให้ระบบคัดกรองใช้ ไม่ใช่ของมาตรฐาน HOSxP
    ''' โปรแกรมสร้างใหม่หรือเติมคอลัมน์ที่ขาดให้ได้
    ''' </summary>
    App
End Enum

''' <summary>คอลัมน์ที่ต้องมี — Definition ใช้ตอน ALTER TABLE ADD COLUMN (เฉพาะตารางของ App)</summary>
Public Class DbColumnSpec
    Public Sub New(name As String, definition As String)
        Me.Name = name
        Me.Definition = definition
    End Sub

    Public Property Name As String
    Public Property Definition As String
End Class

''' <summary>1 รายการที่ระบบต้องใช้</summary>
Public Class DbObjectSpec
    Public Property Name As String = ""
    Public Property Kind As DbObjectKind = DbObjectKind.Table
    Public Property Owner As DbObjectOwner = DbObjectOwner.Hosxp
    ''' <summary>ใช้ทำอะไร — แสดงให้ผู้ดูแลระบบรู้ว่าถ้าขาดแล้วหน้าไหนจะใช้ไม่ได้</summary>
    Public Property Purpose As String = ""
    Public Property Columns As New List(Of DbColumnSpec)
    ''' <summary>คำสั่งสร้าง (เฉพาะของ App) — Nothing = สร้างเองไม่ได้</summary>
    Public Property CreateSql As String

    Public ReadOnly Property CanFix As Boolean
        Get
            Return Owner = DbObjectOwner.App AndAlso Kind = DbObjectKind.Table
        End Get
    End Property

    Public ReadOnly Property KindText As String
        Get
            Select Case Kind
                Case DbObjectKind.Schema : Return "ฐานข้อมูล"
                Case DbObjectKind.Routine : Return "ฟังก์ชัน"
                Case Else : Return "ตาราง"
            End Select
        End Get
    End Property
End Class

''' <summary>
''' รายการตาราง / ฟังก์ชัน ที่ ScphNotify ต้องใช้ทั้งหมด
'''
''' แบ่งเป็นสองพวกชัดเจน
'''   Hosxp : ของ HOSxP — ตรวจอย่างเดียว ถ้าไม่มีให้แจ้งผู้ดูแลระบบ โปรแกรมไม่แตะต้อง
'''           เพราะการไปสร้างหรือแก้ตารางของ HOSxP เองเสี่ยงทำระบบโรงพยาบาลพัง
'''   App   : ตารางเสริมของระบบคัดกรอง — สร้างใหม่หรือเติมคอลัมน์ที่ขาดให้ได้
'''
''' คอลัมน์ที่ระบุไว้คือคอลัมน์ที่โค้ดอ้างถึงจริง ไม่ใช่ทั้งตาราง
''' ตาราง HOSxP บางตัวมีหลายสิบคอลัมน์ ตรวจทั้งหมดจะได้แต่สัญญาณรบกวน
''' </summary>
Public NotInheritable Class DbSchemaSpec

    Private Sub New()
    End Sub

    Private Shared Function T(name As String, purpose As String, ParamArray columns As String()) As DbObjectSpec
        Dim spec As New DbObjectSpec With {
            .Name = name, .Kind = DbObjectKind.Table, .Owner = DbObjectOwner.Hosxp, .Purpose = purpose}
        For Each c In columns
            spec.Columns.Add(New DbColumnSpec(c, ""))
        Next
        Return spec
    End Function

    Private Shared Function R(name As String, purpose As String) As DbObjectSpec
        Return New DbObjectSpec With {
            .Name = name, .Kind = DbObjectKind.Routine, .Owner = DbObjectOwner.Hosxp, .Purpose = purpose}
    End Function

    Private Shared Function S(name As String, purpose As String) As DbObjectSpec
        Return New DbObjectSpec With {
            .Name = name, .Kind = DbObjectKind.Schema, .Owner = DbObjectOwner.Hosxp, .Purpose = purpose}
    End Function

    Public Shared Function All() As List(Of DbObjectSpec)
        Dim list As New List(Of DbObjectSpec)

        '──────── ตารางของ HOSxP (ตรวจอย่างเดียว) ────────
        list.Add(T("patient", "ข้อมูลผู้ป่วย — ชื่อ HN เลขบัตร วันเกิด",
                   "hn", "cid", "pname", "fname", "lname", "birthday"))
        list.Add(T("ovst", "การมารับบริการ — ใช้หาวันที่มาล่าสุดและ VN ของวันนี้",
                   "vn", "hn", "vstdate"))
        list.Add(T("vn_stat", "ข้อมูลสรุปรายครั้ง — ใช้ดึงอายุผู้ป่วย", "vn", "hn", "age_y"))
        list.Add(T("vn_lock", "การเรียกผู้ป่วย (ล็อก VN) ที่เครื่อง — หัวใจของการแจ้งเตือนอัตโนมัติ",
                   "vn", "lock_computer"))
        list.Add(T("opdscreen", "จุดคัดกรอง — น้ำหนัก ความดัน ชีพจร (ใช้ใน CVD Risk และ HD/CAPD Care)",
                   "vn", "bw", "bps", "bpd", "pulse"))
        list.Add(T("ovstdiag", "การวินิจฉัย — ใช้ตรวจว่าเป็นเบาหวาน/ความดัน", "hn", "icd10", "vstdate"))
        list.Add(T("lab_head", "ใบสั่ง LAB", "lab_order_number", "hn", "report_date"))
        list.Add(T("lab_order", "ผล LAB รายรายการ — ใช้ทุกหน้าที่เกี่ยวกับ LAB",
                   "lab_order_number", "lab_items_name_ref", "lab_order_result", "lab_items_code"))
        list.Add(T("lab_items", "รายการตรวจ LAB — ใช้ค้นหาชื่อรายการและ eGFR · provis_labcode = รหัส LABTEST ใช้คัดกรองไวรัสตับอักเสบ บี/ซี (ไม่มีจะจับจากชื่อแทน)",
                   "lab_items_code", "lab_items_name", "provis_labcode"))
        list.Add(T("lab_items_sub_group", "กลุ่มย่อยของรายการ LAB — ใช้จัดกลุ่มในรายงาน",
                   "lab_items_sub_group_code", "lab_items_sub_group_name"))
        list.Add(T("opitemrece", "รายการค่าบริการ — ใช้หาผู้ป่วยฟอกไต (HD/CAPD) และรายการยา",
                   "hn", "icode", "vstdate"))
        list.Add(T("nondrugitems", "รายการที่ไม่ใช่ยา — ใช้จับคำว่า Hemodialysis / CAPD", "icode", "name"))
        list.Add(T("drugitems", "รายการยา — ใช้ในหน้า HD/CAPD Care", "icode", "name"))
        list.Add(T("clinicmember", "ทะเบียนสมาชิกคลินิก — ใช้ตรวจว่าลงทะเบียนคลินิก DM/HT แล้วหรือยัง", "hn", "clinic"))
        list.Add(T("clinic_visit", "การมาตามคลินิก — ใช้คำนวณ CVD Risk", "vn"))
        list.Add(T("oapp", "นัดครั้งถัดไป", "hn", "nextdate", "depcode"))
        list.Add(T("icd_tb_screen_cxr", "ICD10 ที่ต้องคัดกรอง Chest X-Ray (ตารางที่โรงพยาบาลสร้างเอง) — หน้าที่ต้องคัดกรองในปี", "icd10"))
        list.Add(T("hr_person", "ทะเบียนบุคลากร — เกณฑ์บุคลากรสาธารณสุขของการคัดกรอง Chest X-Ray", "HR_CID", "HR_STATUS_ID"))
        list.Add(T("xray_report", "ผลอ่าน X-Ray — ใช้ดูว่าถ่าย Chest X-Ray แล้วในปีงบนี้หรือยัง", "xn", "hn", "xray_items_code", "report_date"))
        list.Add(T("xray_items", "รายการ X-Ray — ใช้หารายการที่ชื่อมีคำว่า Chest", "xray_items_code", "xray_items_name"))
        list.Add(T("app_storage", "ค่าตั้งค่าของโปรแกรมแยกตามเครื่อง (หน้าตั้งค่า)",
                   "app_storage_id", "computer_name", "storage_section", "storage_key", "storage_value"))
        list.Add(T("opduser", "บัญชีผู้ใช้ HOSxP — ใช้ล็อกอินผู้ดูแลระบบก่อนเข้าหน้าตั้งค่าฐานข้อมูล",
                   "loginname", "name", "passweb"))
        list.Add(T("onlineuser", "ผู้ใช้ที่ล็อกอิน HOSxP อยู่บนเครื่อง — ใช้ปุ่มเข้าด้วยบัญชี HOSxP",
                   "kskloginname", "servername", "department"))
        list.Add(T("kskdepartment", "แผนก — ใช้จับคู่เครื่องกับแผนกที่คัดกรองโรคจากการทำงาน",
                   "department", "depcode"))
        list.Add(T("sys_var", "ค่าระบบของ HOSxP — ใช้อ่านรหัสคลินิก", "sys_name", "sys_value"))

        '──────── ฐานข้อมูลอื่น ────────
        list.Add(S("hosxp_gateway", "ฐานข้อมูลผลแล็บจากเครื่องตรวจ — ใช้แสดงธงค่าผิดปกติในหน้าผล LAB"))

        '──────── ฟังก์ชันของ HOSxP ────────
        list.Add(R("ThaiCVRiskCal", "คำนวณคะแนนความเสี่ยงโรคหัวใจและหลอดเลือด — หน้า CVD Risk"))
        list.Add(R("HtDmCheckLabComplete", "ตรวจคัดกรอง ตา ไต เท้า — หน้า Medical Care"))
        list.Add(R("YearBudgetString", "ปีงบประมาณ — หน้าที่ต้องคัดกรองในปี (ไม่มีจะคำนวณเอง)"))
        list.Add(R("labHbTyping", "ข้อความแจ้ง Hb Typing — หน้าที่ต้องคัดกรองในปี"))
        list.Add(R("PsychiatricClinicCheckHurtYourself", "คลินิกจิตเวช ประเมินการทำร้ายตนเอง — หน้าที่ต้องคัดกรองในปี"))
        list.Add(R("ThaiDateShort", "แปลงวันที่เป็นรูปแบบไทยแบบย่อ"))
        list.Add(R("get_serialnumber", "ขอเลขลำดับถัดไปของตาราง — ใช้ตอนบันทึกค่าตั้งค่าลง app_storage"))

        '──────── ตารางเสริมของระบบคัดกรอง (สร้าง/ปรับให้ได้) ────────
        Dim occ As New DbObjectSpec With {
            .Name = "opdscreen_occupational",
            .Kind = DbObjectKind.Table,
            .Owner = DbObjectOwner.App,
            .Purpose = "บันทึกผลคัดกรองโรคจากการทำงานและ PM2.5 (ไม่ใช่ตารางมาตรฐานของ HOSxP)"}
        occ.Columns.Add(New DbColumnSpec("vn", "VARCHAR(25) NOT NULL DEFAULT ''"))
        occ.Columns.Add(New DbColumnSpec("hn", "VARCHAR(25) NOT NULL DEFAULT ''"))
        occ.Columns.Add(New DbColumnSpec("occupational_injury", "CHAR(1) NOT NULL DEFAULT 'N'"))
        occ.Columns.Add(New DbColumnSpec("have_more_symptoms", "CHAR(1) NOT NULL DEFAULT 'N'"))
        occ.Columns.Add(New DbColumnSpec("dust_pm", "CHAR(1) NOT NULL DEFAULT 'N'"))
        occ.Columns.Add(New DbColumnSpec("staff", "VARCHAR(50) NULL"))
        occ.Columns.Add(New DbColumnSpec("date_time", "DATETIME NULL"))
        occ.CreateSql =
            "CREATE TABLE IF NOT EXISTS `opdscreen_occupational` (" & vbLf &
            "  `opdscreen_occupational_id` INT(11) NOT NULL AUTO_INCREMENT," & vbLf &
            "  `vn` VARCHAR(25) NOT NULL DEFAULT ''," & vbLf &
            "  `hn` VARCHAR(25) NOT NULL DEFAULT ''," & vbLf &
            "  `occupational_injury` CHAR(1) NOT NULL DEFAULT 'N'," & vbLf &
            "  `have_more_symptoms` CHAR(1) NOT NULL DEFAULT 'N'," & vbLf &
            "  `dust_pm` CHAR(1) NOT NULL DEFAULT 'N'," & vbLf &
            "  `staff` VARCHAR(50) NULL," & vbLf &
            "  `date_time` DATETIME NULL," & vbLf &
            "  PRIMARY KEY (`opdscreen_occupational_id`)," & vbLf &
            "  KEY `idx_occ_vn` (`vn`)," & vbLf &
            "  KEY `idx_occ_hn` (`hn`)," & vbLf &
            "  KEY `idx_occ_date` (`date_time`)" & vbLf &
            ") ENGINE=InnoDB DEFAULT CHARSET=tis620"
        list.Add(occ)

        Dim dep As New DbObjectSpec With {
            .Name = "depcode_occupational",
            .Kind = DbObjectKind.Table,
            .Owner = DbObjectOwner.App,
            .Purpose = "กำหนดว่าแผนกไหนต้องเด้งหน้าคัดกรองโรคจากการทำงาน (show_screen = 'Y')"}
        dep.Columns.Add(New DbColumnSpec("depcode", "VARCHAR(10) NOT NULL DEFAULT ''"))
        dep.Columns.Add(New DbColumnSpec("show_screen", "CHAR(1) NOT NULL DEFAULT 'N'"))
        dep.CreateSql =
            "CREATE TABLE IF NOT EXISTS `depcode_occupational` (" & vbLf &
            "  `depcode` VARCHAR(10) NOT NULL DEFAULT ''," & vbLf &
            "  `show_screen` CHAR(1) NOT NULL DEFAULT 'N'," & vbLf &
            "  PRIMARY KEY (`depcode`)" & vbLf &
            ") ENGINE=InnoDB DEFAULT CHARSET=tis620"
        list.Add(dep)
        list.Add(CodeMappingTable())

        Return list
    End Function

    ''' <summary>ตารางจับคู่รหัสของโรงพยาบาล (หน้า "จับคู่รหัส") — 1 แถว = รหัส 1 รายการของหัวข้อ map_key</summary>
    Public Shared Function CodeMappingTable() As DbObjectSpec
        Dim map As New DbObjectSpec With {
            .Name = "scph_notify_mapping",
            .Kind = DbObjectKind.Table,
            .Owner = DbObjectOwner.App,
            .Purpose = "จับคู่รหัส LAB / ยา / คลินิก / ค่าบริการ / ICD10 / สิทธิ ของโรงพยาบาล (ไม่มี = ใช้ค่าเริ่มต้นของโปรแกรม)"}
        map.Columns.Add(New DbColumnSpec("map_key", "VARCHAR(40) NOT NULL DEFAULT ''"))
        map.Columns.Add(New DbColumnSpec("item_code", "VARCHAR(30) NOT NULL DEFAULT ''"))
        map.Columns.Add(New DbColumnSpec("item_name", "VARCHAR(250) NULL"))
        map.Columns.Add(New DbColumnSpec("updated_by", "VARCHAR(50) NULL"))
        map.Columns.Add(New DbColumnSpec("updated_at", "DATETIME NULL"))
        map.CreateSql =
            "CREATE TABLE IF NOT EXISTS `scph_notify_mapping` (" & vbLf &
            "  `map_key` VARCHAR(40) NOT NULL DEFAULT ''," & vbLf &
            "  `item_code` VARCHAR(30) NOT NULL DEFAULT ''," & vbLf &
            "  `item_name` VARCHAR(250) NULL," & vbLf &
            "  `updated_by` VARCHAR(50) NULL," & vbLf &
            "  `updated_at` DATETIME NULL," & vbLf &
            "  PRIMARY KEY (`map_key`, `item_code`)" & vbLf &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8"
        Return map
    End Function

End Class

''' <summary>สถานะของแต่ละรายการหลังตรวจ</summary>
Public Enum DbCheckStatus
    ''' <summary>ครบถ้วน</summary>
    Ok
    ''' <summary>มีตารางแต่คอลัมน์ไม่ครบ</summary>
    MissingColumns
    ''' <summary>ไม่พบเลย</summary>
    Missing
    ''' <summary>ตรวจไม่ได้ (สิทธิ์ไม่พอ / คำสั่งผิดพลาด)</summary>
    Unknown
End Enum

''' <summary>ผลตรวจ 1 รายการ</summary>
Public Class DbCheckResult
    Public Property Spec As DbObjectSpec
    Public Property Status As DbCheckStatus = DbCheckStatus.Unknown
    Public Property MissingColumns As New List(Of DbColumnSpec)
    Public Property Detail As String = ""

    Public ReadOnly Property StatusText As String
        Get
            Select Case Status
                Case DbCheckStatus.Ok : Return "ครบ"
                Case DbCheckStatus.MissingColumns : Return $"ขาด {MissingColumns.Count} คอลัมน์"
                Case DbCheckStatus.Missing : Return "ไม่พบ"
                Case Else : Return "ตรวจไม่ได้"
            End Select
        End Get
    End Property

    Public ReadOnly Property Level As AlertLevel
        Get
            Select Case Status
                Case DbCheckStatus.Ok : Return AlertLevel.Success
                Case DbCheckStatus.MissingColumns : Return AlertLevel.Warning
                Case DbCheckStatus.Missing : Return AlertLevel.Danger
                Case Else : Return AlertLevel.Neutral
            End Select
        End Get
    End Property

    ''' <summary>โปรแกรมแก้ให้เองได้ไหม (เฉพาะตารางเสริมของระบบคัดกรอง)</summary>
    Public ReadOnly Property Fixable As Boolean
        Get
            If Spec Is Nothing OrElse Not Spec.CanFix Then Return False
            Return Status = DbCheckStatus.Missing OrElse Status = DbCheckStatus.MissingColumns
        End Get
    End Property

    ''' <summary>คำสั่ง SQL ที่จะใช้แก้รายการนี้ ("" = ไม่มี/แก้เองไม่ได้)</summary>
    Public Function FixSql() As String
        If Spec Is Nothing Then Return ""
        Select Case Status
            Case DbCheckStatus.Missing
                If Spec.CanFix Then Return If(Spec.CreateSql, "") & ";"
            Case DbCheckStatus.MissingColumns
                If Not Spec.CanFix Then Return ""
                Dim parts = MissingColumns.
                    Where(Function(c) Not String.IsNullOrWhiteSpace(c.Definition)).
                    Select(Function(c) $"ADD COLUMN `{c.Name}` {c.Definition}").ToList()
                If parts.Count = 0 Then Return ""
                Return $"ALTER TABLE `{Spec.Name}`" & vbLf & "  " & String.Join("," & vbLf & "  ", parts) & ";"
        End Select
        Return ""
    End Function
End Class
