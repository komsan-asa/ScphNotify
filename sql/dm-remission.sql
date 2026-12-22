-- ============================================================================
--  DM Remission — หาเคสด้วย SQL (เกณฑ์เดียวกับเมนู "การแจ้งเตือน" ของ SCPH Notify)
--  ใช้กับ MySQL 5.7 / MariaDB ของ HOSxP · อ่านอย่างเดียว ไม่แก้ข้อมูล
--
--  เกณฑ์ (แก้ค่าได้ที่ส่วนตั้งค่าด้านล่าง)
--    - สมาชิกคลินิกเบาหวาน 011 และยังไม่ได้ลงทะเบียนคลินิก 071 (NCDs Remission clinic)
--    - HbA1C ครั้งล่าสุด < 6.5
--    - ไม่ได้รับยาเบาหวานใน 3 เดือน (หยุดยาได้หมด)
--  ส่งลงทะเบียนแล้ว นัด HbA1C อีก 3 เดือน — ครบ 3 เดือน HbA1C ยัง < 6.5 ได้เงินเพิ่ม 4,000 บาท/เคส
-- ============================================================================

-- ---------- ตั้งค่า ----------
SET @dm_clinic      = '011';
SET @rem_clinic     = '071';
SET @hba1c_cut      = 6.5;
SET @off_drug_month = 3;
SET @hba1c_name     = 'HbA1C|Glyco';
SET @dm_drug        = 'metformin|glucophage|glipizide|glibenclamide|gliclazide|glimepiride|pioglitazone|gliptin|gliflozin|acarbose|repaglinide|glutide|insulin|mixtard|actrapid|humulin|lantus|levemir|novorapid|novomix|toujeo|tresiba';


-- ============================================================================
--  1) เคสที่ต้อง "ส่งลงทะเบียน DM Remission"
-- ============================================================================
SELECT  p.hn,
        CONCAT(p.pname, p.fname, ' ', p.lname)              AS pt_name,
        TIMESTAMPDIFF(YEAR, p.birthday, CURDATE())           AS age_y,
        lh.report_date                                       AS hba1c_date,
        lo.lab_order_result                                  AS hba1c,
        (SELECT MAX(i.vstdate)
           FROM opitemrece i
           INNER JOIN drugitems d ON d.icode = i.icode
          WHERE i.hn = p.hn
            AND (d.generic_name REGEXP @dm_drug OR d.name REGEXP @dm_drug)) AS last_dm_drug_date,
        (SELECT MAX(o.vstdate) FROM ovst o WHERE o.hn = p.hn)  AS last_visit,
        (SELECT MIN(oa.nextdate) FROM oapp oa
          WHERE oa.hn = p.hn AND oa.nextdate >= CURDATE())     AS next_appointment
  FROM (
        -- HbA1C ครั้งล่าสุดของสมาชิกคลินิกเบาหวาน (วันที่รายงานล่าสุด แล้วเลขใบสั่งล่าสุด)
        SELECT h.hn,
               MAX(CONCAT(DATE_FORMAT(h.report_date, '%Y%m%d'), LPAD(h.lab_order_number, 15, '0'))) AS k
          FROM lab_head h
          INNER JOIN lab_order l ON l.lab_order_number = h.lab_order_number
         WHERE h.report_date IS NOT NULL
           AND l.lab_items_name_ref REGEXP @hba1c_name
           AND l.lab_order_result REGEXP '^ *[0-9]'
           AND h.hn IN (SELECT hn FROM clinicmember WHERE clinic = @dm_clinic)
         GROUP BY h.hn
       ) last_a1c
  INNER JOIN lab_head lh  ON lh.hn = last_a1c.hn
                         AND lh.lab_order_number = CAST(SUBSTRING(last_a1c.k, 9) AS UNSIGNED)
  INNER JOIN lab_order lo ON lo.lab_order_number = lh.lab_order_number
                         AND lo.lab_items_name_ref REGEXP @hba1c_name
  INNER JOIN patient p    ON p.hn = last_a1c.hn
 WHERE (lo.lab_order_result + 0) < @hba1c_cut
   -- ยังไม่ได้ลงทะเบียน DM Remission
   AND NOT EXISTS (SELECT 1 FROM clinicmember r WHERE r.hn = p.hn AND r.clinic = @rem_clinic)
   -- ไม่ได้รับยาเบาหวานใน @off_drug_month เดือน
   AND NOT EXISTS (SELECT 1
                     FROM opitemrece i
                     INNER JOIN drugitems d ON d.icode = i.icode
                    WHERE i.hn = p.hn
                      AND i.vstdate >= CURDATE() - INTERVAL @off_drug_month MONTH
                      AND (d.generic_name REGEXP @dm_drug OR d.name REGEXP @dm_drug))
   -- (ถ้าต้องการ) เฉพาะผล HbA1C ภายใน 1 ปี — เอา -- ออก
   -- AND lh.report_date >= CURDATE() - INTERVAL 1 YEAR
 ORDER BY lh.report_date DESC;


