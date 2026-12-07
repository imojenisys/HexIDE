Attribute VB_Name = "Module1"
Sub ScopeH()
    Dim a(0) As Foo, o
    Set a(0) = New Foo: a(0).Name = "H-array"
    Set o = New Foo: o.Name = "H-variant"
    Debug.Print "ScopeH: end (Dim a(0) As Foo, o)"
End Sub
Sub ScopeI()
    Dim o, a(0) As Foo
    Set o = New Foo: o.Name = "I-variant"
    Set a(0) = New Foo: a(0).Name = "I-array"
    Debug.Print "ScopeI: end (Dim o, a(0) As Foo)"
End Sub
Sub ScopeJ()
    Dim p As Foo, a(0) As Foo
    Set p = New Foo: p.Name = "J-object"
    Set a(0) = New Foo: a(0).Name = "J-array"
    Debug.Print "ScopeJ: end (Dim p As Foo, a(0) As Foo)"
End Sub
Sub ScopeK()
    Dim a(0) As Foo, p As Foo
    Set a(0) = New Foo: a(0).Name = "K-array"
    Set p = New Foo: p.Name = "K-object"
    Debug.Print "ScopeK: end (Dim a(0) As Foo, p As Foo)"
End Sub
Sub ScopeM()
    Dim p As Foo, q As Foo
    Set p = New Foo: p.Name = "M-first"
    Set q = New Foo: q.Name = "M-second"
    Debug.Print "ScopeM: end (Dim p As Foo, q As Foo)"
End Sub
Sub ScopeN()
    Dim a(0) As Foo, b(0) As Foo
    Set a(0) = New Foo: a(0).Name = "N-first"
    Set b(0) = New Foo: b(0).Name = "N-second"
    Debug.Print "ScopeN: end (Dim a(0) As Foo, b(0) As Foo)"
End Sub
Public Sub HexDumpMain()
ScopeH
Debug.Print "after ScopeH"
ScopeI
Debug.Print "after ScopeI"
ScopeJ
Debug.Print "after ScopeJ"
ScopeK
Debug.Print "after ScopeK"
ScopeM
Debug.Print "after ScopeM"
ScopeN
Debug.Print "after ScopeN"
End Sub
