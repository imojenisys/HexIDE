Attribute VB_Name = "Module1"
Dim c
Dim s As String
Public Sub HexDumpMain()
c = "keep"
s = "keep"
On Error Resume Next
c = Len(Array(1))
Debug.Print Err.Number
Debug.Print s
End Sub
