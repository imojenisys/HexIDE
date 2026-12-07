Attribute VB_Name = "Module1"
Private Function T(ByVal tag As String, ByVal value As Variant) As Variant
    L tag
    T = value
End Function
Private Function Jag(ByVal tag As String) As Variant
    L tag
    Jag = Array(Array(1, 2), Array(3, Array(4, 5)))
End Function
Private Function NoArgs() As Variant
    L "NoArgs"
    NoArgs = Array(5, 6)
End Function
Private Function Opt(Optional ByVal n As Integer = 0) As Variant
    Opt = Array(n, n + 1)
End Function
Private Function TwoArgs(ByVal a As Integer, ByVal b As Integer) As Variant
    TwoArgs = Array(a, b, a + b)
End Function
Sub Main()
    On Error Resume Next
    Dim r, a, k As K1
    r = Empty: r = Jag("call")(T("i1", 1))(T("i2", 1))(T("i3", 0)): L "three groups = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = TwoArgs(T("a1", 1), T("a2", 2))(T("i", 2)): L "TwoArgs(a1, a2)(i) = " & r & " err " & Err.Number: Err.Clear
    a = Array(Array(1, 2), Array(3, 4))
    a(T("w1", 1))(T("w2", 0)) = T("rhs", 9): L "a(w1)(w2) = rhs -> " & a(1)(0) & " err " & Err.Number: Err.Clear
    r = Empty: r = NoArgs(1)(0): L "NoArgs(1)(0) = [" & r & "] err " & Err.Number: Err.Clear
    r = Empty: r = NoArgs(5): L "NoArgs(5) = [" & r & "] err " & Err.Number: Err.Clear
    r = Empty: r = NoArgs(): L "NoArgs() = " & TypeName(r) & " err " & Err.Number: Err.Clear
    NoArgs()(1) = 7: L "NoArgs()(1) = 7 err " & Err.Number: Err.Clear
    r = Empty: r = Opt(1): L "Opt(1) = " & TypeName(r) & " " & r(0) & " err " & Err.Number: Err.Clear
    r = Empty: r = Opt(1)(1): L "Opt(1)(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = Opt()(1): L "Opt()(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = TwoArgs(1, 2)(2): L "TwoArgs(1, 2)(2) = " & r & " err " & Err.Number: Err.Clear
    Set k = New K1
    r = Empty: r = k.Bag(1): L "k.Bag(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = k.Prop(1): L "k.Prop(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = k.Prop()(0): L "k.Prop()(0) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = k.Echo("m n")(1): L "k.Echo(""m n"")(1) = " & r & " err " & Err.Number: Err.Clear
    L "end"
End Sub
Private Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
