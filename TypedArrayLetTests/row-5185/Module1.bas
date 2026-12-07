Attribute VB_Name = "Module1"
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Function MakeV(ByVal k As Integer) As Variant
    Dim ln() As Long, it() As Integer, st() As String, bt() As Byte, db() As Double
    Select Case k
    Case 0: MakeV = Empty
    Case 1: MakeV = Null
    Case 2: MakeV = 5
    Case 3: MakeV = 2.5
    Case 4: MakeV = "ab"
    Case 5: MakeV = ""
    Case 6: ReDim ln(1 To 2): ln(1) = 1: ln(2) = 2: MakeV = ln
    Case 7: ReDim it(0 To 1): it(0) = 3: it(1) = 4: MakeV = it
    Case 8: ReDim st(0 To 1): st(0) = "p": st(1) = "q": MakeV = st
    Case 9: ReDim bt(0 To 1): bt(0) = 65: bt(1) = 0: MakeV = bt
    Case 10: MakeV = Array(1, "x")
    Case 11: ReDim db(0 To 1): db(0) = 1.5: db(1) = 2.5: MakeV = db
    Case 12: MakeV = Split("p q")
    Case 13: Set MakeV = Nothing
    End Select
End Function
Public Function SourceName(ByVal k As Integer) As String
    Select Case k
    Case 0: SourceName = "Empty"
    Case 1: SourceName = "Null"
    Case 2: SourceName = "Integer 5"
    Case 3: SourceName = "Double 2.5"
    Case 4: SourceName = "String ""ab"""
    Case 5: SourceName = "String """""
    Case 6: SourceName = "Long()"
    Case 7: SourceName = "Integer()"
    Case 8: SourceName = "String()"
    Case 9: SourceName = "Byte()"
    Case 10: SourceName = "Variant() Array(1, ""x"")"
    Case 11: SourceName = "Double()"
    Case 12: SourceName = "Split(""p q"")"
    Case 13: SourceName = "Nothing"
    End Select
End Function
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
Public Sub RunString()
    Dim a() As String, v As Variant, k As Integer, st As Integer, e As Long
    For k = 0 To 13
        For st = 0 To 1
            Erase a
            If st = 1 Then ReDim a(1 To 2): a(1) = "s1": a(2) = "s2"
            If k = 13 Then Set v = MakeV(k) Else v = MakeV(k)
            On Error Resume Next
            Err.Clear
            a = v
            e = Err.Number
            On Error GoTo 0
            L "String() <- " & SourceName(k) & IIf(st = 1, " (allocated)", "") & ": err " & e & ", " & DescString(a)
        Next
    Next
End Sub
Public Function DescLong(a() As Long) As String
    Dim u As Long, i As Long, s As String
    On Error Resume Next
    u = UBound(a)
    If Err.Number <> 0 Then DescLong = "unallocated": Exit Function
    On Error GoTo 0
    s = TypeName(a) & " " & LBound(a) & " To " & UBound(a) & ":"
    For i = LBound(a) To UBound(a)
        s = s & " " & CStr(a(i))
    Next
    DescLong = s
End Function
Public Sub RunLong()
    Dim a() As Long, v As Variant, k As Integer, st As Integer, e As Long
    For k = 0 To 13
        For st = 0 To 1
            Erase a
            If st = 1 Then ReDim a(1 To 2): a(1) = 7: a(2) = 8
            If k = 13 Then Set v = MakeV(k) Else v = MakeV(k)
            On Error Resume Next
            Err.Clear
            a = v
            e = Err.Number
            On Error GoTo 0
            L "Long() <- " & SourceName(k) & IIf(st = 1, " (allocated)", "") & ": err " & e & ", " & DescLong(a)
        Next
    Next
End Sub
Public Function DescInteger(a() As Integer) As String
    Dim u As Long, i As Long, s As String
    On Error Resume Next
    u = UBound(a)
    If Err.Number <> 0 Then DescInteger = "unallocated": Exit Function
    On Error GoTo 0
    s = TypeName(a) & " " & LBound(a) & " To " & UBound(a) & ":"
    For i = LBound(a) To UBound(a)
        s = s & " " & CStr(a(i))
    Next
    DescInteger = s
End Function
Public Sub RunInteger()
    Dim a() As Integer, v As Variant, k As Integer, st As Integer, e As Long
    For k = 0 To 13
        For st = 0 To 1
            Erase a
            If st = 1 Then ReDim a(1 To 2): a(1) = 7: a(2) = 8
            If k = 13 Then Set v = MakeV(k) Else v = MakeV(k)
            On Error Resume Next
            Err.Clear
            a = v
            e = Err.Number
            On Error GoTo 0
            L "Integer() <- " & SourceName(k) & IIf(st = 1, " (allocated)", "") & ": err " & e & ", " & DescInteger(a)
        Next
    Next
End Sub
Public Function DescDouble(a() As Double) As String
    Dim u As Long, i As Long, s As String
    On Error Resume Next
    u = UBound(a)
    If Err.Number <> 0 Then DescDouble = "unallocated": Exit Function
    On Error GoTo 0
    s = TypeName(a) & " " & LBound(a) & " To " & UBound(a) & ":"
    For i = LBound(a) To UBound(a)
        s = s & " " & CStr(a(i))
    Next
    DescDouble = s
End Function
Public Sub RunDouble()
    Dim a() As Double, v As Variant, k As Integer, st As Integer, e As Long
    For k = 0 To 13
        For st = 0 To 1
            Erase a
            If st = 1 Then ReDim a(1 To 2): a(1) = 7.5: a(2) = 8.5
            If k = 13 Then Set v = MakeV(k) Else v = MakeV(k)
            On Error Resume Next
            Err.Clear
            a = v
            e = Err.Number
            On Error GoTo 0
            L "Double() <- " & SourceName(k) & IIf(st = 1, " (allocated)", "") & ": err " & e & ", " & DescDouble(a)
        Next
    Next
End Sub
Public Function DescVariant(a() As Variant) As String
    Dim u As Long, i As Long, s As String
    On Error Resume Next
    u = UBound(a)
    If Err.Number <> 0 Then DescVariant = "unallocated": Exit Function
    On Error GoTo 0
    s = TypeName(a) & " " & LBound(a) & " To " & UBound(a) & ":"
    For i = LBound(a) To UBound(a)
        s = s & " " & CStr(a(i))
    Next
    DescVariant = s
End Function
Public Sub RunVariant()
    Dim a() As Variant, v As Variant, k As Integer, st As Integer, e As Long
    For k = 0 To 13
        For st = 0 To 1
            Erase a
            If st = 1 Then ReDim a(1 To 2): a(1) = 7: a(2) = "s"
            If k = 13 Then Set v = MakeV(k) Else v = MakeV(k)
            On Error Resume Next
            Err.Clear
            a = v
            e = Err.Number
            On Error GoTo 0
            L "Variant() <- " & SourceName(k) & IIf(st = 1, " (allocated)", "") & ": err " & e & ", " & DescVariant(a)
        Next
    Next
End Sub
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
Public Sub RunByte()
    Dim a() As Byte, v As Variant, k As Integer, st As Integer, e As Long
    For k = 0 To 13
        For st = 0 To 1
            Erase a
            If st = 1 Then ReDim a(1 To 2): a(1) = 7: a(2) = 8
            If k = 13 Then Set v = MakeV(k) Else v = MakeV(k)
            On Error Resume Next
            Err.Clear
            a = v
            e = Err.Number
            On Error GoTo 0
            L "Byte() <- " & SourceName(k) & IIf(st = 1, " (allocated)", "") & ": err " & e & ", " & DescByte(a)
        Next
    Next
End Sub
Public Sub Direct()
    Dim t() As String, b() As Byte, va() As Variant, ln() As Long, s As String, e As Long
    On Error Resume Next
    Err.Clear: t = Split("p q"): L "direct t = Split: err " & Err.Number & ", " & DescString(t)
    Err.Clear: t = Array("a"): L "direct t = Array(""a""): err " & Err.Number & ", " & DescString(t)
    Err.Clear: b = "ab": L "direct b = ""ab"": err " & Err.Number & ", " & DescByte(b)
    s = "xy"
    Err.Clear: b = s: L "direct b = s: err " & Err.Number & ", " & DescByte(b)
    Err.Clear: b = "": L "direct b = """": err " & Err.Number & ", " & DescByte(b)
    Err.Clear: va = Array(1, 2): L "direct va = Array(1, 2): err " & Err.Number & ", " & DescVariant(va)
    Err.Clear: ln = Array(1, 2): L "direct ln = Array(1, 2): err " & Err.Number & ", " & DescLong(ln)
    Err.Clear: t = Empty: L "direct t = Empty: err " & Err.Number & ", " & DescString(t)
    Err.Clear: t = Null: L "direct t = Null: err " & Err.Number & ", " & DescString(t)
    Err.Clear: b = Chr$(0) & ChrW$(&H100): L "direct b = Chr(0) & ChrW(256): err " & Err.Number & ", " & DescByte(b)
End Sub
Public Sub ByRefString(a() As String, v As Variant)
    a = v
End Sub
Public Sub ByRefByte(a() As Byte, v As Variant)
    a = v
End Sub
Public Sub ByRefs()
    Dim t() As String, b() As Byte, k As Integer, v As Variant
    On Error Resume Next
    For k = 0 To 13
        Erase t: Erase b
        If k = 13 Then Set v = MakeV(k) Else v = MakeV(k)
        Err.Clear: ByRefString t, v: L "byref String() <- " & SourceName(k) & ": err " & Err.Number & ", " & DescString(t)
        Err.Clear: ByRefByte b, v: L "byref Byte() <- " & SourceName(k) & ": err " & Err.Number & ", " & DescByte(b)
    Next
End Sub
Sub Main()
    RunString
    RunLong
    RunInteger
    RunDouble
    RunVariant
    RunByte
    Direct
    ByRefs
End Sub
Public Sub HexDumpMain()
Main
End Sub
