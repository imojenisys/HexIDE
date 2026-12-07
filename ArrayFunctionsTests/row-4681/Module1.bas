Attribute VB_Name = "Module1"
Dim d(1, 1) As String
Dim c
Public Sub HexDumpMain()
On Error Resume Next
c = Join(d, "-")
Debug.Print Err.Number
End Sub
