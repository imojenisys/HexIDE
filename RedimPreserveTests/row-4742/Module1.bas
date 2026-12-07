Attribute VB_Name = "Module1"
Dim a() As Long, v As Variant, ev As Variant, tv As Variant, f(3) As Long, e As Long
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
Private Sub GP(x() As Long)
    ReDim Preserve x(6)
End Sub
Private Sub GV(x)
    ReDim Preserve x(6)
End Sub
Private Sub GF(x() As Long)
    On Error Resume Next
    ReDim Preserve x(6)
    Debug.Print "GF inside: err " & Err.Number
End Sub
Public Sub HexDumpMain()
On Error Resume Next
v = Array(1, 2, 3)
Err.Clear
ReDim Preserve v(4)
e = Err.Number
Err.Clear
Debug.Print "Array(): err " & e & " " & TypeName(v) & " " & B(v) & " v(2) " & v(2) & " v(4) " & TypeName(v(4))
Err.Clear
ReDim Preserve ev(2)
e = Err.Number
Err.Clear
Debug.Print "Empty: err " & e & " " & TypeName(ev)
ReDim a(2)
a(1) = 8
tv = a
Err.Clear
ReDim Preserve tv(5)
e = Err.Number
Err.Clear
Debug.Print "Long(): err " & e & " " & TypeName(tv) & " " & B(tv) & " tv(1) " & tv(1) & " tv(5) " & TypeName(tv(5))
tv = 5
Err.Clear
ReDim Preserve tv(2)
e = Err.Number
Err.Clear
Debug.Print "5: err " & e & " " & TypeName(tv)
v = Array(1, 2, 3)
Err.Clear
ReDim Preserve v(4) As Long
e = Err.Number
Err.Clear
Debug.Print "Variant() As Long: err " & e & " " & B(v)
v = Array(1, 2, 3)
Err.Clear
ReDim Preserve v(4) As Variant
e = Err.Number
Err.Clear
Debug.Print "Variant() As Variant: err " & e & " " & B(v)
ReDim a(2)
tv = a
Err.Clear
ReDim Preserve tv(4) As Integer
e = Err.Number
Err.Clear
Debug.Print "Long() As Integer: err " & e & " " & B(tv)
ReDim a(2)
a(1) = 1
Err.Clear
ReDim Preserve a(4) As Long
e = Err.Number
Err.Clear
Debug.Print "As Long: err " & e & " " & B(a) & " a(1) " & a(1)
ReDim a(2)
a(1) = 8
Err.Clear
GP a
e = Err.Number
Err.Clear
Debug.Print "GP a: err " & e & " " & B(a) & " a(1) " & a(1)
ReDim a(2)
a(1) = 8
Err.Clear
GV a
e = Err.Number
Err.Clear
Debug.Print "GV a: err " & e & " " & B(a) & " a(1) " & a(1)
f(1) = 8
Err.Clear
GF f
e = Err.Number
Err.Clear
Debug.Print "GF f: err " & e & " " & B(f) & " f(1) " & f(1)
End Sub
