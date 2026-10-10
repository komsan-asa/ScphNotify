# ScphNotify — ปรับให้ตรงสเปค LabEncode (10 ต.ค. 2569)

รุ่นใหม่: **2.1.1.0** (จาก 2.1.0.0 — `<Version>` / `<AssemblyVersion>` / `<FileVersion>` ใน `ScphNotify\ScphNotify.vbproj`)

Build ตรวจแล้ว: `dotnet build ScphNotify/ScphNotify.vbproj -c Debug -p:EnableWindowsTargeting=true` → **0 Warning(s) 0 Error(s)**
(เดิมมี 2 คำเตือน NU1510 เรื่อง PackageReference `System.Security.Cryptography.ProtectedData` — แก้แล้ว ดูหัวข้อ "อื่น ๆ")

## Files

### เพิ่ม
ScphNotify/AutoUpdate/UpdateKit.vb
ScphNotify/AutoUpdate/UpdateDialog.vb
ScphNotify/Services/AppUpdate.vb
ScphNotify/UI/Controls/AppMenu.vb
ScphNotify/UI/Controls/MarqueeText.vb
ScphNotify/UI/Forms/NotifierWidget.Tray.vb
ScphNotify/UI/Forms/NotifierWidget.Update.vb
ScphNotify/UI/Forms/UpdateStatusDialog.vb
_tools/PUBLISH-ONLINE.bat
_CHANGES.md

### แก้
ScphNotify/ScphNotify.vbproj
ScphNotify/Program.vb
ScphNotify/Core/AppConfig.vb
ScphNotify/UI/Theme.vb
ScphNotify/UI/IconPainter.vb
ScphNotify/UI/Forms/NotifierWidget.vb
ScphNotify/UI/Forms/NotifierWidget.Designer.vb
ScphNotify/UI/Forms/MainShell.vb
ScphNotify/UI/Pages/SettingsPage.vb
ScphNotify/UI/Pages/SettingsPage.Designer.vb
ScphNotify/appsettings.json
ScphNotify/appsettings.Example.json
publish.ps1
release.cmd
installer/ScphNotify.iss
README.md

### Deleted
(ไม่มี — `UI\Controls\ModernMenuRenderer.vb` ไม่ถูกใช้แล้ว แต่ยังคงไว้ในโปรเจกต์ ลบได้ถ้าต้องการ)

## สรุปตามหัวข้อ

### 1. ขนาดแถบสถานะ (`UI\Forms\NotifierWidget.vb`, `.Designer.vb`, `UI\Theme.vb`, `UI\Controls\MarqueeText.vb`)
- เพิ่ม `Theme.ScaleDpi(ctrl, value)` (สเกลตาม DPI อย่างเดียว — doc comment เดียวกับ `Metrics.ScaleDpi` ของ LabEncode) ข้าง `Theme.Scale`
  โปรแกรมนี้ไม่มีตัวเลือกขนาดตัวอักษร ค่าจึงเท่า `Scale` แต่แยกชื่อไว้ให้เทียบกับ LabEncode ได้ · แถบใช้ `S(v) = Theme.ScaleDpi(Me, v)` ทั้งหมด
- `LayoutBar()` เขียนใหม่ตาม `CompactBar.LayoutBar` ของ LabEncode: **กว้าง 518 พิกเซลจริงคงที่** (`FixedCardWidth`, ไม่คูณ DPI, ไม่ยืดตามข้อความ/ป้ายอีกต่อไป)
  สูง 52 · จุดสถานะ 10 · ไอคอน 32 · วงแหวน 26→**28** · ปุ่ม 28 · ระยะ/มุมโค้ง 8 — ตั้งขนาดจริงตอนรันด้วย ScaleDpi (ค่าใน Designer เป็นแค่ค่า 96 DPI)
- `lblName` / `lblMeta` เปลี่ยนจาก `Label` เป็น `MarqueeText` (พอร์ตจาก LabEncode `Controls\BarControls.vb` ให้ใช้ ForeColor/BackColor ปกติ) —
  ข้อความยาวเกินช่องวิ่ง (ตัวจับเวลา 40 ms เดินเฉพาะตอนแถบแสดงและมีข้อความล้น)
