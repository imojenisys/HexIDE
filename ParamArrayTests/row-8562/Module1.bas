Attribute VB_Name = "Module1"
Dim i As Integer, n As Long, arr(1 To 3) As Long, d As Double, v As Variant
Private Function Desc(a As Variant) As String
    Dim s As String, i As Long
    s = "LBound " & LBound(a) & " UBound " & UBound(a) & " TypeName " & TypeName(a) & " VarType " & VarType(a)
    For i = LBound(a) To UBound(a)
        If IsMissing(a(i)) Then
            s = s & " | " & i & ": Missing"
        ElseIf IsNull(a(i)) Then
            s = s & " | " & i & ": Null"
        ElseIf IsObject(a(i)) Then
            s = s & " | " & i & ": object " & TypeName(a(i))
        ElseIf IsArray(a(i)) Then
            s = s & " | " & i & ": array " & TypeName(a(i))
        Else
            s = s & " | " & i & ": " & TypeName(a(i)) & " [" & CStr(a(i)) & "]"
        End If
    Next
    Desc = s
End Function
Private Sub Show(ByVal label As String, ParamArray a() As Variant)
    Dim v As Variant
    v = a
    Debug.Print label & ": IsMissing(a) " & IsMissing(a) & ", " & Desc(v)
End Sub
Private Sub Bump(ParamArray a() As Variant)
    Dim i As Long
    For i = LBound(a) To UBound(a)
        a(i) = a(i) + 1
    Next
End Sub
Private Sub Put5(ParamArray a() As Variant)
    a(0) = 5.7
End Sub
Private Sub PutStr(ParamArray a() As Variant)
    a(0) = "abc"
End Sub
Private Function Count(x As Long, ParamArray a() As Variant) As Long
    Count = x * 100 + UBound(a) - LBound(a) + 1
End Function
Private Sub PassOn(ParamArray b() As Variant)
    Show "PassOn b", b
End Sub
Private Sub PassOnElems(ParamArray b() As Variant)
    Show "PassOnElems b(0), b(1)", b(0), b(1)
End Sub
Private Sub ForEachIt(ParamArray a() As Variant)
    Dim v As Variant, s As String
    For Each v In a
        s = s & "[" & CStr(v) & "]"
    Next
    Debug.Print "For Each: " & s
End Sub
Private Sub Takes(ByVal v As Variant)
    Debug.Print "Takes(a): IsArray " & IsArray(v) & ", TypeName " & TypeName(v) & ", " & LBound(v) & ".." & UBound(v)
End Sub
Private Sub ToVariant(ParamArray a() As Variant)
    Dim copy As Variant
    Takes a
    copy = a
    copy(0) = 99
    Debug.Print "copy = a, copy(0) = 99: a(0) " & a(0)
End Sub
Private Sub IsM(ParamArray a() As Variant)
    Debug.Print "IsMissing(a) " & IsMissing(a) & ", UBound " & UBound(a)
End Sub
Private Sub Reassign(ParamArray a() As Variant)
    On Error Resume Next
    a = Array(7)
    Debug.Print "a = Array(7): err " & Err.Number & ", UBound " & UBound(a) & ", a(0) " & a(0)
End Sub
Public Sub HexDumpMain()
i = 1
n = 10
Bump i, n
Debug.Print "Bump i, n (Integer 1, Long 10): i " & i & ", n " & n
Bump (i), n
Debug.Print "Bump (i), n: i " & i & ", n " & n
arr(2) = 20
Bump arr(2)
Debug.Print "Bump arr(2) (20): arr(2) " & arr(2)
On Error Resume Next
i = 1
Put5 i
Debug.Print "Put5 i (a(0) = 5.7 into an Integer): err " & Err.Number & ", i " & i & " " & TypeName(i)
i = 1
PutStr i
Debug.Print "PutStr i: err " & Err.Number & ", i " & i
Err.Clear
d = 1
PutStr d
Debug.Print "PutStr d: err " & Err.Number & ", d " & d
Err.Clear
v = 1
PutStr v
Debug.Print "PutStr v: err " & Err.Number & ", v " & v & " " & TypeName(v)
End Sub
