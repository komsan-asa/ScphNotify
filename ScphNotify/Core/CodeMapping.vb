Imports System.Text.RegularExpressions

''' <summary>
''' จับคู่รหัส (mapping) — เพิ่ม 22 ธ.ค. 2569
''' โรงพยาบาลแต่ละแห่งใช้รหัส LAB / ยา / คลินิก / ค่าบริการไม่ตรงกัน จึงให้ผู้ดูแลจับคู่เองที่หน้า "จับคู่รหัส"
''' เก็บในตาราง scph_notify_mapping ของฐาน HOSxP (ใช้ร่วมกันทุกเครื่อง)
''' เรื่องที่ยังไม่ได้จับคู่ = ใช้ค่าเริ่มต้นเดิมของโปรแกรม (ชื่อรายการ / รหัสเดิม) โรงพยาบาลที่ใช้อยู่จึงทำงานเหมือนเดิม
''' </summary>
Public Enum MapGroup
    Lab
    Drug
    Clinic
    NonDrug
    Icd10
    Pttype
End Enum

''' <summary>รายการ 1 รหัสที่จับคู่ไว้ (รหัสของโรงพยาบาล + ชื่อไว้ดู)</summary>
Public NotInheritable Class MapItem
    Public Property Code As String = ""
    Public Property Name As String = ""

    Public Overrides Function ToString() As String
        Return If(Name = "", Code, Code & "  " & Name)
    End Function
End Class

''' <summary>หัวข้อที่จับคู่ได้ 1 เรื่อง</summary>
Public NotInheritable Class MapDefinition
    Public Sub New(key As String, group As MapGroup, title As String, usedIn As String, defaultText As String)
        Me.Key = key
        Me.Group = group
        Me.Title = title
        Me.UsedIn = usedIn
        Me.DefaultText = defaultText
    End Sub

    Public ReadOnly Property Key As String
    Public ReadOnly Property Group As MapGroup
    Public ReadOnly Property Title As String
    ''' <summary>ใช้ที่หน้าจอ / การแจ้งเตือนไหน</summary>
    Public ReadOnly Property UsedIn As String
    ''' <summary>ทำงานอย่างไรเมื่อยังไม่ได้จับคู่</summary>
    Public ReadOnly Property DefaultText As String
End Class

