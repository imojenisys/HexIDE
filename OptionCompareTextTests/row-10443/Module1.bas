Attribute VB_Name = "Module1"
Option Compare Binary
Dim sv As String, su As String, vv As Variant, vu As Variant
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Function Show(v As Variant) As String
    If IsNull(v) Then
        Show = "Null"
    ElseIf IsEmpty(v) Then
        Show = "Empty"
    ElseIf IsArray(v) Then
        Show = TypeName(v) & " " & (UBound(v) - LBound(v) + 1)
    Else
        Show = TypeName(v) & " " & CStr(v)
    End If
End Function
Public Function BinaryEquals(ByVal a As String, ByVal b As String) As Boolean
    BinaryEquals = (a = b)
End Function
Public Function SelectCaseRowsB() As String
    Dim s As String, r As String
    s = "a"
    Select Case s
        Case "A": r = r & "case-A "
        Case Else: r = r & "else "
    End Select
    s = "B"
    Select Case s
        Case "a" To "c": r = r & "range "
        Case Else: r = r & "else "
    End Select
    s = "A"
    Select Case s
        Case Is < "b": r = r & "is-lt "
        Case Else: r = r & "else "
    End Select
    s = "abc"
    Select Case s
        Case Is = "ABC": r = r & "is-eq "
        Case Else: r = r & "else "
    End Select
    s = "_"
    Select Case s
        Case "A" To "z": r = r & "range-A-z "
        Case Else: r = r & "else "
    End Select
    SelectCaseRowsB = Trim$(r)
End Function
Public Function CollectionKeyB() As Variant
    Dim c As New Collection
    c.Add 1, "abc"
    On Error Resume Next
    c.Add 2, "ABC"
    CollectionKeyB = Err.Number
End Function
Public Function R0B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("abc" = "ABC")
    If Err.Number <> 0 Then
        R0B = "err " & Err.Number & " " & Err.Description
    Else
        R0B = Show(r)
    End If
End Function
Public Function R1B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("abc" <> "ABC")
    If Err.Number <> 0 Then
        R1B = "err " & Err.Number & " " & Err.Description
    Else
        R1B = Show(r)
    End If
End Function
Public Function R2B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" < "B")
    If Err.Number <> 0 Then
        R2B = "err " & Err.Number & " " & Err.Description
    Else
        R2B = Show(r)
    End If
End Function
Public Function R3B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("B" < "a")
    If Err.Number <> 0 Then
        R3B = "err " & Err.Number & " " & Err.Description
    Else
        R3B = Show(r)
    End If
End Function
Public Function R4B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" <= "A")
    If Err.Number <> 0 Then
        R4B = "err " & Err.Number & " " & Err.Description
    Else
        R4B = Show(r)
    End If
End Function
Public Function R5B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" < "A")
    If Err.Number <> 0 Then
        R5B = "err " & Err.Number & " " & Err.Description
    Else
        R5B = Show(r)
    End If
End Function
Public Function R6B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" > "A")
    If Err.Number <> 0 Then
        R6B = "err " & Err.Number & " " & Err.Description
    Else
        R6B = Show(r)
    End If
End Function
Public Function R7B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("_" < "a")
    If Err.Number <> 0 Then
        R7B = "err " & Err.Number & " " & Err.Description
    Else
        R7B = Show(r)
    End If
End Function
Public Function R8B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("Z" < "_")
    If Err.Number <> 0 Then
        R8B = "err " & Err.Number & " " & Err.Description
    Else
        R8B = Show(r)
    End If
End Function
Public Function R9B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("[" < "a")
    If Err.Number <> 0 Then
        R9B = "err " & Err.Number & " " & Err.Description
    Else
        R9B = Show(r)
    End If
End Function
Public Function R10B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("1" < "a")
    If Err.Number <> 0 Then
        R10B = "err " & Err.Number & " " & Err.Description
    Else
        R10B = Show(r)
    End If
End Function
Public Function R11B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (" " < "a")
    If Err.Number <> 0 Then
        R11B = "err " & Err.Number & " " & Err.Description
    Else
        R11B = Show(r)
    End If
