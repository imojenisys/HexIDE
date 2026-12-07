Attribute VB_Name = "Module1"
Dim k As C1, n As C1, o As Object, o2 As Object, h As H, got As C1, an As New C1
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Private Sub LetIt(x As C1)
    On Error Resume Next
    x = 6
    R "  x = 6, a ByRef x As C1"
End Sub
Private Function F() As C1
    On Error Resume Next
    Set F = New C1: F.Name = "F"
    F = 7
    R "  F = 7 in Function F() As C1"
End Function
Public Sub HexDumpMain()
On Error Resume Next
Debug.Print "class variable:"
Set k = New C1
k.Name = "k"
k = 5
R "  k = 5"
Debug.Print "  k Is Nothing " & (k Is Nothing) & ", k.Name " & k.Name
k = "x"
R "  k = ""x"""
Debug.Print "Nothing:"
n = 5
R "  n = 5, n Nothing"
Debug.Print "  n Is Nothing " & (n Is Nothing)
Debug.Print "As Object:"
Set o = New C1
o.Name = "o"
o = 5
R "  o = 5"
Debug.Print "  o Is Nothing " & (o Is Nothing)
o2 = 5
R "  o2 = 5, o2 Nothing"
Debug.Print "As New, untouched:"
an = 5
R "  an = 5"
an.Name = "an"
Debug.Print "ByRef parameter:"
LetIt k
Debug.Print "  k.Name after " & k.Name
Debug.Print "Function return:"
Set got = F()
Debug.Print "  got.Name " & got.Name
Debug.Print "a field:"
Set h = New H
Set h.o = New C1
h.o.Name = "h.o"
h.o = 8
R "  h.o = 8"
Debug.Print "  h.o Is Nothing " & (h.o Is Nothing)
With h
    .o = 9
    R "  .o = 9 in With h"
End With
h.LetInside
Debug.Print "releasing:"
Set k = Nothing
Set o = Nothing
Set got = Nothing
Set h = Nothing
Set an = Nothing
Debug.Print "end"
End Sub
