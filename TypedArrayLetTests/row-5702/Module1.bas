Attribute VB_Name = "Module1"
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Function DescString(a() As String) As String
    Dim u As Long, i As Long, s As String
    On Error Resume Next
    u = UBound(a)
    If Err.Number <> 0 Then DescString = "unallocated": Exit Function
    On Error GoTo 0
    s = TypeName(a) & " " & LBound(a) & " To " & UBound(a) & ":"
    For i = LBound(a) To UBound(a)
        s = s & " " & CStr(a(i))
    Next
    DescString = s
End Function
Public Function DescByte(a() As Byte) As String
    Dim u As Long, i As Long, s As String
    On Error Resume Next
    u = UBound(a)
    If Err.Number <> 0 Then DescByte = "unallocated": Exit Function
    On Error GoTo 0
    s = TypeName(a) & " " & LBound(a) & " To " & UBound(a) & ":"
    For i = LBound(a) To UBound(a)
        s = s & " " & CStr(a(i))
    Next
    DescByte = s
End Function
Public Function Shape(x) As String
    Dim lo, hi
    On Error Resume Next
    lo = "-": hi = "-"
    lo = LBound(x): hi = UBound(x)
    Shape = TypeName(x) & " " & lo & " To " & hi
End Function
Public Function NothingThroughVariant() As String()
    Dim v As Variant
    Set v = Nothing
    NothingThroughVariant = v
End Function
Public Function EmptyThroughVariant() As String()
    Dim v As Variant
    EmptyThroughVariant = v
End Function
Public Function MakeV(ByVal k As Integer) As Variant
    Dim st() As String, ln() As Long
    Select Case k
    Case 0: MakeV = Empty
    Case 1: ReDim st(0 To 1): st(0) = "p": st(1) = "q": MakeV = st
    Case 2: ReDim ln(0 To 1): MakeV = ln
    Case 3: MakeV = "ab"
    Case 4: Set MakeV = Nothing
    End Select
End Function
Sub Main()
    Dim x As Variant
    On Error Resume Next
    Err.Clear: x = NothingThroughVariant(): L "return <- Nothing through a Variant: err " & Err.Number & ", " & Shape(x)
    x = Empty
    Err.Clear: x = EmptyThroughVariant(): L "return <- Empty through a Variant: err " & Err.Number & ", " & Shape(x)
End Sub
Public Sub HexDumpMain()
Main
End Sub
