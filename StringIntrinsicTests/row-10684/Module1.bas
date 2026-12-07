Attribute VB_Name = "Module1"
Option Compare Binary
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Function Show(v As Variant) As String
    If IsNull(v) Then
        Show = "Null"
    ElseIf IsEmpty(v) Then
        Show = "Empty"
    ElseIf IsArray(v) Then
        Dim i As Long, s As String
        s = TypeName(v) & " (" & LBound(v) & " To " & UBound(v) & ")"
        For i = LBound(v) To UBound(v)
            s = s & " " & v(i)
        Next
        Show = s
    Else
        Show = TypeName(v) & " " & CStr(v)
    End If
End Function
Public Function F(ByVal tag As String, v As Variant) As Variant
    L "  called " & tag
    F = v
End Function
Public Function Codes(ByVal s As String) As String
    Dim i As Long, r As String
    For i = 1 To Len(s)
        r = r & IIf(i > 1, " ", "") & AscW(Mid$(s, i, 1))
    Next
    Codes = "[" & r & "]"
End Function
Sub P0()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "b")
    If Err.Number <> 0 Then
        L "strcomp-lt: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-lt: " & Show(r)
    End If
End Sub
Sub P1()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("b", "a")
    If Err.Number <> 0 Then
        L "strcomp-gt: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-gt: " & Show(r)
    End If
End Sub
Sub P2()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "a")
    If Err.Number <> 0 Then
        L "strcomp-eq: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-eq: " & Show(r)
    End If
End Sub
Sub P3()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A")
    If Err.Number <> 0 Then
        L "strcomp-case-default: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-case-default: " & Show(r)
    End If
End Sub
Sub P4()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", 0)
    If Err.Number <> 0 Then
        L "strcomp-case-0: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-case-0: " & Show(r)
    End If
End Sub
Sub P5()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", 1)
    If Err.Number <> 0 Then
        L "strcomp-case-1: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-case-1: " & Show(r)
    End If
End Sub
Sub P6()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", vbTextCompare)
    If Err.Number <> 0 Then
        L "strcomp-case-vbText: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-case-vbText: " & Show(r)
    End If
End Sub
Sub P7()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", 2)
    If Err.Number <> 0 Then
        L "strcomp-2: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-2: " & Show(r)
    End If
End Sub
Sub P8()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", 3)
    If Err.Number <> 0 Then
        L "strcomp-3: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-3: " & Show(r)
    End If
End Sub
Sub P9()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", -1)
    If Err.Number <> 0 Then
        L "strcomp-minus1: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-minus1: " & Show(r)
    End If
End Sub
Sub P10()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", -2)
    If Err.Number <> 0 Then
        L "strcomp-minus2: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-minus2: " & Show(r)
    End If
End Sub
Sub P11()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", 1.5)
    If Err.Number <> 0 Then
        L "strcomp-1.5: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-1.5: " & Show(r)
    End If
End Sub
Sub P12()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", 0.5)
    If Err.Number <> 0 Then
        L "strcomp-0.5: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-0.5: " & Show(r)
    End If
End Sub
Sub P13()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", "1")
    If Err.Number <> 0 Then
        L "strcomp-str1: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-str1: " & Show(r)
    End If
End Sub
Sub P14()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", Null)
    If Err.Number <> 0 Then
        L "strcomp-cmp-null: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-cmp-null: " & Show(r)
    End If
End Sub
Sub P15()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", Empty)
    If Err.Number <> 0 Then
        L "strcomp-cmp-empty: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-cmp-empty: " & Show(r)
    End If
End Sub
Sub P16()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Null, "a")
    If Err.Number <> 0 Then
        L "strcomp-null-l: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-null-l: " & Show(r)
    End If
End Sub
Sub P17()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", Null)
    If Err.Number <> 0 Then
        L "strcomp-null-r: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-null-r: " & Show(r)
    End If
