Attribute VB_Name = "Module1"
Dim buf(3) As Byte
Sub Grow(b() As Byte)
    On Error Resume Next
    ReDim b("x")
    Debug.Print Err.Number
End Sub
Public Sub HexDumpMain()
Grow buf
Debug.Print UBound(buf)
End Sub
