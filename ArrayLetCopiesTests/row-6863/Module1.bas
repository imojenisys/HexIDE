Attribute VB_Name = "Module1"
Sub ScopeF()
    Dim a(1) As Foo, o
    Set a(0) = New Foo
    a(0).Name = "X0"
    Set a(1) = New Foo
    a(1).Name = "X1"
    For Each o In a
        Debug.Print "ScopeF: loop " & o.Name
        Exit For
    Next
    Debug.Print "ScopeF: after Exit For, TypeName(o) " & TypeName(o) & " " & o.Name
    Set a(0) = Nothing
    Debug.Print "ScopeF: after Set a(0) = Nothing"
End Sub
Sub ScopeG()
    Dim e, n(1) As Long, s
    For Each e In Array(1, 2)
    Next
    Debug.Print "ScopeG: after For Each over Array(1, 2), TypeName(e) " & TypeName(e)
    n(0) = 3: n(1) = 4
    For Each e In n
    Next
    Debug.Print "ScopeG: after For Each over a Long(), TypeName(e) " & TypeName(e)
    e = 9
    s = Split("")
    For Each e In s
    Next
    Debug.Print "ScopeG: after For Each over Split of nothing, e held 9, TypeName(e) " & TypeName(e)
End Sub
Public Sub HexDumpMain()
ScopeF
Debug.Print "after ScopeF"
End Sub
