Attribute VB_Name = "Module1"
Dim f3(3) As Long
Sub SB(b() As Long)
    Dim gO() As Long
    ReDim gO(5)
    b = gO
End Sub
Public Sub HexDumpMain()
On Error Resume Next
f3(1) = 9
SB f3
Debug.Print Err.Number & " " & UBound(f3) & " " & f3(1)
End Sub