- ป้ายแจ้งเตือน (chips) ใช้ได้ไม่เกินครึ่งหนึ่งของช่องข้อความ: `FitChips()` เลือกจำนวนป้ายที่พอดี (สูงสุด 2) ที่เหลือยุบเป็นป้าย "+N" พร้อม tooltip
  ถ้าแม้ "+N" ก็ไม่พอดีจะไม่แสดงป้าย (ดูครบในหน้าต่างหลัก)
- ตำแหน่งตั้งต้นมุมขวาบน ขอบบน 24 / ขอบขวา 24 (ScaleDpi) ตามตารางของชุด · `OnDpiChanged` จัดใหม่ · `MostlyOnScreen`/`KeepOnScreen` แบบ LabEncode

### 2. TopMost (`NotifierWidget`, `AppConfig`, `SettingsPage`, `appsettings*.json`)
- แถบ `TopMost = False` พร้อมคอมเมนต์ตามแบบ LabEncode (Designer ไม่ตั้ง TopMost แล้ว)
- ถอดเมนู `miTopMost` ("อยู่บนสุดเสมอ"), สวิตช์ `tgTopMost` ในหน้าตั้งค่า และ `AppSettings.WidgetTopMost` ออก
  ไฟล์ตั้งค่าเก่าที่ยังมีคีย์ `WidgetTopMost` โหลดได้ตามปกติ (System.Text.Json ข้ามคีย์ที่ไม่รู้จัก — มีคอมเมนต์ไว้ใน AppConfig และ appsettings)
- ไม่แตะ TopMost ของกล่องข้อความ/กล่องโต้ตอบอื่น (ErrorDialog, AdminLoginDialog, DbConfigDialog, OccupationalScreeningDialog)

### 3. เมนูเดียว (`UI\Forms\NotifierWidget.Tray.vb`, `UI\Controls\AppMenu.vb`, `UI\IconPainter.vb`, `MainShell.vb`)
- ลบ `menuMain` + `mi*` ทั้งหมดออกจาก Designer · สร้าง `ContextMenuStrip` เดียวในโค้ด (`BuildTray()`) ที่ NotifierWidget ซึ่งเป็นเจ้าของไอคอนถาดระบบของโปรแกรมนี้
  (โปรแกรมนี้แถบคือฟอร์มหลักของ Application.Run — ส่วน "ถาดระบบ" จึงแยกเป็น partial ไฟล์เดียวกับฟอร์มแถบ) · `SetMenu(menu)` ผูกเมนูให้แถบ + คอนโทรลลูกทุกตัว (รวมป้ายที่สร้างทีหลัง) · `ShowMenu()` = `menu.Show(btnMenu, New Point(0, btnMenu.Height + S(2)))`
  · ไอคอนถาดระบบใช้เมนูเดียวกัน · `Opening` → `ApplyMenuState()` (ข้อความ/การมองเห็น/ไอคอนตามสถานะ)
- ลำดับรายการ: **เปิดหน้าต่างโปรแกรม** (หนา) · แสดงแถบสถานะ (เมื่อซ่อนหมด) · — · ตรวจสอบผู้ป่วยตอนนี้… (`RefreshAsync`, ปิดเมื่อกำลังโหลด) · ตรวจสอบผู้ป่วยทุก N วินาที ▸ (เมนูย่อยเดิม 3/5/10/15/30/60)
  · — · เข้าสู่ระบบ… / ออกจากระบบ (loginname) (ผู้ดูแล HOSxP — เข้าสู่ระบบแล้วเมนูเปิดซ้ำที่ตำแหน่งเดิมแบบ LrCertify) · ทะเบียนโรคจากการทำงานและ PM2.5 (เมื่อเปิดระบบคัดกรอง) · ตั้งค่าการเชื่อมต่อฐานข้อมูล… (Ctrl+F6)
  · ตารางรวมทุกระบบ (Automated-Testing)… · ตรวจหารุ่นใหม่… / ติดตั้งรุ่นใหม่ x.y.z · ย้ายแถบกลับมุมขวาบน (เมื่อแถบแสดง → `ResetPosition()`) · ซ่อนไว้ที่ถาดระบบ (เมื่อมีอะไรแสดง — ออกจากระบบผู้ดูแลด้วย) · **ปิดโปรแกรม (หยุดทำงาน)…** (แดง `DangerTag` + ยืนยัน Yes/No)
