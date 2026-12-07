Attribute VB_Name = "Module1"

Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Function Codes(ByVal s As String) As String
    Dim i As Long, r As String
    For i = 1 To Len(s)
        If i > 1 Then r = r & "."
        r = r & AscW(Mid$(s, i, 1))
    Next
    Codes = "[" & r & "]"
End Function
Public Function Show(v As Variant) As String
    If IsNull(v) Then
        Show = "Null"
    ElseIf IsEmpty(v) Then
        Show = "Empty"
    Else
        Show = TypeName(v) & " " & CStr(v)
    End If
End Function
Sub R0()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Codes(StrConv(ChrW(&H4E00) & ChrW(&H3B1) & ChrW(&H101) & ChrW(&H20AC), vbUpperCase))
    If Err.Number <> 0 Then L "strconv-upper-nonansi: err " & Err.Number & " " & Err.Description Else L "strconv-upper-nonansi: " & Show(r)
End Sub
Sub R1()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Codes(StrConv(ChrW(&H391) & ChrW(&H100), vbLowerCase))
    If Err.Number <> 0 Then L "strconv-lower-nonansi: err " & Err.Number & " " & Err.Description Else L "strconv-lower-nonansi: " & Show(r)
End Sub
Sub R2()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Codes(StrConv(ChrW(&H101) & "b c" & ChrW(&H3B1), vbProperCase))
    If Err.Number <> 0 Then L "strconv-proper-nonansi: err " & Err.Number & " " & Err.Description Else L "strconv-proper-nonansi: " & Show(r)
End Sub
Sub R3()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Codes(StrConv(ChrW(&H101) & ChrW(&H4E00), 0))
    If Err.Number <> 0 Then L "strconv-0-nonansi: err " & Err.Number & " " & Err.Description Else L "strconv-0-nonansi: " & Show(r)
End Sub
Sub R4()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv("ab", vbUpperCase Or vbUnicode)
    If Err.Number <> 0 Then L "strconv-upper-unicode: err " & Err.Number & " " & Err.Description Else L "strconv-upper-unicode: " & Show(r)
End Sub
Sub R5()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv("ab", vbUnicode Or vbFromUnicode)
    If Err.Number <> 0 Then L "strconv-unicode-from: err " & Err.Number & " " & Err.Description Else L "strconv-unicode-from: " & Show(r)
End Sub
Sub R6()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv(Null, Null)
    If Err.Number <> 0 Then L "strconv-null-null: err " & Err.Number & " " & Err.Description Else L "strconv-null-null: " & Show(r)
End Sub
Sub R7()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv(Null, 256)
    If Err.Number <> 0 Then L "strconv-null-bad: err " & Err.Number & " " & Err.Description Else L "strconv-null-bad: " & Show(r)
End Sub
Sub R8()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv("a", vbUpperCase, Null)
    If Err.Number <> 0 Then L "strconv-lcid-null: err " & Err.Number & " " & Err.Description Else L "strconv-lcid-null: " & Show(r)
End Sub
Sub R9()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv("a", vbUpperCase, 2057)
    If Err.Number <> 0 Then L "strconv-lcid-2057: err " & Err.Number & " " & Err.Description Else L "strconv-lcid-2057: " & Show(r)
End Sub
Sub R10()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv("a", vbUpperCase, 1)
    If Err.Number <> 0 Then L "strconv-lcid-1: err " & Err.Number & " " & Err.Description Else L "strconv-lcid-1: " & Show(r)
End Sub
Sub R11()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv("a", vbUpperCase, -1)
    If Err.Number <> 0 Then L "strconv-lcid-minus1: err " & Err.Number & " " & Err.Description Else L "strconv-lcid-minus1: " & Show(r)
End Sub
Sub R12()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Codes(StrConv(Chr(0) & "ab", vbProperCase))
    If Err.Number <> 0 Then L "strconv-proper-after-nul-lead: err " & Err.Number & " " & Err.Description Else L "strconv-proper-after-nul-lead: " & Show(r)
End Sub
Sub R13()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv("mcDONALD o'BRIEN", vbProperCase)
    If Err.Number <> 0 Then L "strconv-proper-mixed: err " & Err.Number & " " & Err.Description Else L "strconv-proper-mixed: " & Show(r)
End Sub
Sub R14()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrConv(Array("a"), vbUpperCase)
    If Err.Number <> 0 Then L "strconv-array: err " & Err.Number & " " & Err.Description Else L "strconv-array: " & Show(r)
End Sub
Sub R15()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrComp(Null, "a", Null)
    If Err.Number <> 0 Then L "strcomp-null-and-null-compare: err " & Err.Number & " " & Err.Description Else L "strcomp-null-and-null-compare: " & Show(r)
End Sub
Sub R16()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrComp(Array(1), Null)
    If Err.Number <> 0 Then L "strcomp-array-and-null: err " & Err.Number & " " & Err.Description Else L "strcomp-array-and-null: " & Show(r)
End Sub
Sub R17()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = StrComp(Null, Array(1))
    If Err.Number <> 0 Then L "strcomp-null-and-array: err " & Err.Number & " " & Err.Description Else L "strcomp-null-and-array: " & Show(r)
End Sub
Sub R18()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Error(-70000)
    If Err.Number <> 0 Then L "error-minus-70000: err " & Err.Number & " " & Err.Description Else L "error-minus-70000: " & Show(r)
End Sub
Sub R19()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Error(2147483647)
    If Err.Number <> 0 Then L "error-long-max: err " & Err.Number & " " & Err.Description Else L "error-long-max: " & Show(r)
End Sub
Sub R20()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Error(-2147483648#)
    If Err.Number <> 0 Then L "error-long-min: err " & Err.Number & " " & Err.Description Else L "error-long-min: " & Show(r)
End Sub
Sub R21()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Error(2147483648#)
    If Err.Number <> 0 Then L "error-past-long: err " & Err.Number & " " & Err.Description Else L "error-past-long: " & Show(r)
End Sub
Sub R22()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Error(True)
    If Err.Number <> 0 Then L "error-true: err " & Err.Number & " " & Err.Description Else L "error-true: " & Show(r)
End Sub
Sub R23()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Error(65535.5)
    If Err.Number <> 0 Then L "error-65535-5: err " & Err.Number & " " & Err.Description Else L "error-65535-5: " & Show(r)
End Sub
Sub R24()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Error(Array(6))
    If Err.Number <> 0 Then L "error-array: err " & Err.Number & " " & Err.Description Else L "error-array: " & Show(r)
End Sub
Sub R25()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Switch(New Collection, 1)
    If Err.Number <> 0 Then L "switch-object-cond: err " & Err.Number & " " & Err.Description Else L "switch-object-cond: " & Show(r)
End Sub
Sub R26()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Switch(#1/1/2000#, "d")
    If Err.Number <> 0 Then L "switch-date-cond: err " & Err.Number & " " & Err.Description Else L "switch-date-cond: " & Show(r)
End Sub
Sub R27()
    On Error Resume Next
    Dim r As Variant
    Err.Clear
    r = Switch(True, 1, "x", 2)
    If Err.Number <> 0 Then L "switch-cond-error-after-true: err " & Err.Number & " " & Err.Description Else L "switch-cond-error-after-true: " & Show(r)
End Sub
Sub Main()
    R0
    R1
    R2
    R3
    R4
    R5
    R6
    R7
    R8
    R9
    R10
    R11
    R12
    R13
    R14
    R15
    R16
    R17
    R18
    R19
    R20
    R21
    R22
    R23
    R24
    R25
    R26
    R27
End Sub
Public Sub HexDumpMain()
Main
End Sub