End Function
Public Function R12B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" = "a ")
    If Err.Number <> 0 Then
        R12B = "err " & Err.Number & " " & Err.Description
    Else
        R12B = Show(r)
    End If
End Function
Public Function R13B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(233) = "e")
    If Err.Number <> 0 Then
        R13B = "err " & Err.Number & " " & Err.Description
    Else
        R13B = Show(r)
    End If
End Function
Public Function R14B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("e" < Chr(233))
    If Err.Number <> 0 Then
        R14B = "err " & Err.Number & " " & Err.Description
    Else
        R14B = Show(r)
    End If
End Function
Public Function R15B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(233) < "f")
    If Err.Number <> 0 Then
        R15B = "err " & Err.Number & " " & Err.Description
    Else
        R15B = Show(r)
    End If
End Function
Public Function R16B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(201) < "f")
    If Err.Number <> 0 Then
        R16B = "err " & Err.Number & " " & Err.Description
    Else
        R16B = Show(r)
    End If
End Function
Public Function R17B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(223) = "ss")
    If Err.Number <> 0 Then
        R17B = "err " & Err.Number & " " & Err.Description
    Else
        R17B = Show(r)
    End If
End Function
Public Function R18B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(230) = "ae")
    If Err.Number <> 0 Then
        R18B = "err " & Err.Number & " " & Err.Description
    Else
        R18B = Show(r)
    End If
End Function
Public Function R19B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("coop" = "co-op")
    If Err.Number <> 0 Then
        R19B = "err " & Err.Number & " " & Err.Description
    Else
        R19B = Show(r)
    End If
End Function
Public Function R20B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("co-op" < "coop")
    If Err.Number <> 0 Then
        R20B = "err " & Err.Number & " " & Err.Description
    Else
        R20B = Show(r)
    End If
End Function
Public Function R21B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("its" < "its")
    If Err.Number <> 0 Then
        R21B = "err " & Err.Number & " " & Err.Description
    Else
        R21B = Show(r)
    End If
End Function
Public Function R22B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (sv = su)
    If Err.Number <> 0 Then
        R22B = "err " & Err.Number & " " & Err.Description
    Else
        R22B = Show(r)
    End If
End Function
Public Function R23B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (vv = vu)
    If Err.Number <> 0 Then
        R23B = "err " & Err.Number & " " & Err.Description
    Else
        R23B = Show(r)
    End If
End Function
Public Function R24B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (vv = su)
    If Err.Number <> 0 Then
        R24B = "err " & Err.Number & " " & Err.Description
    Else
        R24B = Show(r)
    End If
End Function
Public Function R25B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (su < sv)
    If Err.Number <> 0 Then
        R25B = "err " & Err.Number & " " & Err.Description
    Else
        R25B = Show(r)
    End If
End Function
Public Function R26B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" = Null)
    If Err.Number <> 0 Then
        R26B = "err " & Err.Number & " " & Err.Description
    Else
        R26B = Show(r)
    End If
End Function
Public Function R27B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("10" < 9)
    If Err.Number <> 0 Then
        R27B = "err " & Err.Number & " " & Err.Description
    Else
        R27B = Show(r)
    End If
End Function
Public Function R28B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("5" = 5)
    If Err.Number <> 0 Then
        R28B = "err " & Err.Number & " " & Err.Description
    Else
        R28B = Show(r)
    End If
End Function
Public Function R29B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (BinaryEquals("abc", "ABC"))
    If Err.Number <> 0 Then
        R29B = "err " & Err.Number & " " & Err.Description
    Else
        R29B = Show(r)
    End If
End Function
Public Function R30B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (InStr("ABC", "b"))
    If Err.Number <> 0 Then
        R30B = "err " & Err.Number & " " & Err.Description
    Else
        R30B = Show(r)
    End If
End Function
Public Function R31B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (InStr(1, "ABC", "b"))
    If Err.Number <> 0 Then
        R31B = "err " & Err.Number & " " & Err.Description
    Else
        R31B = Show(r)
    End If
End Function
Public Function R32B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (InStr(1, "ABC", "b", 0))
    If Err.Number <> 0 Then
        R32B = "err " & Err.Number & " " & Err.Description
    Else
        R32B = Show(r)
    End If