- `AppMenuRenderer` + `AppMenuColors` คัดจาก LabEncode `Controls\AppMenu.vb` ปรับเป็น `Theme`/`Gfx`/`IconPainter` (เพิ่มการวาดเครื่องหมายถูกสำหรับเมนูย่อยความถี่) · `ShowImageMargin = True`, `ImageScalingSize = Theme.Scale(16)`
  · ไอคอน: External, Eye, Refresh, Clock, User/Logout, Briefcase, Database, Table, Download, ChevronUp, Minimize, Power(แดง) — เพิ่ม `IconKind.ChevronUp` และ `IconKind.Logout` ใน IconPainter
- พฤติกรรมตาม LabEncode: เปิดหน้าต่างหลัก = แถบซ่อน · ปุ่มปิด/ปุ่มย่อของหน้าต่างหลัก = กลับเป็นแถบ (`MainShell.CollapseRequested`, `WndProc` ดัก `SC_MINIMIZE`; `CloseQuietly()` สำหรับตอนโปรแกรมสั่งปิดเอง)
  · × บนแถบ / Alt+F4 = ซ่อนไว้ที่ถาดระบบ (ไม่ปิดโปรแกรม) · Enter บนแถบ = เปิดหน้าต่าง · ดับเบิลคลิกไอคอนถาด = `ShowCurrentFace()` (หน้าต่างหลักถ้าเปิดอยู่ ไม่งั้นแถบ) · คลิก balloon = เปิดหน้าต่างหลัก
  · เปิดโปรแกรมซ้ำ = `ShowCurrentFace()` (เดิมเปิดทั้งแถบและหน้าต่างหลัก) · ตำแหน่งแถบยังเก็บใน `%LOCALAPPDATA%\ScphNotify\settings.json` (WidgetLeft/WidgetTop) เหมือนเดิม
- เมนู "ปิดโปรแกรม" เดิมถ้าแถบแสดงอยู่จะแค่ซ่อนลงถาด — ตอนนี้ถามยืนยัน (ปุ่มเริ่มต้น = ไม่) แล้วปิดจริงเหมือน LabEncode

### 4. AutoUpdate (`AutoUpdate\*.vb`, `Services\AppUpdate.vb`, `NotifierWidget.Update.vb`, `UpdateStatusDialog.vb`, `AppConfig`, `Program.vb`, `publish.ps1`, `_tools\PUBLISH-ONLINE.bat`)
- คัดลอก kit จาก `_shared\AutoUpdate` ด้วยการแทนที่เดียวกับ `sync.sh` (UpdateDialog: `Core.AutoUpdate.` → `AutoUpdate.`) → namespace `ScphNotify.AutoUpdate` (ไฟล์ตรงกับสำเนาของ GraviSafeX ทุกบรรทัด)
- `AppUpdate` (แทน Modules\AppUpdate ของ GraviSafeX): `UpdateFolderName = "ScphNotify"`, `ProductName = "SCPH Notify"`, `Service`, `DefaultUpdateSource`, `IdentityForThisApp()` (รุ่นจาก assembly, DataFolder = `%LOCALAPPDATA%\ScphNotify`), `Init/ApplyConfig/Shutdown`,
  `Log()` เขียน `%LOCALAPPDATA%\ScphNotify\update\update.log` (โปรแกรมนี้ไม่มี AppLog กลาง)