-- ============================================================================
--  2) เคสที่ลงทะเบียน DM Remission แล้ว — ติดตาม HbA1C ครบ 3 เดือน
--     สถานะ: รอครบ 3 เดือน / ครบแล้วยังไม่ตรวจ / ผ่าน (< 6.5 เบิก 4,000 บาท) / ไม่ผ่าน
-- ============================================================================
SELECT  x.hn, x.pt_name, x.regdate, x.due_date,
        x.followup_date, x.followup_hba1c,
        CASE
          WHEN x.followup_date IS NULL AND CURDATE() < x.due_date - INTERVAL 7 DAY THEN 'รอครบ 3 เดือน'
          WHEN x.followup_date IS NULL                                              THEN 'ครบ 3 เดือนแล้ว ยังไม่ได้ตรวจ HbA1C'
          WHEN (x.followup_hba1c + 0) < @hba1c_cut                                  THEN 'ผ่าน — HbA1C < 6.5 (เบิก 4,000 บาท)'
          ELSE 'ไม่ผ่าน — HbA1C >= 6.5'
        END AS status
  FROM (
        SELECT p.hn,
               CONCAT(p.pname, p.fname, ' ', p.lname) AS pt_name,
               r.regdate,
               r.regdate + INTERVAL 3 MONTH          AS due_date,
               -- HbA1C ครั้งแรกตั้งแต่ 2 สัปดาห์ก่อนครบ 3 เดือน
               (SELECT h.report_date
                  FROM lab_head h INNER JOIN lab_order l ON l.lab_order_number = h.lab_order_number
                 WHERE h.hn = p.hn AND h.report_date IS NOT NULL
                   AND l.lab_items_name_ref REGEXP @hba1c_name AND l.lab_order_result REGEXP '^ *[0-9]'
                   AND h.report_date >= r.regdate + INTERVAL 3 MONTH - INTERVAL 14 DAY
                 ORDER BY h.report_date, h.lab_order_number LIMIT 1) AS followup_date,
               (SELECT l.lab_order_result
                  FROM lab_head h INNER JOIN lab_order l ON l.lab_order_number = h.lab_order_number
                 WHERE h.hn = p.hn AND h.report_date IS NOT NULL
                   AND l.lab_items_name_ref REGEXP @hba1c_name AND l.lab_order_result REGEXP '^ *[0-9]'
                   AND h.report_date >= r.regdate + INTERVAL 3 MONTH - INTERVAL 14 DAY
                 ORDER BY h.report_date, h.lab_order_number LIMIT 1) AS followup_hba1c
          FROM (SELECT hn, MIN(regdate) AS regdate FROM clinicmember WHERE clinic = @rem_clinic GROUP BY hn) r
          INNER JOIN patient p ON p.hn = r.hn
       ) x
 ORDER BY x.due_date;
