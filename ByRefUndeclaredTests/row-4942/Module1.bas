Attribute VB_Name = "Module1"
Private Sub Bump(x)
    x = x + 1
End Sub
Private Sub Fill(ByRef s)
    s = "filled"
End Sub
Private Function BumpF(x)
    x = x + 1
    BumpF = x * 10
End Function
Private Sub Keep(ByVal x)
    x = 9
End Sub
Private Function Seven()
    Seven = 7
End Function
Private Sub Show()
    Bump a12
    Bump a12
    Debug.Print "a12 " & TypeName(a12) & " " & a12
    Fill b12
    Debug.Print "b12 " & TypeName(b12) & " " & b12
    Fill s:=c12
    Debug.Print "c12, named " & TypeName(c12) & " " & c12
    r = BumpF(d12)
    Debug.Print "d12, to a Function " & TypeName(d12) & " " & d12 & ", r " & r
    Bump (f12)
    Debug.Print "f12, parenthesised " & TypeName(f12)
    Keep h12
    Debug.Print "h12, to a ByVal parameter " & TypeName(h12)
    Bump Seven
    Debug.Print "Seven, a Function passed " & Seven
End Sub
Public Sub HexDumpMain()
Show
End Sub