End Sub
Sub P18()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Null, Null)
    If Err.Number <> 0 Then
        L "strcomp-null-both: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-null-both: " & Show(r)
    End If
End Sub
Sub P19()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Empty, "")
    If Err.Number <> 0 Then
        L "strcomp-empty: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-empty: " & Show(r)
    End If
End Sub
Sub P20()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(10, 9)
    If Err.Number <> 0 Then
        L "strcomp-num: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-num: " & Show(r)
    End If
End Sub
Sub P21()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(5, "5")
    If Err.Number <> 0 Then
        L "strcomp-num-str: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-num-str: " & Show(r)
    End If
End Sub
Sub P22()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(True, "True")
    If Err.Number <> 0 Then
        L "strcomp-bool: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-bool: " & Show(r)
    End If
End Sub
Sub P23()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("ab", "abc")
    If Err.Number <> 0 Then
        L "strcomp-prefix: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-prefix: " & Show(r)
    End If
End Sub
Sub P24()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("", "a")
    If Err.Number <> 0 Then
        L "strcomp-empty-a: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-empty-a: " & Show(r)
    End If
End Sub
Sub P25()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("B", "a")
    If Err.Number <> 0 Then
        L "strcomp-B-a: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-B-a: " & Show(r)
    End If
End Sub
Sub P26()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("B", "a", 1)
    If Err.Number <> 0 Then
        L "strcomp-B-a-text: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-B-a-text: " & Show(r)
    End If
End Sub
Sub P27()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("_", "a", 1)
    If Err.Number <> 0 Then
        L "strcomp-us-a-text: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-us-a-text: " & Show(r)
    End If
End Sub
Sub P28()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("_", "A", 0)
    If Err.Number <> 0 Then
        L "strcomp-us-A-bin: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-us-A-bin: " & Show(r)
    End If
End Sub
Sub P29()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Chr(223), "ss", 1)
    If Err.Number <> 0 Then
        L "strcomp-sz-ss-text: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-sz-ss-text: " & Show(r)
    End If
End Sub
Sub P30()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Chr(230), "ae", 1)
    If Err.Number <> 0 Then
        L "strcomp-ae-text: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-ae-text: " & Show(r)
    End If
End Sub
Sub P31()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Chr(233), "e", 1)
    If Err.Number <> 0 Then
        L "strcomp-e-acute-text: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-e-acute-text: " & Show(r)
    End If
End Sub
Sub P32()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Chr(233), "f", 1)
    If Err.Number <> 0 Then
        L "strcomp-e-acute-f-text: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-e-acute-f-text: " & Show(r)
    End If
End Sub
Sub P33()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Chr(233), "f", 0)
    If Err.Number <> 0 Then
        L "strcomp-e-acute-f-bin: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-e-acute-f-bin: " & Show(r)
    End If
End Sub
Sub P34()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("co-op", "coop", 1)
    If Err.Number <> 0 Then
        L "strcomp-hyphen-text: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-hyphen-text: " & Show(r)
    End If
End Sub
Sub P35()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("it's", "its", 1)
    If Err.Number <> 0 Then
        L "strcomp-apos-text: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-apos-text: " & Show(r)
    End If
End Sub
Sub P36()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a" & Chr(0), "a")
    If Err.Number <> 0 Then
        L "strcomp-nul: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-nul: " & Show(r)
    End If
End Sub
Sub P37()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp(Array(1), "a")
    If Err.Number <> 0 Then
        L "strcomp-array: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-array: " & Show(r)
    End If
End Sub
Sub P38()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "b")
    If Err.Number <> 0 Then
        L "strcomp-type: err " & Err.Number & " " & Err.Description
    Else
        L "strcomp-type: " & TypeName(r)
    End If
