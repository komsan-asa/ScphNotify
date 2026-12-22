Imports System.ComponentModel

''' <summary>
''' จับคู่รหัส (เพิ่ม 22 ธ.ค. 2569) — ให้ผู้ดูแลระบบของแต่ละโรงพยาบาลเลือกรหัส LAB / ยา / คลินิก / ค่าบริการ / ICD10 / สิทธิ
''' จากตารางของ HOSxP มาผูกกับแต่ละเรื่องที่โปรแกรมใช้ · บันทึกในตาราง scph_notify_mapping (ใช้ร่วมกันทุกเครื่อง)
''' เรื่องที่ไม่ได้เลือกรหัสไว้ = ใช้ค่าเริ่มต้นของโปรแกรม (แสดงไว้ใต้ชื่อเรื่อง)
''' สร้างในโค้ด ไม่ใช้ Designer · เปิดผ่าน ShowMapping (ผ่านด่าน AdminGate ก่อน)
''' </summary>
<DesignerCategory("Code")>
Public Class CodeMappingDialog
    Inherits Form

    Private Const SearchRows As Integer = 300

    Private ReadOnly _repo As IHosRepository = AppSession.Repository
    Private ReadOnly _work As New Dictionary(Of String, List(Of MapItem))(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly _dirty As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
    Private _tableExists As Boolean
    Private _loaded As Boolean
    Private _busy As Boolean
    Private _current As MapDefinition
    Private _searchId As Integer

    Private ReadOnly _tree As New TreeView()
    Private ReadOnly _banner As New Label()
    Private ReadOnly _createTable As New ModernButton()
    Private ReadOnly _title As New Label()
    Private ReadOnly _used As New Label()
    Private ReadOnly _default As New Label()
    Private ReadOnly _mappedHead As New Label()
    Private ReadOnly _mapped As New DataGridView()
    Private ReadOnly _remove As New ModernButton()
    Private ReadOnly _clear As New ModernButton()
    Private ReadOnly _searchHead As New Label()
    Private ReadOnly _search As New TextBox()
    Private ReadOnly _searchBtn As New ModernButton()
    Private ReadOnly _results As New DataGridView()
    Private ReadOnly _add As New ModernButton()
    Private ReadOnly _addTyped As New ModernButton()
    Private ReadOnly _status As New Label()
    Private ReadOnly _save As New ModernButton()
    Private ReadOnly _close As New ModernButton()

    ''' <summary>เปิดหน้าจับคู่รหัส — ต้องผ่านด่านผู้ดูแลระบบก่อน</summary>
    Public Shared Sub ShowMapping(owner As IWin32Window)
        If Not AdminGate.Require(owner) Then Return
        Using d As New CodeMappingDialog()
            If owner Is Nothing Then
                d.StartPosition = FormStartPosition.CenterScreen
                d.TopMost = True
            End If
            d.ShowDialog(owner)
        End Using
    End Sub

    Public Sub New()
        Text = "จับคู่รหัส LAB / ยา / คลินิก — " & AppUpdate.ProductName
        FormBorderStyle = FormBorderStyle.Sizable
        MaximizeBox = True
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        AutoScaleMode = AutoScaleMode.Dpi
        AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Font = Theme.UiFont(10.0F)
        BackColor = Theme.Surface
        Icon = AppSession.AppIcon
        ClientSize = New Size(1040, 700)
        MinimumSize = New Size(860, 600)
        Padding = New Padding(14, 12, 14, 12)
        BuildUi()
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        NativeMethods.TrySetCaption(Me, Theme.Surface, Theme.TextPrimary, Theme.Border)
    End Sub

    Protected Overrides Async Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        Await LoadMappingsAsync()
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If _busy Then
            e.Cancel = True
            Return
        End If
        If _dirty.Count > 0 AndAlso e.CloseReason = CloseReason.UserClosing Then
            Dim r = MessageBox.Show(Me, $"มีการแก้ไขที่ยังไม่บันทึก {_dirty.Count} เรื่อง — ปิดโดยไม่บันทึกหรือไม่?",
                                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
            If r <> DialogResult.Yes Then e.Cancel = True
        End If
        MyBase.OnFormClosing(e)
    End Sub

    '──────────────── หน้าจอ ────────────────

    Private Shared Function MakeLabel(text As String, Optional size As Single = 10.0F, Optional style As FontStyle = FontStyle.Regular,
                                      Optional fore As Color = Nothing) As Label
        Return New Label With {
            .Text = text, .Font = Theme.UiFont(size, style), .ForeColor = If(fore.IsEmpty, Theme.TextPrimary, fore),
            .AutoSize = True, .Margin = New Padding(0, 2, 0, 2), .MaximumSize = New Size(2000, 0)}
    End Function

    Private Shared Sub StyleButton(b As ModernButton, text As String, kind As ButtonVariant, icon As IconKind)
        b.Text = text
        b.Kind = kind
        b.IconKind = icon
        b.AutoSize = True
        b.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink
        b.MinimumSize = New Size(0, 34)
        b.Margin = New Padding(0, 4, 8, 4)
    End Sub

    Private Sub SetupGrid(g As DataGridView, multi As Boolean)
        GridStyler.Apply(g)
        g.Dock = DockStyle.Fill
        g.MultiSelect = multi
        g.RowTemplate.Height = Theme.Scale(g, 32)
        g.ColumnHeadersHeight = Theme.Scale(g, 34)
        GridStyler.AddTextColumn(g, "code", "รหัส", 22, minWidth:=90)
        GridStyler.AddTextColumn(g, "name", "ชื่อ", 78, minWidth:=200)
        g.Margin = New Padding(0, 2, 0, 2)
    End Sub

    Private Sub BuildUi()
        '── หัว ──
        Dim head As New FlowLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .FlowDirection = FlowDirection.TopDown, .WrapContents = False, .Padding = New Padding(0, 0, 0, 8)}
        head.Controls.Add(MakeLabel("จับคู่รหัสกับระบบของโรงพยาบาล", 14.0F, FontStyle.Bold))
        head.Controls.Add(MakeLabel("เลือกรหัสจากตารางของ HOSxP ให้ตรงกับแต่ละเรื่องที่โปรแกรมใช้ · เรื่องที่ไม่ได้เลือกรหัส = ใช้ค่าเริ่มต้นของโปรแกรม · บันทึกในฐานข้อมูล ใช้ร่วมกันทุกเครื่อง",
                                    9.5F, FontStyle.Regular, Theme.TextSecondary))
        Dim bannerRow As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Margin = New Padding(0, 6, 0, 0)}
        _banner.AutoSize = True
        _banner.Font = Theme.UiFont(9.5F, FontStyle.Bold)
        _banner.Margin = New Padding(0, 10, 10, 0)
        _banner.Text = "กำลังโหลด…"
        _banner.ForeColor = Theme.TextSecondary
        StyleButton(_createTable, "สร้างตาราง scph_notify_mapping", ButtonVariant.Primary, IconKind.Database)
        _createTable.Visible = False
        AddHandler _createTable.Click, AddressOf CreateTableClick
        bannerRow.Controls.Add(_banner)
        bannerRow.Controls.Add(_createTable)
        head.Controls.Add(bannerRow)

        '── ล่าง ──
        Dim bottom As New Panel With {.Dock = DockStyle.Bottom, .Height = 52, .Padding = New Padding(0, 10, 0, 0)}
        Dim buttons As New FlowLayoutPanel With {.Dock = DockStyle.Right, .AutoSize = True, .FlowDirection = FlowDirection.LeftToRight, .WrapContents = False}
        StyleButton(_save, "บันทึก", ButtonVariant.Primary, IconKind.Check)
        StyleButton(_close, "ปิด", ButtonVariant.Secondary, IconKind.None)
        _close.Margin = New Padding(0, 4, 0, 4)
        AddHandler _save.Click, AddressOf SaveClick
        AddHandler _close.Click, Sub() Close()
        buttons.Controls.Add(_save)
        buttons.Controls.Add(_close)
        _status.Dock = DockStyle.Fill
        _status.TextAlign = ContentAlignment.MiddleLeft
        _status.ForeColor = Theme.TextSecondary
        _status.Font = Theme.UiFont(9.5F)
        bottom.Controls.Add(_status)
        bottom.Controls.Add(buttons)
        CancelButton = _close

        '── ซ้าย: รายการเรื่อง ──
        _tree.Dock = DockStyle.Left
        _tree.Width = 330
        _tree.BorderStyle = BorderStyle.FixedSingle
        _tree.HideSelection = False
        _tree.FullRowSelect = True
        _tree.ShowLines = False
        _tree.ItemHeight = Theme.Scale(Me, 26)
        _tree.Font = Theme.UiFont(10.0F)
        AddHandler _tree.AfterSelect, AddressOf TreeAfterSelect
        AddHandler _tree.BeforeSelect, Sub(s, ev)
                                           If ev.Node IsNot Nothing AndAlso TypeOf ev.Node.Tag IsNot MapDefinition AndAlso ev.Node.Nodes.Count > 0 Then
                                               ev.Cancel = True
                                               ev.Node.Toggle()
                                           End If
                                       End Sub
        Dim gap As New Panel With {.Dock = DockStyle.Left, .Width = 14}

        '── ขวา: รายละเอียดเรื่องที่เลือก ──
        Dim right As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 10}
        right.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        For i = 0 To 9
            right.RowStyles.Add(If(i = 4 OrElse i = 8, New RowStyle(SizeType.Percent, 50), New RowStyle(SizeType.AutoSize)))
        Next

        _title.Font = Theme.UiFont(12.5F, FontStyle.Bold)
        _title.AutoSize = True
        _title.Text = "เลือกเรื่องทางซ้าย"
        _used.AutoSize = True
        _used.ForeColor = Theme.TextSecondary
        _used.Font = Theme.UiFont(9.5F)
        _default.AutoSize = True
        _default.ForeColor = Theme.TextSecondary
        _default.Font = Theme.UiFont(9.5F)
        For Each l In {_used, _default}
            l.MaximumSize = New Size(640, 0)
        Next
        _mappedHead.AutoSize = True
        _mappedHead.Font = Theme.UiFont(10.0F, FontStyle.Bold)
        _mappedHead.Margin = New Padding(0, 10, 0, 2)
        _mappedHead.Text = "รหัสที่จับคู่ไว้"

        SetupGrid(_mapped, True)
        AddHandler _mapped.CellDoubleClick, Sub(s, ev) If ev.RowIndex >= 0 Then RemoveSelected()

        Dim mappedBar As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Dock = DockStyle.Fill}
        StyleButton(_remove, "เอาออก", ButtonVariant.Secondary, IconKind.Trash)
        StyleButton(_clear, "ล้างทั้งหมด (ใช้ค่าเริ่มต้น)", ButtonVariant.Ghost, IconKind.Refresh)
        AddHandler _remove.Click, Sub() RemoveSelected()
        AddHandler _clear.Click, Sub() ClearCurrent()
        mappedBar.Controls.Add(_remove)
        mappedBar.Controls.Add(_clear)

        _searchHead.AutoSize = True
        _searchHead.Font = Theme.UiFont(10.0F, FontStyle.Bold)
        _searchHead.Margin = New Padding(0, 10, 0, 2)
        _searchHead.Text = "ค้นหารายการจาก HOSxP"

        Dim searchBar As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Dock = DockStyle.Fill}
        _search.Width = 320
        _search.Font = Theme.UiFont(10.5F)
        _search.Margin = New Padding(0, 6, 8, 4)
        AddHandler _search.KeyDown, Sub(s, ev)
                                        If ev.KeyCode = Keys.Enter Then
                                            ev.SuppressKeyPress = True
                                            RunSearch()
                                        End If
                                    End Sub
        StyleButton(_searchBtn, "ค้นหา", ButtonVariant.Secondary, IconKind.Search)
        AddHandler _searchBtn.Click, Sub() RunSearch()
        searchBar.Controls.Add(_search)
        searchBar.Controls.Add(_searchBtn)

        SetupGrid(_results, True)
        AddHandler _results.CellDoubleClick, Sub(s, ev) If ev.RowIndex >= 0 Then AddSelected()

        Dim addBar As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Dock = DockStyle.Fill}
        StyleButton(_add, "เพิ่มรายการที่เลือก", ButtonVariant.Primary, IconKind.Plus)
        StyleButton(_addTyped, "เพิ่มรหัสที่พิมพ์ (ขึ้นต้นด้วย)", ButtonVariant.Secondary, IconKind.Plus)
        AddHandler _add.Click, Sub() AddSelected()
        AddHandler _addTyped.Click, Sub() AddTyped()
        addBar.Controls.Add(_add)
        addBar.Controls.Add(_addTyped)

        right.Controls.Add(_title, 0, 0)
        right.Controls.Add(_used, 0, 1)
        right.Controls.Add(_default, 0, 2)
        right.Controls.Add(_mappedHead, 0, 3)
        right.Controls.Add(_mapped, 0, 4)
        right.Controls.Add(mappedBar, 0, 5)
        right.Controls.Add(_searchHead, 0, 6)
        right.Controls.Add(searchBar, 0, 7)
        right.Controls.Add(_results, 0, 8)
        right.Controls.Add(addBar, 0, 9)

        ' Dock: ตัวที่เพิ่มทีหลังจัดก่อน — Fill ก่อน แล้วซ้าย แล้วบน/ล่าง
        Controls.Add(right)
        Controls.Add(gap)
        Controls.Add(_tree)
        Controls.Add(bottom)
        Controls.Add(head)

        SetDetailEnabled(False)
    End Sub

    Private Sub SetDetailEnabled(enable As Boolean)
        For Each c As Control In New Control() {_mapped, _remove, _clear, _search, _searchBtn, _results, _add, _addTyped}
            c.Enabled = enable AndAlso Not _busy
        Next
        _addTyped.Visible = _current IsNot Nothing AndAlso _current.Group = MapGroup.Icd10
        _save.Enabled = Not _busy AndAlso _loaded
    End Sub

    '──────────────── โหลด ────────────────

    Private Async Function LoadMappingsAsync() As Task
        SetBusy(True, "กำลังโหลดค่าจับคู่…")
        Try
            Dim map = Await _repo.GetCodeMappingsAsync()
            _work.Clear()
            For Each d In MappingCatalog.All
                _work(d.Key) = map.Items(d.Key)
            Next
            _dirty.Clear()
            _tableExists = map.TableExists
            _loaded = True
            BuildTree()
            UpdateBanner()
            SetBusy(False, "")
        Catch ex As Exception
            SetBusy(False, "โหลดไม่สำเร็จ")
            ErrorDialog.ShowError(Me, "โหลดค่าจับคู่รหัสไม่สำเร็จ", ex)
        End Try
    End Function

    Private Sub UpdateBanner()
        Dim mapped = _work.Values.Where(Function(l) l.Count > 0).Count()
        If _tableExists Then
            _banner.ForeColor = Theme.SuccessText
            _banner.Text = $"จับคู่แล้ว {mapped} จาก {MappingCatalog.All.Count} เรื่อง"
            _createTable.Visible = False
        Else
            _banner.ForeColor = Theme.DangerText
            _banner.Text = "ยังไม่มีตาราง scph_notify_mapping ในฐานข้อมูล — ทุกเรื่องใช้ค่าเริ่มต้นอยู่ กดสร้างตารางก่อนบันทึก"
            _createTable.Visible = True
        End If
    End Sub

    Private Sub BuildTree()
        Dim selectedKey = _current?.Key
        _tree.BeginUpdate()
        _tree.Nodes.Clear()
        Dim selectNode As TreeNode = Nothing
        For Each g In [Enum].GetValues(GetType(MapGroup)).Cast(Of MapGroup)()
            Dim defs = MappingCatalog.All.Where(Function(d) d.Group = g).ToList()
            If defs.Count = 0 Then Continue For
            Dim parent = _tree.Nodes.Add(MappingCatalog.GroupTitle(g))
            parent.NodeFont = Theme.UiFont(10.0F, FontStyle.Bold)
            For Each d In defs
                Dim n = parent.Nodes.Add(NodeText(d))
                n.Tag = d
                StyleNode(n)
                If d.Key = selectedKey Then selectNode = n
            Next
            parent.Expand()
        Next
        _tree.EndUpdate()
        If selectNode IsNot Nothing Then
            _tree.SelectedNode = selectNode
        ElseIf _tree.Nodes.Count > 0 AndAlso _tree.Nodes(0).Nodes.Count > 0 Then
            _tree.SelectedNode = _tree.Nodes(0).Nodes(0)
        End If
    End Sub

    Private Function NodeText(d As MapDefinition) As String
        Dim n = _work(d.Key).Count
        Return d.Title & If(n > 0, $"   ✓ {n}", "") & If(_dirty.Contains(d.Key), "  *", "")
    End Function

    Private Sub StyleNode(n As TreeNode)
        Dim d = TryCast(n.Tag, MapDefinition)
        If d Is Nothing Then Return
        n.ForeColor = If(_work(d.Key).Count > 0, Theme.PrimaryText, Theme.TextSecondary)
    End Sub

    Private Sub RefreshNode(key As String)
        For Each parent As TreeNode In _tree.Nodes
            For Each n As TreeNode In parent.Nodes
                Dim d = TryCast(n.Tag, MapDefinition)
                If d IsNot Nothing AndAlso d.Key = key Then
                    n.Text = NodeText(d)
                    StyleNode(n)
                End If
            Next
        Next
        UpdateBanner()
        _status.Text = If(_dirty.Count > 0, $"แก้ไขแล้ว {_dirty.Count} เรื่อง — ยังไม่ได้บันทึก", "")
    End Sub

    '──────────────── เลือกเรื่อง ────────────────

    Private Sub TreeAfterSelect(sender As Object, e As TreeViewEventArgs)
        Dim d = TryCast(e.Node?.Tag, MapDefinition)
        If d Is Nothing Then Return
        _current = d
        _title.Text = $"{d.Title}  ·  {MappingCatalog.GroupTitle(d.Group)}"
        _used.Text = "ใช้ที่: " & d.UsedIn
        _default.Text = "ค่าเริ่มต้น (เมื่อไม่ได้เลือกรหัส): " & d.DefaultText
        _searchHead.Text = "ค้นหารายการจาก " & MappingCatalog.SourceText(d.Group)
        BindMapped()
        _results.Rows.Clear()
        _search.Text = SuggestSearch(d)
        SetDetailEnabled(True)
        RunSearch()
    End Sub

    ''' <summary>คำค้นเริ่มต้น — LAB / ยา ใช้ชื่อเรื่อง · กลุ่มอื่นรายการไม่มาก แสดงทั้งหมด</summary>
    Private Shared Function SuggestSearch(d As MapDefinition) As String
        Select Case d.Key
            Case MappingCatalog.LabHbA1c : Return "A1C"
            Case MappingCatalog.LabFbs : Return "FBS"
            Case MappingCatalog.LabMalb : Return "alb"
            Case MappingCatalog.LabChol : Return "Chol"
            Case MappingCatalog.LabLdl : Return "LDL"
            Case MappingCatalog.LabHdl : Return "HDL"
            Case MappingCatalog.LabTg : Return "Trig"
            Case MappingCatalog.LabCreatinine : Return "Creat"
            Case MappingCatalog.LabEgfr : Return "GFR"
            Case MappingCatalog.LabPotassium : Return "Potas"
            Case MappingCatalog.LabFerritin : Return "Ferritin"
            Case MappingCatalog.LabHbsAg : Return "HBs"
            Case MappingCatalog.LabAntiHcv : Return "HCV"
            Case MappingCatalog.LabHbvConfirm : Return "HBV"
            Case MappingCatalog.LabHcvConfirm : Return "HCV"
            Case MappingCatalog.LabCbc : Return "CBC"
            Case MappingCatalog.DrugClozapine : Return "Clozapine"
            Case MappingCatalog.DrugDm : Return "metformin"
            Case MappingCatalog.NonDrugHd : Return "dialysis"
            Case MappingCatalog.NonDrugCapd : Return "CAPD"
            Case MappingCatalog.PttypePrisoner : Return "ขัง"
            Case Else : Return ""
        End Select
    End Function

    Private Sub BindMapped()
        _mapped.Rows.Clear()
        If _current Is Nothing Then Return
        For Each i In _work(_current.Key)
            _mapped.Rows.Add(i.Code, i.Name)
        Next
        _mappedHead.Text = If(_work(_current.Key).Count = 0,
                              "รหัสที่จับคู่ไว้ — ยังไม่ได้เลือก (ใช้ค่าเริ่มต้น)",
                              $"รหัสที่จับคู่ไว้ ({_work(_current.Key).Count} รายการ) — ใช้เฉพาะรหัสเหล่านี้แทนค่าเริ่มต้น")
        _mapped.ClearSelection()
        GridStyler.FitToContent(_mapped, "code")
        MarkResults()
    End Sub

    '──────────────── ค้นหา ────────────────

    Private Async Sub RunSearch()
        If _current Is Nothing Then Return
        Dim id = Threading.Interlocked.Increment(_searchId)
        Dim target = _current
        _results.Rows.Clear()
        _status.Text = "กำลังค้นหา…"
        Try
            Dim list = Await _repo.SearchMapSourceAsync(target.Group, _search.Text, SearchRows)
            If id <> _searchId OrElse IsDisposed OrElse target IsNot _current Then Return
            For Each i In list
                _results.Rows.Add(i.Code, i.Name)
            Next
            _results.ClearSelection()
            GridStyler.FitToContent(_results, "code")
            MarkResults()
            _status.Text = If(list.Count = 0, "ไม่พบรายการ", If(list.Count >= SearchRows, $"แสดง {SearchRows} รายการแรก — พิมพ์คำค้นให้แคบลง", $"พบ {list.Count} รายการ")) &
                           If(_dirty.Count > 0, $" · แก้ไขแล้ว {_dirty.Count} เรื่อง ยังไม่ได้บันทึก", "")
        Catch ex As Exception
            If id <> _searchId OrElse IsDisposed Then Return
            _status.Text = "ค้นหาไม่สำเร็จ: " & ex.Message
        End Try
    End Sub

    ''' <summary>รายการที่จับคู่ไว้แล้วแสดงเป็นสีจาง</summary>
    Private Sub MarkResults()
        If _current Is Nothing Then Return
        Dim have = New HashSet(Of String)(_work(_current.Key).Select(Function(i) i.Code), StringComparer.OrdinalIgnoreCase)
        For Each r As DataGridViewRow In _results.Rows
            Dim already = have.Contains(CStr(r.Cells(0).Value))
            r.DefaultCellStyle.ForeColor = If(already, Theme.TextMuted, Theme.TextPrimary)
        Next
    End Sub

    '──────────────── แก้ไข ────────────────

    Private Sub AddSelected()
        If _current Is Nothing Then Return
        Dim list = _work(_current.Key)
        Dim added = 0
        For Each r As DataGridViewRow In _results.SelectedRows
            Dim code = CodeMap.SafeCode(CStr(r.Cells(0).Value))
            If code = "" OrElse list.Any(Function(i) String.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase)) Then Continue For
            list.Add(New MapItem With {.Code = code, .Name = CStr(If(r.Cells(1).Value, ""))})
            added += 1
        Next
        If added = 0 Then
            _status.Text = "เลือกรายการในตารางค้นหาก่อน (เลือกหลายรายการได้ด้วย Ctrl / Shift) แล้วกดเพิ่ม หรือดับเบิลคลิก"
            Return
        End If
        Changed()
    End Sub

    ''' <summary>ICD10: เพิ่มรหัสที่พิมพ์เป็น "ขึ้นต้นด้วย" (เช่น E11 = E110 ถึง E119)</summary>
    Private Sub AddTyped()
        If _current Is Nothing OrElse _current.Group <> MapGroup.Icd10 Then Return
        Dim code = CodeMap.SafeCode(_search.Text).Replace(".", "").ToUpperInvariant()
        If code = "" Then
            _status.Text = "พิมพ์รหัส ICD10 ในช่องค้นหาก่อน เช่น E11"
            Return
        End If
        Dim list = _work(_current.Key)
        If list.Any(Function(i) String.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase)) Then Return
        list.Add(New MapItem With {.Code = code, .Name = "(ขึ้นต้นด้วย " & code & ")"})
        Changed()
    End Sub

    Private Sub RemoveSelected()
        If _current Is Nothing Then Return
        Dim codes = _mapped.SelectedRows.Cast(Of DataGridViewRow)().Select(Function(r) CStr(r.Cells(0).Value)).ToList()
        If codes.Count = 0 Then
            _status.Text = "เลือกรหัสที่จะเอาออกก่อน"
            Return
        End If
        _work(_current.Key).RemoveAll(Function(i) codes.Contains(i.Code))
        Changed()
    End Sub

    Private Sub ClearCurrent()
        If _current Is Nothing OrElse _work(_current.Key).Count = 0 Then Return
        _work(_current.Key).Clear()
        Changed()
    End Sub

    Private Sub Changed()
        _dirty.Add(_current.Key)
        BindMapped()
        RefreshNode(_current.Key)
    End Sub

    '──────────────── บันทึก ────────────────

    Private Async Sub CreateTableClick(sender As Object, e As EventArgs)
        SetBusy(True, "กำลังสร้างตาราง…")
        Try
            Await _repo.ExecuteSchemaDdlAsync(DbSchemaSpec.CodeMappingTable().CreateSql)
            _tableExists = True
            UpdateBanner()
            SetBusy(False, "สร้างตาราง scph_notify_mapping แล้ว")
        Catch ex As Exception
            SetBusy(False, "สร้างตารางไม่สำเร็จ")
            ErrorDialog.ShowError(Me, "สร้างตาราง scph_notify_mapping ไม่สำเร็จ (ผู้ใช้ฐานข้อมูลอาจไม่มีสิทธิ์ CREATE)", ex)
        End Try
    End Sub

    Private Async Sub SaveClick(sender As Object, e As EventArgs)
        If _dirty.Count = 0 Then
            _status.Text = "ไม่มีการแก้ไข"
            Return
        End If
        If Not _tableExists Then
            MessageBox.Show(Me, "ยังไม่มีตาราง scph_notify_mapping — กด ""สร้างตาราง"" ด้านบนก่อน", Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        SetBusy(True, "กำลังบันทึก…")
        Dim user = If(AppSession.AdminUser?.LoginName, Environment.UserName)
        Try
            For Each key In _dirty.ToList()
                Await _repo.SaveCodeMappingAsync(key, _work(key), user)
                _dirty.Remove(key)
            Next
            Await CodeMappingService.LoadAsync()
            BuildTree()
            UpdateBanner()
            SetBusy(False, "บันทึกแล้ว — การแจ้งเตือนและหน้าต่าง ๆ ใช้รหัสใหม่ตั้งแต่การตรวจครั้งถัดไป")
            AppSession.NotifySettingsChanged()
            Dim m = AppSession.Monitor
            If m IsNot Nothing Then Await m.RefreshAsync(True)
        Catch ex As Exception
            BuildTree()
            SetBusy(False, "บันทึกไม่สำเร็จ")
            ErrorDialog.ShowError(Me, "บันทึกค่าจับคู่รหัสไม่สำเร็จ", ex)
        End Try
    End Sub

    Private Sub SetBusy(isBusy As Boolean, message As String)
        _busy = isBusy
        UseWaitCursor = isBusy
        _tree.Enabled = Not isBusy
        _createTable.Enabled = Not isBusy
        SetDetailEnabled(_current IsNot Nothing)
        If message IsNot Nothing Then _status.Text = message
    End Sub

End Class
