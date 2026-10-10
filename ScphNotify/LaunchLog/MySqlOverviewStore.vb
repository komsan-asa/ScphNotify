Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports System.Text
Imports System.Threading
Imports System.Threading.Tasks
Imports MySqlConnector

Namespace LaunchLog

    ''' <summary>
    ''' ภาพรวมของโปรแกรมนี้ในตารางรวมของทุกระบบ (ค่าเริ่มต้น db_log_backup.autoupdate_launch_log) — ใช้ MySqlConnector ตรง ไม่พึ่งชั้นฐานข้อมูลของโปรแกรม
    ''' (ไฟล์นี้เหมือนกันทุกโปรแกรมในชุด — คู่กับ OverviewKit.vb)
    '''
    ''' ตารางนี้เป็นของ win app ทุกตัวของโรงพยาบาล — โปรแกรมนี้ "เขียนอย่างเดียว":
    ''' ไม่สร้างตาราง ไม่แก้โครงสร้าง ไม่แก้/ลบแถวของระบบใด · ไม่พบตาราง = แจ้งปัญหา แล้วเก็บรายการไว้ในเครื่องจนกว่าจะเขียนได้
    ''' เขียนเฉพาะคอลัมน์ที่ตารางมีจริง และตัดข้อความตามความยาวของคอลัมน์จริง (อ่านจาก information_schema)
    '''
    ''' ส่งซ้ำ (หลังไม่แน่ใจว่าครั้งก่อนถึงหรือไม่) ไม่เกิดแถวซ้ำ: อ่าน entry_id จากต้น extra_json ของแถวของเครื่องนี้ก่อน แล้วข้ามแถวที่มีอยู่แล้ว
    ''' ทำเฉพาะครั้งแรกหลังเปิดโปรแกรมและหลังเขียนไม่สำเร็จ · ผู้ใช้ที่มีสิทธิ์แค่ INSERT ข้ามขั้นนี้
    ''' </summary>
    Public NotInheritable Class MySqlOverviewStore
        Implements IOverviewStore

        Public Shared ReadOnly Columns As String() = {
            "app_name", "app_version", "event_type", "status", "message", "duration_ms",
            "hostname", "ip_address", "mac_address", "win_user", "os_version", "exe_path",
            "hcode", "department", "extra_json", "client_time", "source"
        }

        Public Shared ReadOnly RequiredColumns As String() = {"app_name", "event_type"}
        Public Shared ReadOnly DuplicateWindow As TimeSpan = TimeSpan.FromDays(2)
        Private Shared ReadOnly MachineRefresh As TimeSpan = TimeSpan.FromHours(1)

        Private ReadOnly _connectionString As String
        Private ReadOnly _commandTimeout As Integer
        Private ReadOnly _schema As String
        Private ReadOnly _tableOnly As String
        Private ReadOnly _tableName As String
        Private ReadOnly _table As String
        Private ReadOnly _target As String
        Private ReadOnly _appName As String
        Private ReadOnly _hcode As String
        Private ReadOnly _department As String
        Private ReadOnly _server As String
        Private ReadOnly _lock As New Object()

        Private _layout As Dictionary(Of String, Integer)
        Private _machine As MachineIdentity
        Private _machineAt As Date = Date.MinValue
        Private _checkDuplicates As Boolean = True
        Private _canReadBack As Boolean = True

        Private Sub New(connectionString As String, commandTimeout As Integer, tableName As String, target As String,
                        appName As String, hcode As String, department As String, server As String)
            _connectionString = connectionString
            _commandTimeout = commandTimeout
            _tableName = If(tableName, "").Trim()
            Dim parts = _tableName.Split("."c)
            _schema = If(parts.Length = 2, parts(0), "")
            _tableOnly = If(parts.Length = 2, parts(1), _tableName)
            _table = If(_schema.Length > 0, "`" & _schema & "`.`" & _tableOnly & "`", "`" & _tableOnly & "`")
            _target = target
            _appName = appName
            _hcode = If(hcode, "").Trim()
            _department = If(department, "").Trim()
            _server = If(server, "").Trim()
        End Sub

        ''' <summary>สร้างจากการตั้งค่า — ถอดรหัสผ่านที่เก็บไว้ให้ · โยน ArgumentException เมื่อตั้งค่าไม่ครบหรือชื่อตารางไม่ถูกต้อง</summary>
        Public Shared Function FromConfig(cfg As OverviewConfig, defaultAppName As String) As MySqlOverviewStore
            If cfg Is Nothing Then Throw New ArgumentNullException(NameOf(cfg))
            Dim c = cfg.Clone()
            c.Normalize()
            If Not c.IsConfigured Then
                Throw New ArgumentException("ยังไม่ได้ตั้งค่าการเชื่อมต่อฐานข้อมูลที่เก็บ log (เครื่องแม่ข่าย และผู้ใช้)")
            End If
            If Not OverviewConfig.IsValidTableName(c.Table) Then
                Throw New ArgumentException("ชื่อตารางรวมไม่ถูกต้อง: """ & c.Table & """ (ใช้ได้เฉพาะ a-z, 0-9, _ และรูปแบบ ฐานข้อมูล.ตาราง)")
            End If
            Dim b As New MySqlConnectionStringBuilder With {
                .Server = c.Server, .Port = CUInt(c.Port), .Database = c.Database, .UserID = c.User, .Password = c.Password(),
                .CharacterSet = "utf8mb4", .ConnectionTimeout = CUInt(Math.Max(3, c.ConnectTimeoutSeconds)),
                .DefaultCommandTimeout = 30UI, .MaximumPoolSize = 2UI, .AllowUserVariables = False,
                .ApplicationName = If(String.IsNullOrWhiteSpace(defaultAppName), "Overview", defaultAppName)
            }
            Dim appName = If(String.IsNullOrWhiteSpace(c.AppName), If(defaultAppName, "").Trim(), c.AppName.Trim())
            Return New MySqlOverviewStore(b.ConnectionString, 30, c.Table, c.DescribeTarget(), appName, c.Hcode, c.Department, c.Server)
        End Function

        Public ReadOnly Property Target As String Implements IOverviewStore.Target
            Get
                Return _target
            End Get
        End Property

        Public ReadOnly Property TableName As String
            Get
                Return _tableName
            End Get
        End Property

        Public ReadOnly Property AppName As String
            Get
                Return _appName
            End Get
        End Property

#Region "  การเชื่อมต่อ  "

        Private Async Function OpenAsync(ct As CancellationToken) As Task(Of MySqlConnection)
            Dim conn As New MySqlConnection(_connectionString)
            Try
                Await conn.OpenAsync(ct).ConfigureAwait(False)
                Return conn
            Catch
                conn.Dispose()
                Throw
            End Try
        End Function

        Private Function NewCommand(conn As MySqlConnection, sql As String, p As Dictionary(Of String, Object)) As MySqlCommand
            Dim cmd = conn.CreateCommand()
            cmd.CommandText = sql
            cmd.CommandTimeout = _commandTimeout
            If p IsNot Nothing Then
                For Each kv In p
                    cmd.Parameters.AddWithValue("@" & kv.Key, If(kv.Value, DBNull.Value))
                Next
            End If
            Return cmd
        End Function

#End Region

#Region "  โครงสร้างตาราง  "

        Public NotInheritable Class ColumnInfo
            Public Property Name As String = ""
            Public Property DataType As String = ""
            Public Property MaxChars As Long = -1
            Public Property MaxBytes As Long = -1
        End Class

        Public Async Function EnsureReadyAsync(ct As CancellationToken) As Task Implements IOverviewStore.EnsureReadyAsync
            Dim layout = Await ReadLayoutAsync(ct).ConfigureAwait(False)
            SyncLock _lock
                _layout = layout
            End SyncLock
            Await RefreshMachineAsync().ConfigureAwait(False)
        End Function

        ''' <summary>อ่านคอลัมน์ของตารางรวม — ไม่พบตาราง หรือไม่ใช่ตารางแบบนี้ โยน InvalidOperationException ที่บอกวิธีแก้</summary>
        Public Async Function ReadLayoutAsync(ct As CancellationToken) As Task(Of Dictionary(Of String, Integer))
            Dim sql = "SELECT COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, CHARACTER_OCTET_LENGTH " &
                      "FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = " & If(_schema.Length > 0, "@s", "DATABASE()") & " AND TABLE_NAME = @t"
            Dim p As New Dictionary(Of String, Object) From {{"t", _tableOnly}}
            If _schema.Length > 0 Then p("s") = _schema
            Dim cols As New List(Of ColumnInfo)()
            Using conn = Await OpenAsync(ct).ConfigureAwait(False)
                Using cmd = NewCommand(conn, sql, p)
                    Using r = Await cmd.ExecuteReaderAsync(ct).ConfigureAwait(False)
                        While Await r.ReadAsync(ct).ConfigureAwait(False)
                            cols.Add(New ColumnInfo With {
                                .Name = If(r.IsDBNull(0), "", r.GetString(0)),
                                .DataType = If(r.IsDBNull(1), "", r.GetString(1)),
                                .MaxChars = If(r.IsDBNull(2), -1, Convert.ToInt64(r.GetValue(2), CultureInfo.InvariantCulture)),
                                .MaxBytes = If(r.IsDBNull(3), -1, Convert.ToInt64(r.GetValue(3), CultureInfo.InvariantCulture))})
                        End While
                    End Using
                End Using
            End Using
            If cols.Count = 0 Then
                Throw New InvalidOperationException(
                    "ไม่พบตารางรวม " & _tableName & " (หรือผู้ใช้ฐานข้อมูลไม่มีสิทธิ์ใช้ตารางนี้) — โปรแกรมไม่สร้างตารางรวมเอง: " &
                    "ตรวจชื่อตารางที่หน้าตั้งค่า หรือให้สิทธิ์ INSERT (GRANT SELECT, INSERT ON db_log_backup.autoupdate_launch_log TO ผู้ใช้)")
            End If
            Dim layout = LayoutOf(cols)
            Dim missing = RequiredColumns.Where(Function(c) Not layout.ContainsKey(c)).ToList()
            If missing.Count > 0 Then
                Throw New InvalidOperationException(
                    "ตาราง " & _tableName & " ไม่ใช่ตารางรวมแบบ autoupdate_launch_log (ไม่มีคอลัมน์ " & String.Join(", ", missing) & ") — ไม่เขียนลงไป ตรวจชื่อตารางรวมที่หน้าตั้งค่า")
            End If
            Return layout
        End Function

        Public Shared Function LayoutOf(cols As IEnumerable(Of ColumnInfo)) As Dictionary(Of String, Integer)
            Dim layout As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
            For Each c In cols
                If c Is Nothing OrElse String.IsNullOrWhiteSpace(c.Name) Then Continue For
                Dim limit = 0
                Select Case If(c.DataType, "").Trim().ToLowerInvariant()
                    Case "char", "varchar"
                        limit = CInt(Math.Max(1, Math.Min(60000, If(c.MaxChars > 0, c.MaxChars, 255))))
                    Case "tinytext", "text", "mediumtext", "longtext"
                        limit = CInt(Math.Max(1, Math.Min(60000, If(c.MaxBytes > 0, c.MaxBytes \ 4, 16000))))
                End Select
                layout(c.Name.Trim()) = limit
            Next
            Return layout
        End Function

        Private Async Function RefreshMachineAsync() As Task
            Dim due As Boolean
            SyncLock _lock
                due = _machine Is Nothing OrElse Date.Now - _machineAt > MachineRefresh OrElse Date.Now < _machineAt
            End SyncLock
            If Not due Then Return
            Dim found = Await Task.Run(Function() MachineIdentity.Detect(_server)).ConfigureAwait(False)
            SyncLock _lock
                _machine = found
                _machineAt = Date.Now
            End SyncLock
        End Function

        Private Function Machine() As MachineIdentity
            SyncLock _lock
                Return If(_machine, New MachineIdentity())
            End SyncLock
        End Function

#End Region

#Region "  เขียน  "

        Public Async Function WriteAsync(entries As IReadOnlyList(Of OverviewEntry), ct As CancellationToken) As Task(Of Integer) Implements IOverviewStore.WriteAsync
            Dim todo = If(entries, New List(Of OverviewEntry)()).Where(Function(e) e IsNot Nothing).ToList()
            If todo.Count = 0 Then Return 0

            Dim layout As Dictionary(Of String, Integer)
            SyncLock _lock
                layout = _layout
            End SyncLock
            If layout Is Nothing Then
                Await EnsureReadyAsync(ct).ConfigureAwait(False)
                SyncLock _lock
                    layout = _layout
                End SyncLock
            Else
                Await RefreshMachineAsync().ConfigureAwait(False)
            End If

            Try
                Using conn = Await OpenAsync(ct).ConfigureAwait(False)
                    If _checkDuplicates AndAlso _canReadBack AndAlso CanFindOwnRows(layout) Then
                        Try
                            Dim known = Await ExistingEntryIdsAsync(conn, layout, todo, ct).ConfigureAwait(False)
                            Dim before = todo.Count
                            todo = todo.Where(Function(e) Not known.Contains(e.EntryId)).ToList()
                            If todo.Count < before Then
                                OverviewLog.Info("ตารางรวม " & _tableName & ": ข้าม " & (before - todo.Count) & " แถวที่ส่งถึงแล้วในครั้งก่อน (ไม่เขียนซ้ำ)")
                            End If
                        Catch ex As Exception When IsDenied(ex)
                            _canReadBack = False
                            OverviewLog.Info("ผู้ใช้ฐานข้อมูลอ่านตารางรวม " & _tableName & " ไม่ได้ (มีสิทธิ์แค่ INSERT) — ข้ามการตรวจแถวซ้ำตอนส่งซ้ำ")
                        End Try
                    End If

                    Dim id = Machine()
                    For start = 0 To todo.Count - 1 Step OverviewWriter.BatchSize
                        Dim chunk = todo.Skip(start).Take(OverviewWriter.BatchSize).ToList()
                        Dim p As New Dictionary(Of String, Object)()
                        Dim sql = BuildInsertSql(_table, layout, chunk, p, id, _appName, _hcode, _department)
                        Using cmd = NewCommand(conn, sql, p)
                            Await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(False)
                        End Using
                    Next
                End Using
            Catch
                _checkDuplicates = True
                Throw
            End Try
            _checkDuplicates = False
            Return todo.Count
        End Function

        Private Shared Function CanFindOwnRows(layout As Dictionary(Of String, Integer)) As Boolean
            Return layout.ContainsKey("hostname") AndAlso layout.ContainsKey("log_time") AndAlso layout.ContainsKey("extra_json")
        End Function

        Private Async Function ExistingEntryIdsAsync(conn As MySqlConnection, layout As Dictionary(Of String, Integer),
                                                     entries As IList(Of OverviewEntry), ct As CancellationToken) As Task(Of HashSet(Of String))
            Dim oldest = entries.Select(Function(e) ClientTime(e)).Min()
            Dim sql = "SELECT SUBSTRING(extra_json, 1, 64) FROM " & _table & " WHERE hostname = @h AND log_time >= @since AND app_name = @a"
            Dim p As New Dictionary(Of String, Object) From {
                {"h", HostnameOf(entries(0), layout)}, {"since", oldest - DuplicateWindow}, {"a", Cut(_appName, layout, "app_name")}}
            Dim result As New HashSet(Of String)(StringComparer.Ordinal)
            Using cmd = NewCommand(conn, sql, p)
                Using r = Await cmd.ExecuteReaderAsync(ct).ConfigureAwait(False)
                    While Await r.ReadAsync(ct).ConfigureAwait(False)
                        Dim head = If(r.IsDBNull(0), "", r.GetString(0))
                        Dim id = OverviewBuilder.EntryIdOf(head)
                        If id.Length > 0 Then result.Add(id)
                    End While
                End Using
            End Using
            Return result
        End Function

        Private Shared Function IsDenied(ex As Exception) As Boolean
            Return If(ex.Message, "").IndexOf("command denied", StringComparison.OrdinalIgnoreCase) >= 0
        End Function

        ''' <summary>คำสั่ง INSERT IGNORE หลายแถว เฉพาะคอลัมน์ที่ตารางมี — ทุกค่าเป็นพารามิเตอร์ (@r0c0, @r0c1 …)</summary>
        Public Shared Function BuildInsertSql(quotedTable As String, layout As Dictionary(Of String, Integer), entries As IList(Of OverviewEntry),
                                              p As Dictionary(Of String, Object), machine As MachineIdentity, appName As String,
                                              Optional hcode As String = "", Optional department As String = "") As String
            Dim cols = Columns.Where(Function(c) layout.ContainsKey(c)).ToList()
            Dim sb As New StringBuilder()
            sb.Append("INSERT IGNORE INTO ").Append(quotedTable).Append(" (").Append(String.Join(", ", cols)).Append(") VALUES ")
            For i = 0 To entries.Count - 1
                Dim values = ValuesOf(entries(i), cols, layout, machine, appName, hcode, department)
                sb.Append(If(i = 0, "(", ", ("))
                For c = 0 To values.Length - 1
                    Dim name = "r" & i.ToString(CultureInfo.InvariantCulture) & "c" & c.ToString(CultureInfo.InvariantCulture)
                    p(name) = values(c)
                    If c > 0 Then sb.Append(", ")
                    sb.Append("@").Append(name)
                Next
                sb.Append(")")
            Next
            Return sb.ToString()
        End Function

        Public Shared Function ValuesOf(e As OverviewEntry, cols As IList(Of String), layout As Dictionary(Of String, Integer),
                                        machine As MachineIdentity, appName As String,
                                        Optional hcode As String = "", Optional department As String = "") As Object()
            Dim m = If(machine, New MachineIdentity())
            Dim values(cols.Count - 1) As Object
            For i = 0 To cols.Count - 1
                Dim c = cols(i)
                Dim v As Object
                Select Case c
                    Case "app_name" : v = Cut(appName, layout, c)
                    Case "app_version" : v = TextOrNull(e.AppVersion, layout, c)
                    Case "event_type" : v = Cut(e.EventType, layout, c)
                    Case "status" : v = TextOrNull(e.Status, layout, c)
                    Case "message" : v = TextOrNull(OverviewBuilder.MessageOf(e), layout, c)
                    Case "duration_ms"
                        Dim d = OverviewBuilder.DurationOf(e)
                        v = If(d.HasValue, CObj(d.Value), Nothing)
                    Case "hostname" : v = HostnameOf(e, layout)
                    Case "ip_address" : v = TextOrNull(m.Ip, layout, c)
                    Case "mac_address" : v = TextOrNull(m.MacAddress, layout, c)
                    Case "win_user" : v = TextOrNull(e.WindowsUser, layout, c)
                    Case "os_version" : v = TextOrNull(m.OsVersion, layout, c)
                    Case "exe_path" : v = TextOrNull(m.ExePath, layout, c)
                    Case "hcode" : v = TextOrNull(hcode, layout, c)
                    Case "department" : v = TextOrNull(department, layout, c)
                    Case "extra_json"
                        Dim limit = 0
                        layout.TryGetValue(c, limit)
                        Dim json = OverviewBuilder.ExtraJson(e, limit)
                        v = If(json.Length = 0, Nothing, CObj(json))
                    Case "client_time" : v = ClientTime(e)
                    Case "source" : v = Cut(OverviewBuilder.SourceDb, layout, c)
                    Case Else : v = Nothing
                End Select
                values(i) = v
            Next
            Return values
        End Function

        Private Shared Function ClientTime(e As OverviewEntry) As Date
            Return If(e.StartedAt.Year < 2000, Date.Now, e.StartedAt)
        End Function

        Private Shared Function HostnameOf(e As OverviewEntry, layout As Dictionary(Of String, Integer)) As Object
            Dim host = If(String.IsNullOrWhiteSpace(e.MachineName), Environment.MachineName, e.MachineName)
            Return TextOrNull(host, layout, "hostname")
        End Function

        Private Shared Function Cut(value As String, layout As Dictionary(Of String, Integer), column As String) As String
            Dim limit = 0
            layout.TryGetValue(column, limit)
            Dim s = OverviewBuilder.OneLine(If(value, "")).Trim()
            Return If(limit > 0, OverviewBuilder.Cut(s, limit), s)
        End Function

        Private Shared Function TextOrNull(value As String, layout As Dictionary(Of String, Integer), column As String) As Object
            Dim s = Cut(value, layout, column)
            Return If(s.Length = 0, Nothing, CObj(s))
        End Function

#End Region

#Region "  ทดสอบจากหน้าตั้งค่า  "

        ''' <summary>
        ''' ทดสอบตารางรวม: ตาราง/คอลัมน์ → เขียนแถวตัวอย่างในทรานแซกชันแล้วยกเลิก (InnoDB) — ไม่ทิ้งแถวทดสอบไว้
        ''' คืนข้อความอธิบายผล (โยน exception เมื่อไม่ผ่าน)
        ''' </summary>
        Public Async Function TestAsync(sample As OverviewEntry, ct As CancellationToken) As Task(Of String)
            Dim layout = Await ReadLayoutAsync(ct).ConfigureAwait(False)
            SyncLock _lock
                _layout = layout
            End SyncLock
            Await RefreshMachineAsync().ConfigureAwait(False)
            Dim id = Machine()

            Dim engine = ""
            Dim tried As String
            Using conn = Await OpenAsync(ct).ConfigureAwait(False)
                Dim p As New Dictionary(Of String, Object) From {{"t", _tableOnly}}
                If _schema.Length > 0 Then p("s") = _schema
                Using cmd = NewCommand(conn, "SELECT ENGINE FROM information_schema.TABLES WHERE TABLE_SCHEMA = " &
                                             If(_schema.Length > 0, "@s", "DATABASE()") & " AND TABLE_NAME = @t", p)
                    Dim o = Await cmd.ExecuteScalarAsync(ct).ConfigureAwait(False)
                    engine = If(o Is Nothing OrElse o Is DBNull.Value, "", Convert.ToString(o, CultureInfo.InvariantCulture))
                End Using

                If sample IsNot Nothing AndAlso String.Equals(engine, "InnoDB", StringComparison.OrdinalIgnoreCase) Then
                    Using tx = Await conn.BeginTransactionAsync(ct).ConfigureAwait(False)
                        Dim ip As New Dictionary(Of String, Object)()
                        Dim insert = BuildInsertSql(_table, layout, New List(Of OverviewEntry) From {sample}, ip, id, _appName, _hcode, _department)
                        Using cmd = NewCommand(conn, insert, ip)
                            cmd.Transaction = tx
                            Await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(False)
                        End Using
                        Await tx.RollbackAsync(ct).ConfigureAwait(False)
                    End Using
                    tried = " · ทดสอบเขียนแล้วยกเลิก (ไม่ทิ้งแถวทดสอบไว้)"
                Else
                    tried = " · ตารางเป็น " & If(String.IsNullOrEmpty(engine), "?", engine) & " — ข้ามการทดสอบเขียน (ยกเลิกแถวทดสอบไม่ได้)"
                End If
            End Using

            Dim absent = Columns.Where(Function(c) Not layout.ContainsKey(c)).ToList()
            Dim host = If(sample Is Nothing OrElse String.IsNullOrWhiteSpace(sample.MachineName), Environment.MachineName, sample.MachineName)
            Return "ตารางรวม " & _tableName & " พร้อมใช้" & tried & Environment.NewLine &
                   "ส่งในชื่อ " & _appName & " · เครื่อง " & host &
                   If(id.Ip.Length > 0, " · " & id.Ip, "") & If(id.MacAddress.Length > 0, " · " & id.MacAddress, "") &
                   If(absent.Count > 0, " · ตารางไม่มีคอลัมน์ " & String.Join(", ", absent) & " (ข้ามไป)", "")
        End Function

#End Region

#Region "  ข้อความ  "

        ''' <summary>ข้อความผิดพลาดของตารางรวมเป็นภาษาไทยที่บอกวิธีแก้</summary>
        Public Shared Function FriendlyError(message As String) As String
            Dim m = If(message, "").Trim()
            If m.Length = 0 Then Return ""
            Dim has = Function(part As String) m.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0
            If has("ไม่พบตารางรวม") OrElse has("ไม่ใช่ตารางรวม") OrElse has("ยังไม่ได้ตั้งค่า") Then Return m
            If has("doesn't exist") Then Return "ไม่พบตารางรวมบนเครื่องแม่ข่าย — ตรวจชื่อตารางที่หน้าตั้งค่า (โปรแกรมไม่สร้างตารางรวมเอง)"
            If has("INSERT command denied") Then Return "ผู้ใช้ฐานข้อมูลไม่มีสิทธิ์เพิ่มข้อมูลในตารางรวม — ให้สิทธิ์ INSERT (GRANT SELECT, INSERT ON db_log_backup.autoupdate_launch_log TO ผู้ใช้)"
            If has("command denied") Then Return "ผู้ใช้ฐานข้อมูลไม่มีสิทธิ์ใช้ตารางรวม — ให้สิทธิ์ SELECT, INSERT บนตารางรวม (" & m & ")"
            If has("Unable to connect") OrElse has("Connect Timeout") OrElse has("timed out") OrElse has("No such host") OrElse has("actively refused") Then
                Return "ติดต่อเครื่องแม่ข่ายฐานข้อมูลที่เก็บ log ไม่ได้ (เครือข่าย หรือเครื่องแม่ข่ายปิดอยู่)"
            End If
            If has("caching_sha2_password") OrElse has("RSA public key") Then
                Return "เซิร์ฟเวอร์ MySQL 8 ต้องการการเชื่อมต่อแบบเข้ารหัส (TLS) สำหรับผู้ใช้นี้ แต่เซิร์ฟเวอร์ปิด TLS ไว้ — ให้ผู้ดูแลเปิด TLS หรือสร้างผู้ใช้ด้วย mysql_native_password"
            End If
            If has("Access denied") Then Return "ชื่อผู้ใช้หรือรหัสผ่านของฐานข้อมูลที่เก็บ log ไม่ถูกต้อง หรือผู้ใช้นี้ไม่ได้รับอนุญาตให้ต่อจากเครื่องนี้"
            If has("Unknown database") Then Return "ไม่พบฐานข้อมูลที่ตั้งไว้บนเครื่องแม่ข่าย — ตรวจชื่อฐานข้อมูล (ค่าเริ่มต้น " & OverviewConfig.DefaultDatabase & ")"
            Return m
        End Function

        ''' <summary>บรรทัดสถานะของตัวเขียนสำหรับหน้าตั้งค่า เช่น "ส่งล่าสุด 08:30:12 · ส่งแล้ว 120 รายการตั้งแต่เปิดโปรแกรม"</summary>
        Public Shared Function StatusText(st As OverviewWriterStatus, now As Date) As String
            If st Is Nothing Then Return ""
            Dim n = Function(v As Integer) v.ToString("#,0", CultureInfo.InvariantCulture)
            Dim t = Function(d As Date) If(d.Date = now.Date, d.ToString("HH:mm:ss", CultureInfo.InvariantCulture), d.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture))
            Dim pending = If(st.Pending > 0, " · เก็บไว้ในเครื่อง " & n(st.Pending) & " รายการ (ส่งตามไปเมื่อต่อได้)", "")
            Dim dropped = If(st.Dropped > 0, " · ทิ้งรายการเก่าไปแล้ว " & n(st.Dropped) & " รายการ (ค้างนานเกิน)", "")
            If Not st.Enabled Then
                Return "ปิดอยู่ — ไม่ส่งเข้าตารางรวม" & If(st.Pending > 0, " (มีรายการค้างในเครื่อง " & n(st.Pending) & " รายการ จะส่งเมื่อเปิดใช้)", "")
            End If
            If st.Problem.Length > 0 Then Return "ยังส่งไม่ได้ — " & st.Problem & pending
            If st.LastError.Length > 0 Then
                Return "ส่งไม่สำเร็จ — " & FriendlyError(st.LastError) & pending & If(st.RetryAt.HasValue, " · ลองใหม่ " & t(st.RetryAt.Value), "") & dropped
            End If
            If st.LastSuccessAt.HasValue Then
                Return "ส่งล่าสุด " & t(st.LastSuccessAt.Value) & " · ส่งแล้ว " & n(st.Written) & " รายการตั้งแต่เปิดโปรแกรม" &
                       If(st.Pending > 0, " · รอส่ง " & n(st.Pending) & " รายการ", "") & dropped
            End If
            If st.Pending > 0 Then Return "กำลังส่ง " & n(st.Pending) & " รายการ…" & dropped
            Return "เปิดอยู่ — ส่งเหตุการณ์ตั้งแต่ตอนนี้ (รอบการทำงานถัดไป)"
        End Function

#End Region

    End Class

End Namespace