End Sub
Sub P39()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("hello World", vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-upper: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper: " & Show(r)
    End If
End Sub
Sub P40()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("hello World", vbLowerCase)
    If Err.Number <> 0 Then
        L "strconv-lower: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-lower: " & Show(r)
    End If
End Sub
Sub P41()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("hello wORLD", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper: " & Show(r)
    End If
End Sub
Sub P42()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("1st place", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-digit: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-digit: " & Show(r)
    End If
End Sub
Sub P43()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("o'neil's", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-apos: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-apos: " & Show(r)
    End If
End Sub
Sub P44()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("jean-luc", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-hyphen: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-hyphen: " & Show(r)
    End If
End Sub
Sub P45()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("a.b,c;d", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-dot: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-dot: " & Show(r)
    End If
End Sub
Sub P46()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("a" & vbTab & "b" & vbCrLf & "c" & vbLf & "d" & vbCr & "e", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-tab: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-tab: " & Codes(r)
    End If
End Sub
Sub P47()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("a" & Chr(0) & "b", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-nul: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-nul: " & Codes(r)
    End If
End Sub
Sub P48()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("a" & Chr(12) & "b" & Chr(11) & "c", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-ff: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-ff: " & Codes(r)
    End If
End Sub
Sub P49()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("  two  spaces", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-spaces: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-spaces: " & Show(r)
    End If
End Sub
Sub P50()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(Chr(233) & "cole " & Chr(201) & "COLE", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-accent: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-accent: " & Codes(r)
    End If
End Sub
Sub P51()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("a" & Chr(160) & "b", vbProperCase)
    If Err.Number <> 0 Then
        L "strconv-proper-nbsp: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-proper-nbsp: " & Codes(r)
    End If
End Sub
Sub P52()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(Chr(223), vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-upper-sz: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-sz: " & Codes(r)
    End If
End Sub
Sub P53()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(Chr(255), vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-upper-y-uml: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-y-uml: " & Codes(r)
    End If
End Sub
Sub P54()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(Chr(181), vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-upper-mu: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-mu: " & Codes(r)
    End If
End Sub
Sub P55()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(ChrW(&H131), vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-upper-dotless: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-dotless: " & Codes(r)
    End If
End Sub
Sub P56()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(ChrW(&H130), vbLowerCase)
    If Err.Number <> 0 Then
        L "strconv-lower-dotted: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-lower-dotted: " & Codes(r)
    End If
End Sub
Sub P57()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("i", vbUpperCase, 1055)
    If Err.Number <> 0 Then
        L "strconv-upper-tr: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-tr: " & Codes(r)
    End If
End Sub
Sub P58()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("I", vbLowerCase, 1055)
    If Err.Number <> 0 Then
        L "strconv-lower-tr: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-lower-tr: " & Codes(r)
    End If
End Sub
Sub P59()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("i", vbUpperCase, 0)
    If Err.Number <> 0 Then
        L "strconv-upper-lcid-0: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-lcid-0: " & Codes(r)
    End If
End Sub
Sub P60()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("i", vbUpperCase, 99999)
    If Err.Number <> 0 Then
        L "strconv-upper-lcid-bad: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-lcid-bad: " & Codes(r)
    End If
End Sub
Sub P61()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbFromUnicode)
    If Err.Number <> 0 Then
        L "strconv-from-unicode: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-from-unicode: " & Show(r)
    End If
End Sub
Sub P62()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(Chr(233) & ChrW(&H20AC), vbFromUnicode)
    If Err.Number <> 0 Then
        L "strconv-from-unicode-e: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-from-unicode-e: " & Show(r)
    End If
End Sub
Sub P63()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(ChrW(&H2100) & ChrW(&HFF41), vbFromUnicode)
    If Err.Number <> 0 Then
        L "strconv-from-unicode-unmapped: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-from-unicode-unmapped: " & Show(r)
    End If
End Sub
Sub P64()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("", vbFromUnicode)
    If Err.Number <> 0 Then
        L "strconv-from-unicode-empty: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-from-unicode-empty: " & Show(r)
    End If
End Sub
Sub P65()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(StrConv("abc", vbFromUnicode), vbUnicode)
    If Err.Number <> 0 Then
        L "strconv-roundtrip: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-roundtrip: " & Show(r)
    End If
End Sub
Sub P66()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("abc", vbUnicode)
    If Err.Number <> 0 Then
        L "strconv-unicode-of-string: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-unicode-of-string: " & Codes(r)
    End If
End Sub
Sub P67()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("a" & ChrB(98), vbUnicode)
    If Err.Number <> 0 Then
        L "strconv-unicode-odd: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-unicode-odd: " & Codes(r)
    End If
End Sub
Sub P68()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(ChrB(128) & ChrB(233), vbUnicode)
    If Err.Number <> 0 Then
        L "strconv-unicode-high: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-unicode-high: " & Codes(r)
    End If
End Sub
Sub P69()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = LenB(StrConv("abc", vbFromUnicode))
    If Err.Number <> 0 Then
        L "strconv-from-then-len: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-from-then-len: " & Show(r)
    End If
End Sub
Sub P70()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbUpperCase Or vbFromUnicode)
    If Err.Number <> 0 Then
        L "strconv-upper-from: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-from: " & Show(r)
    End If
End Sub
Sub P71()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbUpperCase Or vbLowerCase)
    If Err.Number <> 0 Then
        L "strconv-upper-lower: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-upper-lower: " & Show(r)
    End If
End Sub
Sub P72()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", 0)
    If Err.Number <> 0 Then
        L "strconv-0: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-0: " & Show(r)
    End If
End Sub
Sub P73()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbWide)
    If Err.Number <> 0 Then
        L "strconv-wide: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-wide: " & Codes(r)
    End If
End Sub
Sub P74()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbNarrow)
    If Err.Number <> 0 Then
        L "strconv-narrow: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-narrow: " & Codes(r)
    End If
End Sub
Sub P75()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbKatakana)
    If Err.Number <> 0 Then
        L "strconv-katakana: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-katakana: " & Codes(r)
    End If
End Sub
Sub P76()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbHiragana)
    If Err.Number <> 0 Then
        L "strconv-hiragana: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-hiragana: " & Codes(r)
    End If
End Sub
Sub P77()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", 256)
    If Err.Number <> 0 Then
        L "strconv-256: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-256: " & Show(r)
    End If
End Sub
Sub P78()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", 512)
    If Err.Number <> 0 Then
        L "strconv-512: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-512: " & Show(r)
    End If
End Sub
Sub P79()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(Null, vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-null: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-null: " & Show(r)
    End If
End Sub
Sub P80()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", Null)
    If Err.Number <> 0 Then
        L "strconv-null-conv: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-null-conv: " & Show(r)
    End If
End Sub
Sub P81()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(5.5, vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-num: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-num: " & Show(r)
    End If
End Sub
Sub P82()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(True, vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-bool: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-bool: " & Show(r)
    End If
End Sub
Sub P83()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv(Empty, vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-empty: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-empty: " & Show(r)
    End If
End Sub
Sub P84()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbUpperCase)
    If Err.Number <> 0 Then
        L "strconv-type: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-type: " & TypeName(r)
    End If
End Sub
Sub P85()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", vbFromUnicode)
    If Err.Number <> 0 Then
        L "strconv-type-from: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-type-from: " & TypeName(r)
    End If
End Sub
Sub P86()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", 1.5)
    If Err.Number <> 0 Then
        L "strconv-conv-1.5: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-conv-1.5: " & Show(r)
    End If
End Sub
Sub P87()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrConv("ab", "1")
    If Err.Number <> 0 Then
        L "strconv-conv-str: err " & Err.Number & " " & Err.Description
    Else
        L "strconv-conv-str: " & Show(r)
    End If
End Sub
Sub P88()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Len(Environ("PATH")) > 0
    If Err.Number <> 0 Then
        L "environ-path-len: err " & Err.Number & " " & Err.Description
    Else
        L "environ-path-len: " & Show(r)
    End If
End Sub
Sub P89()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ("path") = Environ("PATH")
    If Err.Number <> 0 Then
        L "environ-path-case: err " & Err.Number & " " & Err.Description
    Else
        L "environ-path-case: " & Show(r)
    End If
End Sub
Sub P90()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ("HEXIDE_NO_SUCH_VARIABLE")
    If Err.Number <> 0 Then
        L "environ-missing: err " & Err.Number & " " & Err.Description
    Else
        L "environ-missing: " & Show(r)
    End If
End Sub
Sub P91()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ("")
    If Err.Number <> 0 Then
        L "environ-empty: err " & Err.Number & " " & Err.Description
    Else
        L "environ-empty: " & Show(r)
    End If
End Sub
Sub P92()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ("PATH")
    If Err.Number <> 0 Then
        L "environ-type: err " & Err.Number & " " & Err.Description
    Else
        L "environ-type: " & TypeName(r)
    End If
End Sub
Sub P93()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ$("PATH")
    If Err.Number <> 0 Then
        L "environ-dollar-type: err " & Err.Number & " " & Err.Description
    Else
        L "environ-dollar-type: " & TypeName(r)
    End If
End Sub
Sub P94()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = InStr(Environ(1), "=") > 1
    If Err.Number <> 0 Then
        L "environ-1-has-eq: err " & Err.Number & " " & Err.Description
    Else
        L "environ-1-has-eq: " & Show(r)
    End If
End Sub
Sub P95()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(1)
    If Err.Number <> 0 Then
        L "environ-1-type: err " & Err.Number & " " & Err.Description
    Else
        L "environ-1-type: " & TypeName(r)
    End If
End Sub
Sub P96()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(0)
    If Err.Number <> 0 Then
        L "environ-0: err " & Err.Number & " " & Err.Description
    Else
        L "environ-0: " & Show(r)
    End If
End Sub
Sub P97()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(-1)
    If Err.Number <> 0 Then
        L "environ-minus1: err " & Err.Number & " " & Err.Description
    Else
        L "environ-minus1: " & Show(r)
    End If
End Sub
Sub P98()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Len(Environ(256))
    If Err.Number <> 0 Then
        L "environ-256: err " & Err.Number & " " & Err.Description
    Else
        L "environ-256: " & Show(r)
    End If
End Sub
Sub P99()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(100000)
    If Err.Number <> 0 Then
        L "environ-huge: err " & Err.Number & " " & Err.Description
    Else
        L "environ-huge: " & Show(r)
    End If
End Sub
Sub P100()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ("1")
    If Err.Number <> 0 Then
        L "environ-str-1: err " & Err.Number & " " & Err.Description
    Else
        L "environ-str-1: " & Show(r)
    End If
End Sub
Sub P101()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(1.5) = Environ(2)
    If Err.Number <> 0 Then
        L "environ-1.5-is-2: err " & Err.Number & " " & Err.Description
    Else
        L "environ-1.5-is-2: " & Show(r)
    End If
End Sub
Sub P102()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(2.5) = Environ(2)
    If Err.Number <> 0 Then
        L "environ-2.5-is-2: err " & Err.Number & " " & Err.Description
    Else
        L "environ-2.5-is-2: " & Show(r)
    End If
End Sub
Sub P103()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(Null)
    If Err.Number <> 0 Then
        L "environ-null: err " & Err.Number & " " & Err.Description
    Else
        L "environ-null: " & Show(r)
    End If
End Sub
Sub P104()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ("PATH=")
    If Err.Number <> 0 Then
        L "environ-name-eq: err " & Err.Number & " " & Err.Description
    Else
        L "environ-name-eq: " & Show(r)
    End If
End Sub
Sub P105()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(" PATH") = Environ("PATH")
    If Err.Number <> 0 Then
        L "environ-name-space-is-name: err " & Err.Number & " " & Err.Description
    Else
        L "environ-name-space-is-name: " & Show(r)
    End If
End Sub
Sub P106()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ("PATH ") = Environ("PATH")
    If Err.Number <> 0 Then
        L "environ-name-trailing-space: err " & Err.Number & " " & Err.Description
    Else
        L "environ-name-trailing-space: " & Show(r)
    End If
End Sub
Sub P107()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(True)
    If Err.Number <> 0 Then
        L "environ-bool: err " & Err.Number & " " & Err.Description
    Else
        L "environ-bool: " & Show(r)
    End If
End Sub
Sub P108()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(CInt(1)) = Environ(1)
    If Err.Number <> 0 Then
        L "environ-int-var-is-number: err " & Err.Number & " " & Err.Description
    Else
        L "environ-int-var-is-number: " & Show(r)
    End If
End Sub
Sub P109()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ("1") = Environ(1)
    If Err.Number <> 0 Then
        L "environ-str-num-is-name: err " & Err.Number & " " & Err.Description
    Else
        L "environ-str-num-is-name: " & Show(r)
    End If
End Sub
Sub P110()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Environ(Left(Environ(1), InStr(Environ(1), "=") - 1)) = Mid(Environ(1), InStr(Environ(1), "=") + 1)
    If Err.Number <> 0 Then
        L "environ-name-of-first: err " & Err.Number & " " & Err.Description
    Else
        L "environ-name-of-first: " & Show(r)
    End If
End Sub
Sub P111()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(True, "a", True, "b")
    If Err.Number <> 0 Then
        L "switch-first: err " & Err.Number & " " & Err.Description
    Else
        L "switch-first: " & Show(r)
    End If
End Sub
Sub P112()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(False, 1, True, 2)
    If Err.Number <> 0 Then
        L "switch-second: err " & Err.Number & " " & Err.Description
    Else
        L "switch-second: " & Show(r)
    End If
End Sub
Sub P113()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(False, 1, False, 2)
    If Err.Number <> 0 Then
        L "switch-none: err " & Err.Number & " " & Err.Description
    Else
        L "switch-none: " & Show(r)
    End If
End Sub
Sub P114()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(True, 1, False)
    If Err.Number <> 0 Then
        L "switch-odd: err " & Err.Number & " " & Err.Description
    Else
        L "switch-odd: " & Show(r)
    End If
End Sub
Sub P115()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(True)
    If Err.Number <> 0 Then
        L "switch-one: err " & Err.Number & " " & Err.Description
    Else
        L "switch-one: " & Show(r)
    End If
End Sub
Sub P116()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(0, "zero", 2, "two")
    If Err.Number <> 0 Then
        L "switch-num-cond: err " & Err.Number & " " & Err.Description
    Else
        L "switch-num-cond: " & Show(r)
    End If
End Sub
Sub P117()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch("True", "s")
    If Err.Number <> 0 Then
        L "switch-str-cond: err " & Err.Number & " " & Err.Description
    Else
        L "switch-str-cond: " & Show(r)
    End If
End Sub
Sub P118()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch("x", "s")
    If Err.Number <> 0 Then
        L "switch-str-cond-bad: err " & Err.Number & " " & Err.Description
    Else
        L "switch-str-cond-bad: " & Show(r)
    End If
End Sub
Sub P119()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(Null, 1, True, 2)
    If Err.Number <> 0 Then
        L "switch-null-cond: err " & Err.Number & " " & Err.Description
    Else
        L "switch-null-cond: " & Show(r)
    End If
End Sub
Sub P120()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(Empty, 1, True, 2)
    If Err.Number <> 0 Then
        L "switch-empty-cond: err " & Err.Number & " " & Err.Description
    Else
        L "switch-empty-cond: " & Show(r)
    End If
End Sub
Sub P121()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(True, 5)
    If Err.Number <> 0 Then
        L "switch-type: err " & Err.Number & " " & Err.Description
    Else
        L "switch-type: " & TypeName(r)
    End If
End Sub
Sub P122()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(True, Null)
    If Err.Number <> 0 Then
        L "switch-null-value: err " & Err.Number & " " & Err.Description
    Else
        L "switch-null-value: " & Show(r)
    End If
End Sub
Sub P123()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(True, F("v1", 1), False, F("v2", 2))
    If Err.Number <> 0 Then
        L "switch-evaluates-values: err " & Err.Number & " " & Err.Description
    Else
        L "switch-evaluates-values: " & Show(r)
    End If
End Sub
Sub P124()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(F("c1", True), 1, F("c2", True), 2)
    If Err.Number <> 0 Then
        L "switch-evaluates-conds: err " & Err.Number & " " & Err.Description
    Else
        L "switch-evaluates-conds: " & Show(r)
    End If
End Sub
Sub P125()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(Array(1), 1)
    If Err.Number <> 0 Then
        L "switch-array-cond: err " & Err.Number & " " & Err.Description
    Else
        L "switch-array-cond: " & Show(r)
    End If
End Sub
Sub P126()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Switch(False, 1, False, 2, False, 3, False, 4, False, 5, False, 6, False, 7, True, 8)
    If Err.Number <> 0 Then
        L "switch-14-pairs: err " & Err.Number & " " & Err.Description
    Else
        L "switch-14-pairs: " & Show(r)
    End If
End Sub
Sub P127()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(6)
    If Err.Number <> 0 Then
        L "error-6: err " & Err.Number & " " & Err.Description
    Else
        L "error-6: " & Show(r)
    End If
End Sub
Sub P128()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error$(6)
    If Err.Number <> 0 Then
        L "error-dollar-6: err " & Err.Number & " " & Err.Description
    Else
        L "error-dollar-6: " & Show(r)
    End If
End Sub
Sub P129()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(0)
    If Err.Number <> 0 Then
        L "error-0: err " & Err.Number & " " & Err.Description
    Else
        L "error-0: " & Show(r)
    End If
End Sub
Sub P130()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(1)
    If Err.Number <> 0 Then
        L "error-1: err " & Err.Number & " " & Err.Description
    Else
        L "error-1: " & Show(r)
    End If
End Sub
Sub P131()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(1000)
    If Err.Number <> 0 Then
        L "error-1000: err " & Err.Number & " " & Err.Description
    Else
        L "error-1000: " & Show(r)
    End If
End Sub
Sub P132()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(32767)
    If Err.Number <> 0 Then
        L "error-32767: err " & Err.Number & " " & Err.Description
    Else
        L "error-32767: " & Show(r)
    End If
End Sub
Sub P133()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(65535)
    If Err.Number <> 0 Then
        L "error-65535: err " & Err.Number & " " & Err.Description
    Else
        L "error-65535: " & Show(r)
    End If
End Sub
Sub P134()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(65536)
    If Err.Number <> 0 Then
        L "error-65536: err " & Err.Number & " " & Err.Description
    Else
        L "error-65536: " & Show(r)
    End If
End Sub
Sub P135()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(-1)
    If Err.Number <> 0 Then
        L "error-minus1: err " & Err.Number & " " & Err.Description
    Else
        L "error-minus1: " & Show(r)
    End If
End Sub
Sub P136()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(6.6)
    If Err.Number <> 0 Then
        L "error-6.6: err " & Err.Number & " " & Err.Description
    Else
        L "error-6.6: " & Show(r)
    End If
End Sub
Sub P137()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(5.5)
    If Err.Number <> 0 Then
        L "error-5.5: err " & Err.Number & " " & Err.Description
    Else
        L "error-5.5: " & Show(r)
    End If
End Sub
Sub P138()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error("6")
    If Err.Number <> 0 Then
        L "error-str: err " & Err.Number & " " & Err.Description
    Else
        L "error-str: " & Show(r)
    End If
End Sub
Sub P139()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(Null)
    If Err.Number <> 0 Then
        L "error-null: err " & Err.Number & " " & Err.Description
    Else
        L "error-null: " & Show(r)
    End If
End Sub
Sub P140()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(Empty)
    If Err.Number <> 0 Then
        L "error-empty: err " & Err.Number & " " & Err.Description
    Else
        L "error-empty: " & Show(r)
    End If
End Sub
Sub P141()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error
    If Err.Number <> 0 Then
        L "error-none-clean: err " & Err.Number & " " & Err.Description
    Else
        L "error-none-clean: " & Show(r)
    End If
End Sub
Sub P142()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error()
    If Err.Number <> 0 Then
        L "error-none-clean-parens: err " & Err.Number & " " & Err.Description
    Else
        L "error-none-clean-parens: " & Show(r)
    End If
End Sub
Sub P143()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(6)
    If Err.Number <> 0 Then
        L "error-type: err " & Err.Number & " " & Err.Description
    Else
        L "error-type: " & TypeName(r)
    End If
End Sub
Sub P144()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error$(Null)
    If Err.Number <> 0 Then
        L "error-dollar-null: err " & Err.Number & " " & Err.Description
    Else
        L "error-dollar-null: " & Show(r)
    End If
End Sub
Sub P145()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = Error(vbObjectError + 1)
    If Err.Number <> 0 Then
        L "error-vbObjectError: err " & Err.Number & " " & Err.Description
    Else
        L "error-vbObjectError: " & Show(r)
    End If
End Sub
Sub ErrorAfterRaise()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    Err.Raise 11
    r = Error
    L "error-after-raise: " & Show(r)
    r = Error()
    L "error-after-raise-parens: " & Show(r)
    Err.Raise 1000, , "custom text"
    r = Error
    L "error-after-raise-custom: " & Show(r) & " | Err.Description " & Err.Description
    Err.Clear
    Err.Number = 6
    r = Error
    L "error-after-number-only: " & Show(r)
End Sub
Sub ErrorSweep()
    Dim n As Long, s As String, c As Long
    On Error Resume Next
    For n = 0 To 65535
        Err.Clear
        s = Error(n)
        If Err.Number <> 0 Then
            L "sweep " & n & ": err " & Err.Number
        ElseIf s <> "Application-defined or object-defined error" Then
            L "sweep " & n & ": " & s
        Else
            c = c + 1
        End If
    Next
    L "sweep: " & c & " numbers gave Application-defined or object-defined error"
End Sub
Sub Main()
    P0
    P1
    P2
    P3
    P4
    P5
    P6
    P7
    P9
    P10
    P11
    P12
    P13
    P14
    P15
    P16
    P17
    P18
    P19
    P20
    P21
    P22
    P23
    P24
    P25
    P26
    P27
    P28
    P29
    P30
    P31
    P32
    P33
    P34
    P35
    P36
    P37
    P38
    P39
    P40
    P41
    P42
    P43
    P44
    P45
    P46
    P47
    P48
    P49
    P50
    P51
    P52
    P53
    P54
    P55
    P56
    P57
    P58
    P59
    P60
    P70
    P71
    P72
    P73
    P74
    P75
    P76
    P77
    P78
    P79
    P80
    P81
    P82
    P83
    P84
    P86
    P87
    P88
    P89
    P90
    P91
    P92
    P93
    P94
    P95
    P96
    P97
    P98
    P99
    P100
    P101
    P102
    P103
    P104
    P105
    P106
    P107
    P108
    P109
    P110
    P111
    P112
    P113
    P114
    P115
    P116
    P117
    P118
    P119
    P120
    P121
    P122
    P123
    P124
    P125
    P126
    P127
    P128
    P129
    P130
    P131
    P132
    P133
    P134
    P135
    P136
    P137
    P138
    P139
    P140
    P141
    P142
    P143
    P144
    P145
    TextRows
    ErrorAfterRaise
    ErrorSweep
End Sub
Public Sub HexDumpMain()
Main
End Sub
