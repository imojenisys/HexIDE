Attribute VB_Name = "Module1"
Dim d
Dim c
Public Sub HexDumpMain()
d = Split("")
On Error Resume Next
c = Join(d, Null)
Debug.Print Err.Number
Debug.Print TypeName(c)
End Sub