End Function
Public Function R33B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (InStrRev("ABCabc", "B"))
    If Err.Number <> 0 Then
        R33B = "err " & Err.Number & " " & Err.Description
    Else
        R33B = Show(r)
    End If
End Function
Public Function R34B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Replace("ABCabc", "b", "x"))
    If Err.Number <> 0 Then
        R34B = "err " & Err.Number & " " & Err.Description
    Else
        R34B = Show(r)
    End If
End Function
Public Function R35B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Split("aXbxc", "x"))
    If Err.Number <> 0 Then
        R35B = "err " & Err.Number & " " & Err.Description
    Else
        R35B = Show(r)
    End If
End Function
Public Function R36B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Filter(Array("A", "b", "a"), "a"))
    If Err.Number <> 0 Then
        R36B = "err " & Err.Number & " " & Err.Description
    Else
        R36B = Show(r)
    End If
End Function
Public Function R37B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (StrComp("a", "A"))
    If Err.Number <> 0 Then
        R37B = "err " & Err.Number & " " & Err.Description
    Else
        R37B = Show(r)
    End If
End Function
Public Function R38B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("ABC" Like "a*")
    If Err.Number <> 0 Then
        R38B = "err " & Err.Number & " " & Err.Description
    Else
        R38B = Show(r)
    End If
End Function
Public Function R39B() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (CollectionKeyB())
    If Err.Number <> 0 Then
        R39B = "err " & Err.Number & " " & Err.Description
    Else
        R39B = Show(r)
    End If
End Function
Sub Main()
    L "eq-case: B=" & R0B() & " | T=" & R0T()
    L "ne-case: B=" & R1B() & " | T=" & R1T()
    L "lt-a-B: B=" & R2B() & " | T=" & R2T()
    L "lt-B-a: B=" & R3B() & " | T=" & R3T()
    L "le-a-A: B=" & R4B() & " | T=" & R4T()
    L "lt-a-A: B=" & R5B() & " | T=" & R5T()
    L "gt-a-A: B=" & R6B() & " | T=" & R6T()
    L "lt-us-a: B=" & R7B() & " | T=" & R7T()
    L "lt-Z-us: B=" & R8B() & " | T=" & R8T()
    L "lt-br-a: B=" & R9B() & " | T=" & R9T()
    L "lt-1-a: B=" & R10B() & " | T=" & R10T()
    L "lt-sp-a: B=" & R11B() & " | T=" & R11T()
    L "eq-trailing: B=" & R12B() & " | T=" & R12T()
    L "eq-e-acute-e: B=" & R13B() & " | T=" & R13T()
    L "lt-e-e-acute: B=" & R14B() & " | T=" & R14T()
    L "lt-e-acute-f: B=" & R15B() & " | T=" & R15T()
    L "lt-E-acute-f: B=" & R16B() & " | T=" & R16T()
    L "eq-sz-ss: B=" & R17B() & " | T=" & R17T()
    L "eq-ae: B=" & R18B() & " | T=" & R18T()
    L "eq-hyphen: B=" & R19B() & " | T=" & R19T()
    L "lt-hyphen: B=" & R20B() & " | T=" & R20T()
    L "lt-apos: B=" & R21B() & " | T=" & R21T()
    L "eq-vars: B=" & R22B() & " | T=" & R22T()
    L "eq-variants: B=" & R23B() & " | T=" & R23T()
    L "eq-var-str: B=" & R24B() & " | T=" & R24T()
    L "lt-vars: B=" & R25B() & " | T=" & R25T()
    L "eq-null: B=" & R26B() & " | T=" & R26T()
    L "cross-module: B=" & R29B() & " | T=" & R29T()
    L "instr-explicit-0: B=" & R32B() & " | T=" & R32T()
    L "like: B=" & R38B() & " | T=" & R38T()
    L "collection-key: B=" & R39B() & " | T=" & R39T()
    L "select-case: B=" & SelectCaseRowsB() & " | T=" & SelectCaseRowsT()
End Sub
Public Sub HexDumpMain()
Main
End Sub
