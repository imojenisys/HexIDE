Attribute VB_Name = "Module1"
Dim a() As Long, m() As Long, bb() As Long, c() As Long, u() As Long, s() As String, w() As Variant
Dim e As Long, i As Integer
Private Function B(ByRef x As Variant) As String
    On Error Resume Next
    Dim s As String, n As Integer, e As Long
    n = 0
    Do
        n = n + 1
        e = UBound(x, n)
        If Err.Number <> 0 Then Exit Do
        If n > 1 Then s = s & ","
        s = s & LBound(x, n) & " To " & e
    Loop
    Err.Clear
    B = "(" & s & ")"
End Function
Public Sub HexDumpMain()
On Error Resume Next
ReDim a(2)
a(2) = 7
Err.Clear
ReDim Preserve a(4)
e = Err.Number
Err.Clear
Debug.Print "grow: err " & e & " " & B(a) & " a(2) " & a(2) & " a(4) " & TypeName(a(4)) & " " & a(4)
ReDim c(4)
c(1) = 1
c(4) = 4
Err.Clear
ReDim Preserve c(2)
e = Err.Number
Err.Clear
Debug.Print "shrink: err " & e & " " & B(c) & " c(1) " & c(1)
Err.Clear
i = c(4)
Debug.Print "c(4) after: err " & Err.Number
ReDim c(4)
Err.Clear
ReDim Preserve c(-1)
e = Err.Number
Err.Clear
Debug.Print "shrink to none: err " & e & " " & B(c)
ReDim m(1, 2)
m(1, 2) = 5
m(0, 1) = 6
Err.Clear
ReDim Preserve m(1, 4)
e = Err.Number
Err.Clear
Debug.Print "2-D last upper: err " & e & " " & B(m) & " m(1,2) " & m(1, 2) & " m(0,1) " & m(0, 1)
ReDim m(1, 2)
m(1, 2) = 5
Err.Clear
ReDim Preserve m(2, 2)
e = Err.Number
Err.Clear
Debug.Print "2-D first upper: err " & e & " " & B(m) & " m(1,2) " & m(1, 2)
ReDim m(1, 2)
Err.Clear
ReDim Preserve m(1, 1 To 2)
e = Err.Number
Err.Clear
Debug.Print "2-D last lower: err " & e & " " & B(m)
ReDim m(1, 2)
Err.Clear
ReDim Preserve m(4)
e = Err.Number
Err.Clear
Debug.Print "2-D to 1-D: err " & e & " " & B(m)
ReDim bb(1 To 3)
bb(2) = 5
Err.Clear
ReDim Preserve bb(2 To 5)
e = Err.Number
Err.Clear
Debug.Print "lower up: err " & e & " " & B(bb) & " bb(2) " & bb(2)
ReDim bb(1 To 3)
Err.Clear
ReDim Preserve bb(0 To 5)
e = Err.Number
Err.Clear
Debug.Print "lower down: err " & e & " " & B(bb)
ReDim bb(1 To 3)
bb(2) = 5
Err.Clear
ReDim Preserve bb(1 To 6)
e = Err.Number
Err.Clear
Debug.Print "same lower: err " & e & " " & B(bb) & " bb(2) " & bb(2)
Err.Clear
ReDim Preserve u(3)
e = Err.Number
Err.Clear
Debug.Print "unallocated: err " & e & " " & B(u)
ReDim s(1)
s(1) = "x"
Err.Clear
ReDim Preserve s(3)
e = Err.Number
Err.Clear
Debug.Print "String: err " & e & " s(1) " & s(1) & " s(3) [" & s(3) & "]"
ReDim w(1)
w(1) = 2
Err.Clear
ReDim Preserve w(3)
e = Err.Number
Err.Clear
Debug.Print "Variant array: err " & e & " w(1) " & TypeName(w(1)) & " w(3) " & TypeName(w(3))
ReDim a(2)
a(1) = 5
Err.Clear
ReDim Preserve a(2147483647)
e = Err.Number
Err.Clear
Debug.Print "too big: err " & e & " " & B(a) & " a(1) " & a(1)
ReDim a(2)
Err.Clear
ReDim Preserve a(1 To 2147483647)
e = Err.Number
Err.Clear
Debug.Print "too big, lower moved: err " & e & " " & B(a)
ReDim a(2)
Err.Clear
ReDim Preserve a(4.5)
e = Err.Number
Err.Clear
Debug.Print "bound 4.5: err " & e & " " & B(a)
ReDim a(2)
a(1) = 5
Err.Clear
ReDim Preserve a("x")
e = Err.Number
Err.Clear
Debug.Print "bound x: err " & e & " " & B(a) & " a(1) " & a(1)
End Sub