- `AppSettings.Update` (`<JsonPropertyName("update")>`) + Normalize ใน `AppConfig.Load` · เพิ่มส่วน `update` ใน `appsettings.json` และ `appsettings.Example.json` (คีย์/ค่าเริ่มต้นเหมือน LabEncode, baseUrl `https://scph-app.moph.go.th/update-online/`, fallbackFolder `Z:\update-online`)
- `Program.vb`: `AppUpdate.Init()` หลัง `AppConfig.Load()` · `AppUpdate.Shutdown()` หลัง Application.Run · doc comment อาร์กิวเมนต์ `--updated-from` (ไม่ต้องทำอะไร kit อ่าน state.json เอง)
- `NotifierWidget.Update.vb` (แบบ dialogMain.Update.vb ของ GraviSafeX): `AttachUpdates()` หลัง BuildTray + `ConsumeStartupOutcome()` → balloon "อัพเดทจากรุ่น … เป็นรุ่น … เรียบร้อย" / ไม่สำเร็จ ·
  `UpdateTick()` จากเหตุการณ์ `Monitor.Countdown` (ทุกวินาที → ส่ง kit ทุก 60 วินาที; kit ตรวจครั้งแรก 20 วินาทีหลังเปิด แล้วทุก `checkEveryMinutes` = 240) ·
  พบรุ่นใหม่: แถบ/หน้าต่างแสดงอยู่ = `UpdateDialog` · ซ่อนอยู่ = balloon + เมนู "ติดตั้งรุ่นใหม่ x.y.z" (หนา) · `InstallUpdateNow()` = `BeginApply(args)` แล้ว `ExitApplication(confirm:=False)` (โหมดสาธิตส่ง `--demo` กลับไป)
- `UpdateStatusDialog` (แบบ frmUpdate ของ GraviSafeX): สถานะ/ผลติดตั้งล่าสุด/ปุ่มตรวจตอนนี้-ติดตั้ง-เปิดโฟลเดอร์ + ตั้งค่า (สวิตช์ ความถี่ autoDownload URL โฟลเดอร์สำรอง) บันทึกต้องผ่าน `AdminGate` → `AppConfig.Save()` → `AppUpdate.ApplyConfig()`
  เมนู "ตรวจหารุ่นใหม่…" ตอนยังไม่พบรุ่นใหม่จะเปิดหน้านี้และสั่งตรวจทันที
- `publish.ps1`: เพิ่ม `-Online/-Notes/-MinVersion/-SignThumbprint/-OnlineTarget` (Online บังคับ `-Installer -NoSettings`) → ท้ายสุดเรียก `..\_shared\AutoUpdate\release-online.ps1 -App ScphNotify` · แสดง SHA-256 ของตัวติดตั้ง
  `_tools\PUBLISH-ONLINE.bat` คัดจาก GraviSafeX · `release.cmd` / `build-installer.cmd` ทำงานเหมือนเดิม (= `-Installer`)
- ตัวติดตั้ง `installer\ScphNotify.iss`: `PrivilegesRequired=admin` อยู่แล้ว รับ `/VERYSILENT` ได้ (Inno มาตรฐาน) · `[Run] … skipifsilent` จึงไม่เปิดโปรแกรมซ้ำ (สคริปต์ของ kit เปิดให้เอง) · ขยับ `#define AppVersion` สำรองเป็น 2.1.1.0
- ไม่มี SelfTest project → ข้ามขั้น 8

### 5. LaunchLog / Automated-Testing
- kit (`LaunchLog\OverviewKit.vb`, `MySqlOverviewStore.vb`, `OverviewSettingsDialog.vb`) ตรงกับ `_shared\LaunchLog` ทุกบรรทัด และคอมไพล์ผ่าน (ก่อนหน้านี้ก็ผ่านแล้วบน Linux build นี้)
- `OverviewReporter.Start(Monitor)` ยังเรียกใน `NotifierWidget.OnLoad` หลัง `Monitor.Start()` · `Shutdown()` เรียกจาก `ShutdownServices()` (ทั้งปิดจากเมนูและ Windows ปิดเครื่อง — เดิมเรียกเฉพาะปิดจากเมนู)
- เมนู "ตารางรวมทุกระบบ (Automated-Testing)…" ย้ายเข้าเมนูเดียว (`MenuOverviewClick`, ต้องผ่าน AdminGate เหมือนเดิม; ไม่มีเจ้าของ = กล่องกลางจอ TopMost) · ไม่ได้แก้ kit

