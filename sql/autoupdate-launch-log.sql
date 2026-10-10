-- ═══════════════════════════════════════════════════════════════════════
-- ภาพรวมในตารางรวมของทุกระบบ (db_log_backup.autoupdate_launch_log) — ไฟล์เดียวกันทุกโปรแกรมในชุด (ต้นฉบับ _shared\LaunchLog)
--
-- ตารางกลางที่ win app ทุกตัวของโรงพยาบาลส่ง log การเปิด / ทำงาน / ปิด เข้ามา
-- (HOSxP-Auto-Update · SCPH-Connect-Notify · LAB-Encode · eGFR-Monitor · และโปรแกรมนี้)
-- หน้า Automated-Testing ของ scph-app (https://scph-app.moph.go.th/Automated-Testing) แสดงทุกระบบจากตารางนี้
-- โปรแกรม "เขียนอย่างเดียว" — ไม่สร้างตาราง ไม่แก้โครงสร้าง ไม่แก้หรือลบแถวของระบบใด
--
-- รูปแบบการบันทึก (รูปแบบเดียวกับ LAB-Encode / eGFR-Monitor):
--   app_name     ชื่อโปรแกรม (ค่าของโปรแกรม หรือ overview.appName ในไฟล์ตั้งค่า)
--   app_version  รุ่นของไฟล์โปรแกรมที่กำลังทำงาน
--   event_type   start เปิดโปรแกรม · check ทำงานหนึ่งรอบ/ตรวจ · stop ปิดโปรแกรม · error การตั้งค่าใช้ไม่ได้
--   status       success · fail · skip
--   message      สรุปบรรทัดเดียวที่คนอ่านเข้าใจ (ไม่เกิน 1000 ตัวอักษร)
--   duration_ms  เวลาที่ใช้ของรอบ (เหตุการณ์ที่ไม่มีระยะเวลา = NULL)
--   hostname · ip_address · mac_address · win_user · os_version · exe_path — เครื่องที่รันโปรแกรม
--   hcode · department — สถานพยาบาลและหน่วยงานของเครื่อง (ตั้งที่หน้าตั้งค่า · ไม่รู้ = NULL)
--   extra_json   รายละเอียดของโปรแกรม (JSON) ขึ้นต้นด้วย entry_id เสมอ (กันแถวซ้ำตอนส่งซ้ำ) ตามด้วย session_id event status
--                round_no run_by และยอดของรอบตามชื่อที่โปรแกรมให้ · client_time เวลาตามนาฬิกาเครื่องที่รัน · source = db
-- ═══════════════════════════════════════════════════════════════════════

-- ── 1) สิทธิ์ของผู้ใช้ที่โปรแกรมใช้เขียน (ใช้ผู้ใช้เดียวกับ LAB-Encode / eGFR-Monitor ได้) ──────
-- ต้องการ INSERT · SELECT ไม่บังคับ (ให้โปรแกรมตรวจแถวซ้ำได้ตอนส่งซ้ำ) · ไม่ต้องมี UPDATE / DELETE / ALTER
-- เปลี่ยน 'ผู้ใช้'@'192.168.%' ให้ตรงกับผู้ใช้ในหน้าตั้งค่า แล้วเอา -- หน้าบรรทัดออก
--
-- GRANT SELECT, INSERT ON `db_log_backup`.`autoupdate_launch_log` TO 'ผู้ใช้'@'192.168.%';
--
-- หมายเหตุ MySQL 8: ผู้ใช้ที่สร้างด้วย caching_sha2_password (ค่าเริ่มต้น) ต้องต่อแบบ TLS ถ้าเซิร์ฟเวอร์ปิด TLS ไว้
-- ให้สร้างผู้ใช้ด้วย mysql_native_password แทน เช่น
-- CREATE USER 'ผู้ใช้'@'192.168.%' IDENTIFIED WITH mysql_native_password BY 'รหัสผ่าน';

