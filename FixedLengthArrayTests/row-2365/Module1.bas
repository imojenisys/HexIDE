Attribute VB_Name = "Module1"
Dim a() As String * 3
Sub P(x() As String * 3)
Debug.Print x(0)
ReDim x(3)
x(3) = "abcdef"
End Sub
Public Sub HexDumpMain()
ReDim a(1)
a(0) = "ab"
P a
Debug.Print a(3)
Debug.Print UBound(a)
End Sub
