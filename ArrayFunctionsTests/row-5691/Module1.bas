Attribute VB_Name = "Module1"
Dim d
Dim e, c, n
Public Sub HexDumpMain()
On Error Resume Next
c = Filter(Array(), "a", True, 2)
Debug.Print Err.Number
Debug.Print VarType(c)
n = UBound(c)
Debug.Print Err.Number
End Sub