-- ── 2) โครงสร้างตาราง (อ้างอิง — มีอยู่แล้วบนเครื่องแม่ข่าย log ไม่ต้องรัน) ─────────────
CREATE TABLE IF NOT EXISTS `db_log_backup`.`autoupdate_launch_log`  (
  `id` bigint UNSIGNED NOT NULL AUTO_INCREMENT,
  `app_name` varchar(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL COMMENT 'ชื่อโปรแกรม เช่น HOSxP-Auto-Update',
  `app_version` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL COMMENT 'เวอร์ชันที่กำลังทำงาน',
  `event_type` varchar(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'start' COMMENT 'start / check / update / stop / error',
  `status` varchar(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL COMMENT 'success / fail / skip',
  `new_version` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL COMMENT 'เวอร์ชันที่อัปเดตไป (event_type = update)',
  `message` varchar(1000) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL,
  `duration_ms` int UNSIGNED NULL DEFAULT NULL COMMENT 'เวลาที่ใช้ (มิลลิวินาที)',
  `hostname` varchar(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL COMMENT 'ชื่อเครื่อง',
  `ip_address` varchar(45) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL,
  `mac_address` varchar(17) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL,
  `win_user` varchar(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL COMMENT 'ผู้ใช้ Windows',
  `os_version` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL,
  `exe_path` varchar(500) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL,
  `hcode` varchar(10) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL,
  `department` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT NULL COMMENT 'หน่วยงาน/จุดบริการ',
  `extra_json` text CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL COMMENT 'ข้อมูลเพิ่มเติม (JSON)',
  `client_time` datetime NULL DEFAULT NULL COMMENT 'เวลาตามนาฬิกาเครื่องลูกข่าย',
  `log_time` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT 'เวลาที่บันทึก (เวลาเซิร์ฟเวอร์ฐานข้อมูล)',
  `source` varchar(10) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'db' COMMENT 'db = INSERT ตรง, api = ส่งผ่านเว็บ',
  PRIMARY KEY (`id`) USING BTREE,
  INDEX `idx_log_time`(`log_time` ASC) USING BTREE,
  INDEX `idx_app_time`(`app_name` ASC, `log_time` ASC) USING BTREE,
  INDEX `idx_host_time`(`hostname` ASC, `log_time` ASC) USING BTREE,
  INDEX `idx_app_host`(`app_name` ASC, `hostname` ASC, `id` ASC) USING BTREE
) ENGINE = InnoDB CHARACTER SET = utf8mb4 COLLATE = utf8mb4_unicode_ci COMMENT = 'log การเปิดทำงานของโปรแกรม -Auto-Update' ROW_FORMAT = Dynamic;

-- ── 3) ดูภาพรวมทุกระบบ ──────────────────────────────────────────────────
-- 3.1) สถานะล่าสุดของทุกระบบทุกเครื่อง — แถวล่าสุดเป็น stop = ปิดตามปกติ · fail/error = มีปัญหาค้างอยู่
SELECT l.app_name, l.hostname, l.app_version, l.event_type, l.status, l.message, l.client_time, l.log_time
  FROM `db_log_backup`.`autoupdate_launch_log` l
  JOIN (SELECT app_name, hostname, MAX(id) AS id FROM `db_log_backup`.`autoupdate_launch_log` GROUP BY app_name, hostname) latest ON latest.id = l.id
 ORDER BY l.app_name, l.hostname;

-- 3.2) ปัญหาของทุกระบบ 7 วันล่าสุด (fail หรือ error)
SELECT log_time, app_name, hostname, event_type, status, message
  FROM `db_log_backup`.`autoupdate_launch_log`
 WHERE (status = 'fail' OR event_type = 'error') AND log_time >= CURDATE() - INTERVAL 7 DAY
 ORDER BY id DESC LIMIT 100;

-- 3.3) เปิดโปรแกรมกี่ครั้งต่อวัน แยกตามระบบ (7 วันล่าสุด)
SELECT DATE(log_time) AS work_date, app_name, COUNT(*) AS starts, COUNT(DISTINCT hostname) AS machines
  FROM `db_log_backup`.`autoupdate_launch_log`
 WHERE event_type = 'start' AND log_time >= CURDATE() - INTERVAL 7 DAY
 GROUP BY DATE(log_time), app_name ORDER BY work_date DESC, app_name;
