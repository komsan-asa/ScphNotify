@echo off
chcp 65001 >nul
title ScphNotify - วางรุ่นใหม่ขึ้น update-online
cd /d "%~dp0.."

rem ─────────────────────────────────────────────────────────────
rem  publish → ตัวติดตั้ง → วางขึ้น Z:\update-online\ScphNotify
rem  (= https://scph-app.moph.go.th/update-online/ScphNotify/) เครื่องที่ติดตั้งอยู่จะเห็นรุ่นใหม่เอง
rem  ใส่ข้อความบอกว่าแก้อะไรเป็นอาร์กิวเมนต์: PUBLISH-ONLINE.bat "ปรับแถบสถานะใหม่"
rem  ก่อนรัน: ขยับ <Version> ใน ScphNotify\ScphNotify.vbproj (เครื่องลูกไม่ถอยรุ่น / ไม่ติดตั้งรุ่นเท่ากัน)
rem  ชุดที่วางออนไลน์ไม่มี appsettings.json ติดไปด้วย (= -NoSettings) เครื่องลูกใช้ไฟล์ของตัวเองข้าง .exe ที่ติดตั้งไว้ก่อน
rem  (ตัวติดตั้งเขียน appsettings.json เฉพาะเมื่อยังไม่มี — onlyifdoesntexist — ค่าที่ตั้งไว้จึงไม่หาย)
rem  release.cmd / build-installer.cmd เดิมยังใช้ได้เหมือนเดิม (= publish.ps1 -Installer ไม่วางออนไลน์)
rem ─────────────────────────────────────────────────────────────

set NOTES=%~1
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\publish.ps1" -Online -Notes "%NOTES%"
if errorlevel 1 (
  echo.
  echo   วางรุ่นใหม่ไม่สำเร็จ - ดูข้อความด้านบน
) else (
  echo.
  echo   เสร็จแล้ว - ตรวจที่ https://scph-app.moph.go.th/update-online/ScphNotify/version.json
)
if /i not "%~2"=="/nopause" pause
