Attribute VB_Name = "Module1"
Dim d() As String
Dim c
Public Sub HexDumpMain()
ReDim d(1)
Erase d
On Error Resume Next
c = Join(d, Null)
Debug.Print Err.Number
Debug.Print TypeName(c)
End Sub