''' <summary>รายการหัวข้อทั้งหมดที่จับคู่ได้</summary>
Public NotInheritable Class MappingCatalog

    Private Sub New()
    End Sub

    '── LAB (lab_items.lab_items_code) ──
    Public Const LabHbA1c As String = "lab.hba1c"
    Public Const LabFbs As String = "lab.fbs"
    Public Const LabMalb As String = "lab.malb"
    Public Const LabChol As String = "lab.chol"
    Public Const LabLdl As String = "lab.ldl"
    Public Const LabHdl As String = "lab.hdl"
    Public Const LabTg As String = "lab.tg"
    Public Const LabCreatinine As String = "lab.creatinine"
    Public Const LabEgfr As String = "lab.egfr"
    Public Const LabPotassium As String = "lab.k"
    Public Const LabFerritin As String = "lab.ferritin"
    Public Const LabHbsAg As String = "lab.hbsag"
    Public Const LabAntiHcv As String = "lab.antihcv"
    Public Const LabHbvConfirm As String = "lab.hbv_confirm"
    Public Const LabHcvConfirm As String = "lab.hcv_confirm"
    Public Const LabCbc As String = "lab.cbc"
    '── ยา (drugitems.icode) ──
    Public Const DrugDm As String = "drug.dm"
    Public Const DrugClozapine As String = "drug.clozapine"
    Public Const DrugQualify04 As String = "drug.qualify04"
    '── คลินิก (clinic.clinic) ──
    Public Const ClinicDm As String = "clinic.dm"
    Public Const ClinicHt As String = "clinic.ht"
    Public Const ClinicRemission As String = "clinic.remission"
    '── ค่าบริการ (nondrugitems.icode) ──
    Public Const NonDrugHd As String = "nondrug.hd"
    Public Const NonDrugCapd As String = "nondrug.capd"
    '── ICD10 (ขึ้นต้นด้วย) ──
    Public Const IcdDm As String = "icd.dm"
    Public Const IcdHt As String = "icd.ht"
    Public Const IcdHiv As String = "icd.hiv"
    Public Const IcdImmuno As String = "icd.immuno"
    Public Const IcdSubstance As String = "icd.substance"
    Public Const IcdTbContact As String = "icd.tb_contact"
    Public Const IcdHbvChronic As String = "icd.hbv_chronic"
    Public Const IcdHcvChronic As String = "icd.hcv_chronic"
    '── สิทธิการรักษา (pttype.pttype) ──
    Public Const PttypePrisoner As String = "pttype.prisoner"

    ''' <summary>LAB ที่หน้า LAB โรค NCD ใช้</summary>
    Public Shared ReadOnly NcdLabKeys As String() = {LabFbs, LabHbA1c, LabMalb, LabChol, LabLdl, LabHdl, LabTg, LabCreatinine, LabEgfr, LabPotassium}

    Private Shared ReadOnly _all As New List(Of MapDefinition) From {
        New MapDefinition(LabHbA1c, MapGroup.Lab, "HbA1C", "DM Remission · เกณฑ์ DM ข้อ 1 · LAB โรค NCD", "ชื่อ LAB มีคำว่า HbA1C หรือ Glyco"),
        New MapDefinition(LabFbs, MapGroup.Lab, "FBS / น้ำตาลในเลือด", "LAB โรค NCD", "ชื่อ LAB ขึ้นต้นด้วย FBS, Fasting, Blood sugar, Glucose (ไม่นับของ urine)"),
        New MapDefinition(LabMalb, MapGroup.Lab, "Urine microalbumin", "LAB โรค NCD", "ชื่อ LAB มีคำว่า malb, Micro alb, UACR"),
        New MapDefinition(LabChol, MapGroup.Lab, "Cholesterol", "LAB โรค NCD", "ชื่อ LAB มีคำว่า Cholesterol (ไม่นับ LDL / HDL)"),
        New MapDefinition(LabLdl, MapGroup.Lab, "LDL", "LAB โรค NCD", "ชื่อ LAB มีคำว่า LDL (ไม่นับ VLDL)"),
        New MapDefinition(LabHdl, MapGroup.Lab, "HDL", "LAB โรค NCD", "ชื่อ LAB มีคำว่า HDL"),
        New MapDefinition(LabTg, MapGroup.Lab, "Triglyceride", "LAB โรค NCD", "ชื่อ LAB Triglyceride หรือ TG"),
        New MapDefinition(LabCreatinine, MapGroup.Lab, "Creatinine (เลือด)", "LAB โรค NCD", "รหัส LAB 1808 หรือชื่อ Creatinine"),
        New MapDefinition(LabEgfr, MapGroup.Lab, "eGFR", "Medical care (eGFR < 60) · เกณฑ์ DM ข้อ 2 · LAB โรค NCD", "ชื่อ LAB = eGFR"),
        New MapDefinition(LabPotassium, MapGroup.Lab, "Potassium", "LAB โรค NCD", "ชื่อ LAB Potassium หรือ K"),
        New MapDefinition(LabFerritin, MapGroup.Lab, "Ferritin", "Medical care", "ชื่อ LAB มีคำว่า Ferritin"),
        New MapDefinition(LabHbsAg, MapGroup.Lab, "HBsAg (คัดกรอง HBV)", "การแจ้งเตือน: ไวรัสตับอักเสบบี", "รหัส LABTEST 0746299 (lab_items.provis_labcode) หรือชื่อ HBsAg"),
        New MapDefinition(LabAntiHcv, MapGroup.Lab, "Anti-HCV (คัดกรอง HCV)", "การแจ้งเตือน: ไวรัสตับอักเสบซี", "รหัส LABTEST 0741699 หรือชื่อ Anti-HCV / HCV Ab"),
        New MapDefinition(LabHbvConfirm, MapGroup.Lab, "ตรวจยืนยัน HBV (viral load / HBeAg)", "การแจ้งเตือน: ไวรัสตับอักเสบบี", "รหัส LABTEST 0749303, 0746298 หรือชื่อ HBV viral load / DNA / HBeAg"),
        New MapDefinition(LabHcvConfirm, MapGroup.Lab, "ตรวจยืนยัน HCV (RNA / viral load / core Ag)", "การแจ้งเตือน: ไวรัสตับอักเสบซี", "รหัส LABTEST 0749103, 0749302, 0749305 หรือชื่อ HCV RNA / viral load / core Ag"),
        New MapDefinition(LabCbc, MapGroup.Lab, "CBC (ผู้ได้ยา Clozapine)", "การแจ้งเตือน: ยา Clozapine", "LAB กลุ่มย่อยชื่อ ""CBC + PLT. Count"""),
        New MapDefinition(DrugDm, MapGroup.Drug, "ยาเบาหวาน", "การแจ้งเตือน: DM Remission (หยุดยาได้หมด)", "ชื่อยา / generic มี metformin, glipizide, gliclazide, -gliptin, -gliflozin, insulin ฯลฯ"),
        New MapDefinition(DrugClozapine, MapGroup.Drug, "Clozapine", "การแจ้งเตือน: ยา Clozapine", "generic_name = CLOZAPINE"),
        New MapDefinition(DrugQualify04, MapGroup.Drug, "ยาเกณฑ์ DM ข้อ 4", "Medical care (เกณฑ์ DM ข้อ 4)", "ชื่อยา TELMISARTAN, Manidipine, ATORVASTATIN, CARVEDILOL, BISOPROLOL, Gliclazide, Vildagliptin, HUMULIN, INSULIN GARGINE, dapagliflozin"),
        New MapDefinition(ClinicDm, MapGroup.Clinic, "คลินิกเบาหวาน (DM)", "DM Remission · คลินิกเบาหวาน/ความดัน · Medical care", "รหัส 011 (Medical care ใช้ dm_clinic_code ของ HOSxP)"),
        New MapDefinition(ClinicHt, MapGroup.Clinic, "คลินิกความดัน (HT)", "คลินิกเบาหวาน/ความดัน · Medical care", "รหัส 012 (Medical care ใช้ ht_clinic_code ของ HOSxP)"),
        New MapDefinition(ClinicRemission, MapGroup.Clinic, "คลินิก NCDs Remission", "การแจ้งเตือน: DM Remission (ลงทะเบียนแล้ว)", "รหัส 071"),
        New MapDefinition(NonDrugHd, MapGroup.NonDrug, "ค่าบริการฟอกเลือด (HD)", "Medical care (Case HD) · HD/CAPD Care", "ชื่อรายการมีคำค้น HD ในหน้าตั้งค่า (Hemodialysis, ฟอกเลือด, ไตเทียม)"),
        New MapDefinition(NonDrugCapd, MapGroup.NonDrug, "ค่าบริการล้างไตทางช่องท้อง (CAPD/PD)", "Medical care (Case CAPD) · HD/CAPD Care", "ชื่อรายการมีคำค้น PD ในหน้าตั้งค่า (CAPD, APD, Peritoneal)"),
        New MapDefinition(IcdDm, MapGroup.Icd10, "วินิจฉัยเบาหวาน", "Medical care · เกณฑ์ DM ข้อ 1", "E11–E14 (รหัสย่อย 1–9)"),
        New MapDefinition(IcdHt, MapGroup.Icd10, "วินิจฉัยความดันโลหิตสูง", "Medical care", "I10"),
        New MapDefinition(IcdHiv, MapGroup.Icd10, "ผู้ติดเชื้อ HIV", "การแจ้งเตือน: Chest X-Ray, HCV", "B20–B24"),
        New MapDefinition(IcdImmuno, MapGroup.Icd10, "ภูมิคุ้มกันบกพร่อง / โรคภูมิต้านตนเอง", "การแจ้งเตือน: Chest X-Ray", "R75, D8x, M32, M34, M05, M06"),
        New MapDefinition(IcdSubstance, MapGroup.Icd10, "ใช้สารเสพติด / สุรา", "การแจ้งเตือน: Chest X-Ray, HCV", "F10–F19 (HCV ใช้ F11–F19)"),
        New MapDefinition(IcdTbContact, MapGroup.Icd10, "ผู้สัมผัส / คัดกรองวัณโรค", "การแจ้งเตือน: Chest X-Ray", "Z201, Z111, Z030"),
        New MapDefinition(IcdHbvChronic, MapGroup.Icd10, "ตับอักเสบบีเรื้อรัง", "การแจ้งเตือน: HBV (ไม่ต้องคัดกรอง)", "B180, B181"),
        New MapDefinition(IcdHcvChronic, MapGroup.Icd10, "ตับอักเสบซีเรื้อรัง", "การแจ้งเตือน: HCV (ไม่ต้องคัดกรอง)", "B182"),
        New MapDefinition(PttypePrisoner, MapGroup.Pttype, "สิทธิผู้ต้องขัง", "การแจ้งเตือน: Chest X-Ray, HCV", "ชื่อสิทธิมีคำว่า ""ขัง""")}

    Public Shared ReadOnly Property All As IReadOnlyList(Of MapDefinition)
        Get
            Return _all
        End Get
    End Property

    Public Shared Function Find(key As String) As MapDefinition
        Return _all.FirstOrDefault(Function(d) d.Key = key)
    End Function

    Public Shared Function GroupTitle(g As MapGroup) As String
        Select Case g
            Case MapGroup.Lab : Return "LAB"
            Case MapGroup.Drug : Return "ยา"
            Case MapGroup.Clinic : Return "คลินิก"
            Case MapGroup.NonDrug : Return "ค่าบริการ"
            Case MapGroup.Icd10 : Return "ICD10"
            Case MapGroup.Pttype : Return "สิทธิการรักษา"
            Case Else : Return g.ToString()
        End Select
    End Function

    ''' <summary>ตารางต้นทางของ HOSxP ที่ใช้เลือกรายการ (แสดงในหน้าจอ)</summary>
    Public Shared Function SourceText(g As MapGroup) As String
        Select Case g
            Case MapGroup.Lab : Return "lab_items (รหัส lab_items_code)"
            Case MapGroup.Drug : Return "drugitems (รหัส icode)"
            Case MapGroup.Clinic : Return "clinic (รหัส clinic)"
            Case MapGroup.NonDrug : Return "nondrugitems (รหัส icode)"
            Case MapGroup.Icd10 : Return "icd101 (รหัสขึ้นต้นด้วย — เช่น E11 = E110 ถึง E119)"
            Case MapGroup.Pttype : Return "pttype (รหัส pttype)"
            Case Else : Return ""
        End Select
    End Function

End Class

''' <summary>ค่าที่จับคู่ไว้ทั้งหมด (ไม่แก้หลังสร้าง — เปลี่ยนค่า = สร้างชุดใหม่)</summary>
Public NotInheritable Class CodeMap

    Private ReadOnly _items As Dictionary(Of String, List(Of MapItem))

    Public Sub New(items As IDictionary(Of String, List(Of MapItem)), tableExists As Boolean, Optional loadError As String = "")
        _items = New Dictionary(Of String, List(Of MapItem))(StringComparer.OrdinalIgnoreCase)
        If items IsNot Nothing Then
            For Each kv In items
                Dim list = kv.Value.Where(Function(i) i IsNot Nothing AndAlso SafeCode(i.Code) <> "").ToList()
                If list.Count > 0 Then _items(kv.Key) = list
            Next
        End If
        Me.TableExists = tableExists
        Me.LoadError = If(loadError, "")
    End Sub

    Public Shared ReadOnly Property Empty As CodeMap = New CodeMap(Nothing, False)

    ''' <summary>มีตาราง scph_notify_mapping ในฐานข้อมูลแล้ว</summary>
    Public ReadOnly Property TableExists As Boolean
    Public ReadOnly Property LoadError As String

    Public Function IsMapped(key As String) As Boolean
        Return _items.ContainsKey(key)
    End Function

    Public Function Items(key As String) As List(Of MapItem)
        Dim list As List(Of MapItem) = Nothing
        If _items.TryGetValue(key, list) Then Return list.Select(Function(i) New MapItem With {.Code = i.Code, .Name = i.Name}).ToList()
        Return New List(Of MapItem)
    End Function

    ''' <summary>รหัสที่จับคู่ไว้ (ผ่าน SafeCode แล้ว) — ว่าง = ยังไม่จับคู่</summary>
    Public Function Codes(key As String) As String()
        Dim list As List(Of MapItem) = Nothing
        If Not _items.TryGetValue(key, list) Then Return Array.Empty(Of String)()
        Return list.Select(Function(i) SafeCode(i.Code)).Where(Function(c) c <> "").Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
    End Function

    Public Function Contains(key As String, code As String) As Boolean
        Dim c = If(code, "").Trim()
        Return Codes(key).Any(Function(x) String.Equals(x, c, StringComparison.OrdinalIgnoreCase))
    End Function

    Public Function MappedCount() As Integer
        Return _items.Count
    End Function

    ''' <summary>รหัสที่ใส่ใน SQL ได้ปลอดภัย — เหลือเฉพาะตัวอักษร ตัวเลข และ . _ - + (รหัส HOSxP ไม่มีอักขระอื่น)</summary>
    Public Shared Function SafeCode(code As String) As String
        Return Regex.Replace(If(code, "").Trim(), "[^A-Za-z0-9._+\-]", "")
    End Function

    ''' <summary>รายการรหัสสำหรับ IN (...) เช่น 'a', 'b' — ผ่าน SafeCode แล้วจึงต่อเป็น SQL ได้</summary>
    Public Shared Function SqlList(codes As IEnumerable(Of String)) As String
        Return String.Join(", ", codes.Select(Function(c) "'" & SafeCode(c) & "'"))
    End Function

End Class
