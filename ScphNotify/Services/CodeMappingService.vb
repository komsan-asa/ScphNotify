''' <summary>
''' ค่าจับคู่รหัสที่ใช้อยู่ (โหลดจากตาราง scph_notify_mapping ครั้งเดียวต่อการเชื่อมต่อ และหลังบันทึกที่หน้า "จับคู่รหัส")
''' อ่านได้จากทุกเธรด — Current เป็นชุดค่าที่ไม่ถูกแก้ เปลี่ยนค่า = สลับทั้งชุด
''' </summary>
Public NotInheritable Class CodeMappingService

    Private Sub New()
    End Sub

    Private Shared _current As CodeMap = CodeMap.Empty

    Public Shared ReadOnly Property Current As CodeMap
        Get
            Return _current
        End Get
    End Property

    Public Shared Event Changed As EventHandler

    ''' <summary>โหลดจากฐานข้อมูล — ไม่มีตาราง / อ่านไม่ได้ = ใช้ค่าเริ่มต้นทุกเรื่อง (ไม่โยนข้อผิดพลาด)</summary>
    Public Shared Async Function LoadAsync() As Task
        Dim repo = AppSession.Repository
        If repo Is Nothing Then Return
        Dim map As CodeMap
        Try
            map = Await repo.GetCodeMappingsAsync()
        Catch ex As Exception
            map = New CodeMap(Nothing, False, ex.Message)
        End Try
        SetCurrent(map)
    End Function

    Public Shared Sub SetCurrent(map As CodeMap)
        _current = If(map, CodeMap.Empty)
        ScreeningService.Invalidate()
        RaiseEvent Changed(Nothing, EventArgs.Empty)
    End Sub

    ''' <summary>รหัสแรกที่จับคู่ไว้ หรือ fallback ถ้ายังไม่จับคู่</summary>
    Public Shared Function FirstCode(key As String, fallback As String) As String
        Dim codes = _current.Codes(key)
        Return If(codes.Length > 0, codes(0), If(fallback, ""))
    End Function

End Class
