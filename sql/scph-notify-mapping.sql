-- ตารางจับคู่รหัสของโรงพยาบาล (SCPH Notify — หน้า "จับคู่รหัส LAB / ยา / คลินิก")
-- โปรแกรมสร้างให้เองได้จากปุ่ม "สร้างตาราง" ในหน้าจับคู่รหัส ถ้าผู้ใช้ฐานข้อมูลมีสิทธิ์ CREATE
-- ไม่มีสิทธิ์ ให้ DBA รันคำสั่งนี้ในฐาน HOSxP แทน
-- 1 แถว = รหัส 1 รายการของหัวข้อ map_key · หัวข้อที่ไม่มีแถว = โปรแกรมใช้ค่าเริ่มต้นเดิม

CREATE TABLE IF NOT EXISTS `scph_notify_mapping` (
  `map_key` VARCHAR(40) NOT NULL DEFAULT '',
  `item_code` VARCHAR(30) NOT NULL DEFAULT '',
  `item_name` VARCHAR(250) NULL,
  `updated_by` VARCHAR(50) NULL,
  `updated_at` DATETIME NULL,
  PRIMARY KEY (`map_key`, `item_code`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;

-- map_key ที่ใช้ได้
--   LAB (lab_items.lab_items_code) : lab.hba1c lab.fbs lab.malb lab.chol lab.ldl lab.hdl lab.tg lab.creatinine lab.egfr lab.k
--                                    lab.ferritin lab.hbsag lab.antihcv lab.hbv_confirm lab.hcv_confirm lab.cbc
--   ยา (drugitems.icode)            : drug.dm drug.clozapine drug.qualify04
--   คลินิก (clinic.clinic)          : clinic.dm clinic.ht clinic.remission
--   ค่าบริการ (nondrugitems.icode)  : nondrug.hd nondrug.capd
--   ICD10 (ขึ้นต้นด้วย)             : icd.dm icd.ht icd.hiv icd.immuno icd.substance icd.tb_contact icd.hbv_chronic icd.hcv_chronic
--   สิทธิ (pttype.pttype)           : pttype.prisoner
--
-- ตัวอย่าง: HbA1C ของโรงพยาบาลนี้ใช้รหัส LAB 2050
-- INSERT INTO scph_notify_mapping (map_key, item_code, item_name, updated_by, updated_at)
-- VALUES ('lab.hba1c', '2050', 'HbA1C', 'admin', NOW());
