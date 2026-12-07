Attribute VB_Name = "Module1"
Dim a As C1, b As Object, got As Object
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Private Sub RefObject(x As Object)
    On Error Resume Next
    x = 1
    R "  x = 1, ByRef x As Object"
End Sub
Private Sub ValObject(ByVal x As Object)
    On Error Resume Next
    x = 2
    R "  x = 2, ByVal x As Object"
    Debug.Print "  x Is Nothing " & (x Is Nothing)
End Sub
Private Sub ValClass(ByVal x As C1)
    On Error Resume Next
    x = 3
    R "  x = 3, ByVal x As C1"
End Sub
Private Function FObject() As Object
    On Error Resume Next
    Dim c As C1
    Set c = New C1: c.Name = "FObject"
    Set FObject = c
    Set c = Nothing
    FObject = 6
    R "  FObject = 6, As Object"
    Debug.Print "  TypeName(FObject) " & TypeName(FObject)
End Function
Public Sub HexDumpMain()
On Error Resume Next
Set a = New C1
a.Name = "a"
Set b = New C1
b.Name = "b"
Debug.Print "parameters:"
RefObject b
Debug.Print "  b Is Nothing " & (b Is Nothing)
ValObject a
ValClass a
Debug.Print "  a Is Nothing " & (a Is Nothing)
Debug.Print "return name:"
Set got = FObject()
Debug.Print "  TypeName(got) " & TypeName(got)
Set got = Nothing
Set a = Nothing
Set b = Nothing
Debug.Print "end"
End Sub
