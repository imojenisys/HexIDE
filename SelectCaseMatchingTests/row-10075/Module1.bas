Attribute VB_Name = "Module1"
Dim vs, vi, vn, v5, va, v52, n As Integer, n5 As Integer, arr(5), arr5(5 To 6)
Sub P()
    On Error Resume Next
    Dim r As String, x
    r = "?"
    Select Case Sgn(v5)
        Case Is < 1.4
            r = "Case"
        Case Else
            r = "Else"
    End Select
    r = r & " err " & Err.Number
    Err.Clear
    x = Sgn(v5) * 7000
    r = r & "; *7000: err " & Err.Number & " " & TypeName(x)
    Debug.Print r
End Sub
Public Sub HexDumpMain()
vs = "abcde"
vi = "abcd5"
vn = -5
v5 = 5
va = "A"
v52 = 5.2
n = -5
n5 = 5
P
End Sub
