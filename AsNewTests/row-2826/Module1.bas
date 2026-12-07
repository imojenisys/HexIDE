Attribute VB_Name = "Module1"
Public Made As Long
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Private Sub TakesRef(x As C1)
    Debug.Print "  in TakesRef, x Is Nothing " & (x Is Nothing)
End Sub
Private Sub TakesVal(ByVal x As C1)
    Debug.Print "  in TakesVal, x Is Nothing " & (x Is Nothing)
End Sub
Private Sub TakesVariant(ByVal x As Variant)
    Debug.Print "  in TakesVariant, TypeName(x) " & TypeName(x)
End Sub
Private Sub Untouched()
    Dim o As New C1
    Debug.Print "untouched:"
End Sub
Private Sub Uses()
    On Error Resume Next
    Dim o As New C1, p As C1, v As Variant
    Debug.Print "uses:"
    Debug.Print "  Is Nothing " & (o Is Nothing)
    Set o = Nothing
    Debug.Print "  TypeName " & TypeName(o)
    Set o = Nothing
    Debug.Print "  VarType " & VarType(o) & ", IsObject " & IsObject(o) & ", TypeOf Is C1 " & (TypeOf o Is C1)
    Set o = Nothing
    Set p = o: Debug.Print "  Set p = o, p Is Nothing " & (p Is Nothing)
    Set p = Nothing: Set o = Nothing
    Set v = o: Debug.Print "  Set v = o, TypeName(v) " & TypeName(v)
    Set v = Nothing: Set o = Nothing
    v = o: R "  v = o"
    Set o = Nothing
    TakesRef o: Debug.Print "  after TakesRef, o.Id " & o.Id
    Set o = Nothing
    TakesVal o
    Set o = Nothing
    TakesVariant o
    Set o = Nothing
    With o: .Name = "w": End With
    Set o = Nothing
    Debug.Print "  o Is p " & (o Is p)
    Set o = Nothing
    Debug.Print "  p Is o " & (p Is o)
    Debug.Print "  leaving"
End Sub
Private Sub NotUses()
    Dim o As New C1, q As New C1
    Debug.Print "not uses:"
    Set o = Nothing
    Debug.Print "  after Set o = Nothing, untouched"
    Set q = New C1
    Debug.Print "  after Set q = New C1"
    Debug.Print "  leaving"
End Sub
Public Sub HexDumpMain()
Untouched
Uses
NotUses
End Sub