### อื่น ๆ
- `ScphNotify.vbproj`: ถอด `PackageReference System.Security.Cryptography.ProtectedData 10.0.0` — ชุด .NET 10 (net10.0-windows) มีให้แล้ว การอ้างซ้ำทำให้เกิด NU1510 ทุก build; โค้ด `ProtectedData` ทั้งหมดคอมไพล์ผ่านโดยไม่ต้องมีแพ็กเกจ
- README.md: แก้บรรทัดที่บรรยายแถบ/หน้าตั้งค่า/เมนู และเพิ่มหัวข้อ "อัพเดทออนไลน์ (AutoUpdate kit)"

## สิ่งที่ต้องตรวจบน Windows (build/รันจริงใน Visual Studio)
1. **หน้าตาแถบที่ 100% / 125% / 150%**: กว้าง 518 px เท่ากันทุก DPI, ปุ่มชิดขวา, ชื่อผู้ป่วยยาว ๆ วิ่ง, ป้าย 3 รายการขึ้นไปยุบเป็น "+N" (ที่ 150% ช่องข้อความเหลือ ~217 px — ป้ายอาจเหลือแค่ "+N")
   ฟอร์มยังเป็น `AutoScaleMode.Dpi` ตาม Designer เดิม — LayoutBar ตั้งขนาดทับทุกครั้ง (รวมตอน DPI เปลี่ยนจอ) ควรลองลากแถบข้ามจอที่ DPI ต่างกัน
2. **เมนู**: คลิกขวาที่ทุกส่วนของแถบ (รวมป้าย) / ปุ่ม ⋮ / ไอคอนถาดระบบ ได้เมนูเดียวกัน ไอคอนคมที่ 125% · เข้าสู่ระบบจากเมนูแล้วเมนูเปิดซ้ำที่เดิม · เมนูย่อยความถี่มีเครื่องหมายถูก
3. **เปิด/ปิดหน้าต่างหลัก**: เปิดแล้วแถบหาย · กดปิดหรือย่อ (_) แล้วแถบกลับมา (หน้าต่างหลักถูกทิ้งและสร้างใหม่ตามเดิม — โหมดค้นหาเองกลับเป็นอัตโนมัติ) · "ซ่อนไว้ที่ถาดระบบ" ซ่อนทั้งคู่และออกจากระบบผู้ดูแล
4. **AutoUpdate**: วาง `version.json` รุ่น 2.1.2.0 ที่ `Z:\update-online\ScphNotify\` (หรือรัน `_tools\PUBLISH-ONLINE.bat "ทดสอบ"` หลังขยับรุ่น) → 20 วินาทีหลังเปิดต้องเห็นกล่อง/balloon → ติดตั้งแล้วโปรแกรมเปิดใหม่และขึ้น balloon "อัพเดทจากรุ่น … เป็นรุ่น …"
   · ตรวจ `%LOCALAPPDATA%\ScphNotify\update\update.log`, `apply.log` · `release-online.ps1` ต้องอยู่ที่ `D:\VB Code 2026\_shared\AutoUpdate\` (publish.ps1 อ้างแบบ `..\_shared`)
5. ไฟล์ `.git-commit-msg.txt` ของ release.cmd ยังเป็นข้อความรุ่นก่อน — แก้ก่อน `release.cmd` ถ้าจะ commit รุ่น 2.1.1.0
6. `UI\Controls\ModernMenuRenderer.vb` ไม่มีใครใช้แล้ว — ลบได้ (ไม่ได้ลบให้ตามข้อกำหนดของงานนี้)
