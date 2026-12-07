Attribute VB_Name = "Module1"
Dim x As Variant, arr(3)
Private Function F(ByVal tag As String, ByVal v As Variant) As Variant
    Debug.Print "  evaluated " & tag
    F = v
End Function
Private Sub Foo(a As Integer, Optional b As Integer = 2, Optional c)
    If IsMissing(c) Then
        Debug.Print "  a=" & a & " b=" & b & " c missing"
    Else
        Debug.Print "  a=" & a & " b=" & b & " c=" & c
    End If
End Sub
Private Function G(a As Long, b As Long) As Long
    G = a - b
End Function
Private Sub Inc(n As Long)
    n = n + 1
End Sub
Private Sub Pa(a As Integer, ParamArray x())
End Sub
Public Sub HexDumpMain()
x = Len(Expression:="abc")
End Sub
