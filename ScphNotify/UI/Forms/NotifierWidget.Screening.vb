''' <summary>
''' แถบย่อ: การแจ้งเตือน (เดิม "ที่ต้องคัดกรองในปี" เพิ่ม 19 ธ.ค. 2569 · เปลี่ยนชื่อ 21 ธ.ค. 2569)
''' - ป้ายแดง "แจ้งเตือน N" เป็นป้ายแรกบนแถบ — คลิกแล้วเปิดหน้าต่างหลักที่หน้า "การแจ้งเตือน" (ปิดได้ในหน้าตั้งค่า)
''' - บรรทัดล่าง (HN / อายุ) ต่อท้ายด้วยรายการที่ต้องทำเป็นตัวอักษรสีแดง ยาวเกินช่องจะวิ่ง (MarqueeText)
''' ใช้ผลชุดเดียวกับตัวเลขบนเมนูของหน้าต่างหลัก (ScreeningService) จึงไม่ตรวจซ้ำสองรอบ
''' </summary>
Partial Public Class NotifierWidget

    Private _screening As YearScreening
    Private _screeningHn As String = ""

    ''' <summary>ชื่อสั้นของแต่ละเรื่อง สำหรับข้อความวิ่งบนแถบ</summary>
    Private Shared Function ShortScreeningName(c As ScreeningCheck) As String
        Select Case c.Key
            Case "dmrem" : Return "ส่งลงทะเบียน DM Remission"
            Case "dmht" : Return "เบาหวาน/ความดัน"
            Case "cxr" : Return "Chest X-Ray"
            Case "hbv" : Return "HBsAg (ตับอักเสบบี)"
            Case "hcv" : Return "Anti-HCV (ตับอักเสบซี)"
            Case "clozapine" : Return "CBC (Clozapine)"
            Case "hbtyping" : Return "Hb Typing"
            Case "psych" : Return "จิตเวช"
            Case Else : Return c.Title
        End Select
    End Function

    Private Shared Function PendingChecks(r As YearScreening) As List(Of ScreeningCheck)
        If r Is Nothing Then Return New List(Of ScreeningCheck)
        Return r.Checks.Where(Function(c) c.Status = ScreeningStatus.Due OrElse c.Status = ScreeningStatus.Notice).ToList()
    End Function

    ''' <summary>
    ''' ข้อความวิ่ง เช่น "ต้องคัดกรอง: เบาหวาน/ความดัน — ตา (Eye), เท้า (Foot), Creatinine, HbA1C · Chest X-Ray"
    ''' ตัดคำนำ "ยังไม่ได้คัดกรอง" / "ยังไม่ได้ตรวจ LAB:" ออกให้สั้น
    ''' </summary>
    Private Shared Function ScreeningMarquee(r As YearScreening) As String
        Dim pending = PendingChecks(r)
        If pending.Count = 0 Then Return ""
        Dim parts As New List(Of String)
        For Each c In pending
            Dim items = c.Items.Where(Function(i) Not i.Contains("ตรวจไม่ได้")).
                                Select(Function(i) i.Replace("ยังไม่ได้คัดกรอง", "").Replace("ยังไม่ได้ตรวจ LAB:", "").Trim()).
                                Where(Function(i) i <> "").ToList()
            ' กลุ่มเสี่ยงของ CXR / HCV ไม่ใช่สิ่งที่ต้องทำ ไม่ต้องใส่ในข้อความวิ่ง
            If c.Key = "cxr" OrElse c.Key = "hcv" Then items.Clear()
            ' DM Remission: ข้อความวิ่งบอกแค่สิ่งที่ต้องทำ (ใบนำทาง + นัด HbA1C)
            If c.Key = "dmrem" Then items = items.Where(Function(i) Not i.Contains("4,000")).ToList()
            parts.Add(ShortScreeningName(c) & If(items.Count = 0, "", " — " & String.Join(", ", items)))
        Next
        Return "⚠ แจ้งเตือน: " & String.Join("  ·  ", parts)
    End Function

    ''' <summary>เปลี่ยนผู้ป่วย = ล้างของคนเก่า แล้วตรวจของคนใหม่เบื้องหลัง (ผลมาทาง OnScreeningUpdated / ตอนรอเสร็จ)</summary>
    Private Async Sub RefreshScreening(snap As PatientSnapshot)
        If snap Is Nothing Then Return
        Try
            Dim r = Await ScreeningService.GetAsync(snap)
            ApplyScreening(snap.Hn, r)
        Catch
            ' ตรวจไม่ได้ = ไม่เตือนบนแถบ (รายละเอียดดูได้ในหน้าต่างหลัก)
        End Try
    End Sub

    Private Sub OnScreeningUpdated(sender As Object, e As ScreeningUpdatedEventArgs)
        ApplyScreening(e.Hn, e.Result)
    End Sub

    Private Sub ApplyScreening(hn As String, r As YearScreening)
        If IsDisposed Then Return
        Dim snap = Monitor?.Current
        If snap Is Nothing OrElse snap.Hn <> hn Then Return
        Dim same = _screeningHn = hn AndAlso ScreeningMarquee(_screening) = ScreeningMarquee(r)
        _screening = r
        _screeningHn = hn
        If Not same Then UpdatePatient(snap)
    End Sub

    ''' <summary>เรียกจาก UpdatePatient: ป้าย "คัดกรอง N" (ใส่หน้าสุด) และข้อความวิ่งต่อท้ายบรรทัด HN</summary>
    Private Sub AddScreeningToBar(snap As PatientSnapshot)
        If snap Is Nothing Then
            _screening = Nothing
            _screeningHn = ""
            avatar.BadgeText = ""
            tip.SetToolTip(avatar, "")
            Return
        End If
        avatar.BadgeText = ""
        tip.SetToolTip(avatar, "")
        If _screeningHn <> snap.Hn Then
            _screening = Nothing
            RefreshScreening(snap)
            Return
        End If
        Dim pending = PendingChecks(_screening)
        If pending.Count = 0 Then Return
        If AppSession.Display IsNot Nothing AndAlso Not AppSession.Display.ShowAlertsOnBar Then Return

        lblMeta.Text &= "     " & ScreeningMarquee(_screening)
        lblMeta.ForeColor = Theme.DangerText
        ' ตัวเลขแจ้งเตือนลอยที่มุมขวาบนของรูปคน (22 ธ.ค. 2569 — เดิมเป็นป้าย "แจ้งเตือน N" ในแถวป้าย)
        avatar.BadgeText = pending.Count.ToString(Globalization.CultureInfo.InvariantCulture)
        tip.SetToolTip(avatar, $"แจ้งเตือน {pending.Count} เรื่อง (คลิกเพื่อดู)" & Environment.NewLine &
                               ScreeningMarquee(_screening).Replace("  ·  ", Environment.NewLine))
    End Sub

    ''' <summary>คลิกป้าย "คัดกรอง N" = เปิดหน้าต่างหลักที่หน้า "ที่ต้องคัดกรองในปี"</summary>
    Private Sub OpenScreeningPage()
        ShowMainWindow()
        _shell?.Navigate("screening")
    End Sub

End Class
