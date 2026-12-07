Attribute VB_Name = "Module1"
Dim a(1) As String * 3
Sub P(x() As String * 3)
Debug.Print x(0)

x(0) = "abcdef"
End Sub
Public Sub HexDumpMain()
a(0) = "ab"
P a
Debug.Print a(0)
Debug.Print UBound(a)
End Sub
