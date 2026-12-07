Attribute VB_Name = "Module1"
Dim b() As Long, c
Public Sub HexDumpMain()
ReDim b(1 To 3)
On Error Resume Next
c = UBound(b, "40000")
Debug.Print Err.Number
Debug.Print CStr(c)
End Sub
