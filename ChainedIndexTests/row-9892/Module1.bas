Attribute VB_Name = "Module1"
Private Function T(ByVal tag As String, ByVal value As Variant) As Variant
    L tag
    T = value
End Function
Private Function F1(ByVal a As Variant) As Variant
    L "F1 body"
    F1 = Array(Array(a, 1), Array(2, 3))
End Function
Private Function F2(ByVal a As Variant, ByVal b As Variant) As Variant
    L "F2 body"
    F2 = Array(Array(a, b), Array(2, 3))
End Function
Private Function F3(ByVal a As Variant, ByVal b As Variant, ByVal c As Variant) As Variant
    L "F3 body"
    F3 = Array(a, b, c)
End Function
Private Function G2(ByVal a As Variant, ByVal b As Variant) As Variant
    Dim m(1, 1) As Variant
    L "G2 body"
    m(0, 0) = a: m(0, 1) = b: m(1, 0) = 2: m(1, 1) = 3
    G2 = m
End Function
Sub Main()
    On Error Resume Next
    Dim r, a, arr(2, 2) As Integer, b2(1, 1) As Integer
    L "-- F3(a1, a2, a3)": r = F3(T("a1", 1), T("a2", 2), T("a3", 3))
    L "-- F3(a1, a2, a3)(i)": r = F3(T("a1", 1), T("a2", 2), T("a3", 3))(T("i", 0))
    L "-- F2(a1, a2)(i1)(i2)": r = F2(T("a1", 1), T("a2", 2))(T("i1", 0))(T("i2", 0))
    L "-- F1(a1)(i1)(i2)": r = F1(T("a1", 1))(T("i1", 0))(T("i2", 0))
    L "-- G2(a1, a2)(i1, i2)": r = G2(T("a1", 1), T("a2", 2))(T("i1", 0), T("i2", 1))
    L "-- Split(s, d)(i)": r = Split(T("s", "x y"), T("d", " "))(T("i", 1))
    L "-- arr(i1, i2) read": r = arr(T("i1", 0), T("i2", 1))
    L "-- arr(i1, i2) = rhs": arr(T("i1", 0), T("i2", 1)) = T("rhs", 5)
    a = Array(Array(1, Array(2, 3)), 4)
    L "-- a(w1)(w2)(w3) = rhs": a(T("w1", 0))(T("w2", 1))(T("w3", 0)) = T("rhs", 9)
    L "-- a(w1)(w2) = rhs": a(T("w1", 0))(T("w2", 0)) = T("rhs", 8)
    L "-- r = a(i1)(i2)(i3)": r = a(T("i1", 0))(T("i2", 1))(T("i3", 1))
    L "end " & Err.Number
End Sub
Private Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
