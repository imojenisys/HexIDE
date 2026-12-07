Attribute VB_Name = "Module1"
Private d() As Long
Private e() As Long
Private v As Variant
Private Sub PRD(x As Long)
    On Error Resume Next
    ReDim d(5)
    Debug.Print "ReDim inside: err " & Err.Number & " ubound " & UBound(d)
    Err.Clear
    Erase d
    Debug.Print "Erase inside: err " & Err.Number
    Err.Clear
    ReDim Preserve d(5)
    Debug.Print "ReDim Preserve inside: err " & Err.Number & " ubound " & UBound(d)
    Err.Clear
    ReDim Preserve d("x")
    Debug.Print "Preserve, bound ""x"": err " & Err.Number
    Err.Clear
    ReDim Preserve d(5 To 2)
    Debug.Print "Preserve, inverted: err " & Err.Number
    Err.Clear
    ReDim d("x")
    Debug.Print "ReDim, bound ""x"": err " & Err.Number
    Err.Clear
    ReDim d(5 To 2)
    Debug.Print "ReDim, inverted: err " & Err.Number
    Err.Clear
    d = e
    Debug.Print "d = e inside: err " & Err.Number & " ubound " & UBound(d)
    x = 9
End Sub
Private Sub PVV(x As Variant)
    On Error Resume Next
    v = 5
    Debug.Print "v = 5 inside: err " & Err.Number & " " & TypeName(v)
End Sub
Public Sub HexDumpMain()
ReDim d(2)
ReDim e(3)
d(1) = 7
PRD d(1)
Debug.Print "PRD d(1): " & d(1) & " ubound " & UBound(d)
Err.Clear
ReDim d(4)
Debug.Print "ReDim after the call: err " & Err.Number & " ubound " & UBound(d)
v = Array(1, 2, 3)
PVV v(1)
Debug.Print "PVV v(1): " & TypeName(v)
End Sub
