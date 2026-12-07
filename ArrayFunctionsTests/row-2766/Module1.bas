Attribute VB_Name = "Module1"
Dim d() As String
Dim c
Public Sub HexDumpMain()
On Error Resume Next
c = Join(d, Null)
Debug.Print Err.Number
Debug.Print TypeName(c)
End Sub
