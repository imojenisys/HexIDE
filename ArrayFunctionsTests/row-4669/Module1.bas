Attribute VB_Name = "Module1"
Dim d(1) As Long
Dim c
Public Sub HexDumpMain()
d(0) = 1
d(1) = 12
On Error Resume Next
c = Filter(d, "1")
Debug.Print Err.Number
End Sub
