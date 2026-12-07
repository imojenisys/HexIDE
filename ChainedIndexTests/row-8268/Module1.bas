Attribute VB_Name = "Module1"
Private Function V3() As Variant
    V3 = Array(10, 20, 30)
End Function
Private Function T3() As Long()
    Dim a(2) As Long
    a(0) = 100: a(1) = 200: a(2) = 300
    T3 = a
End Function
Private Function Jag() As Variant
    Jag = Array(Array(1, 2), Array(3, Array(4, 5)))
End Function
Private Function Col() As Collection
    Dim c As New Collection
    c.Add "alpha", "a": c.Add "beta", "b"
    Set Col = c
End Function
Private Function NoArgs() As Variant
    NoArgs = Array(5, 6)
End Function
Private Function WithArg(ByVal n As Integer) As Variant
    WithArg = Array(n, n * 2, n * 3)
End Function
Private Function Scalar() As Integer
    Scalar = 42
End Function
Private Function VScalar() As Variant
    VScalar = 42
End Function
Private Function VStr() As Variant
    VStr = "abc"
End Function
Sub Main()
    On Error Resume Next
    Dim s As String, r, a, k As K1, v
    s = "x y z"
    r = Empty: r = Split(s)(0): L "Split(s)(0) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = Split(s)(2): L "Split(s)(2) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = Split(s)(3): L "Split(s)(3) = [" & r & "] err " & Err.Number: Err.Clear
    r = Empty: r = Split(s, " ")(1): L "Split(s, "" "")(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = Array(1, 2)(1): L "Array(1, 2)(1) = " & r & " " & TypeName(r) & " err " & Err.Number: Err.Clear
    r = Empty: r = V3()(2): L "V3()(2) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = V3()(-1): L "V3()(-1) = [" & r & "] err " & Err.Number: Err.Clear
    r = Empty: r = T3()(1): L "T3()(1) = " & r & " " & TypeName(r) & " err " & Err.Number: Err.Clear
    r = Empty: r = Jag()(1)(0): L "Jag()(1)(0) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = Jag()(1)(1)(1): L "Jag()(1)(1)(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = WithArg(4)(2): L "WithArg(4)(2) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = NoArgs()(1): L "NoArgs()(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = NoArgs(1): L "NoArgs(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = Col()(2): L "Col()(2) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = Col()("a"): L "Col()(""a"") = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = VScalar()(0): L "VScalar()(0) = [" & r & "] err " & Err.Number: Err.Clear
    r = Empty: r = VStr()(0): L "VStr()(0) = [" & r & "] err " & Err.Number: Err.Clear
    r = Empty: r = Split(s)(0, 1): L "Split(s)(0, 1) = [" & r & "] err " & Err.Number: Err.Clear
    r = Empty: r = Split(s)("1"): L "Split(s)(""1"") = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = Split(s)(1.5): L "Split(s)(1.5) = " & r & " err " & Err.Number: Err.Clear
    Set k = New K1
    r = Empty: r = k.Items()(1): L "k.Items()(1) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = k.Items(2): L "k.Items(2) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = k.Typed()(2): L "k.Typed()(2) = " & r & " err " & Err.Number: Err.Clear
    r = Empty: r = k.Bag()(2): L "k.Bag()(2) = " & r & " err " & Err.Number: Err.Clear
    ' Writing through a chain of indexes into an array of arrays.
    a = Array(Array(1, 2), Array(3, 4))
    a(1)(0) = 9: L "a(1)(0) = 9 -> a(1)(0) " & a(1)(0) & " err " & Err.Number: Err.Clear
    r = Empty: r = a(0)(1): L "a(0)(1) = " & r & " err " & Err.Number: Err.Clear
    v = a(1): v(1) = 99: L "v = a(1): v(1) = 99 -> a(1)(1) " & a(1)(1) & " err " & Err.Number: Err.Clear
    ' The order: the call, then its index.
    L "Split(Trace(""p q""))(Idx()) = " & Split(Trace("p q"))(Idx())
    L "end"
End Sub
Private Function Trace(ByVal t As String) As String
    L "Trace"
    Trace = t
End Function
Private Function Idx() As Integer
    L "Idx"
    Idx = 1
End Function
Private Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
