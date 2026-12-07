Attribute VB_Name = "Module2"
Option Compare Text
Dim sv As String, su As String, vv As Variant, vu As Variant


Public Function SelectCaseRowsT() As String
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
    SelectCaseRowsT = Trim$(r)
End Function

Public Function CollectionKeyT() As Variant
    Dim c As New Collection
    c.Add 1, "abc"
    On Error Resume Next
    c.Add 2, "ABC"
    CollectionKeyT = Err.Number
End Function

Public Function R0T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("abc" = "ABC")
    If Err.Number <> 0 Then
        R0T = "err " & Err.Number & " " & Err.Description
    Else
        R0T = Show(r)
    End If
End Function

Public Function R1T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("abc" <> "ABC")
    If Err.Number <> 0 Then
        R1T = "err " & Err.Number & " " & Err.Description
    Else
        R1T = Show(r)
    End If
End Function

Public Function R2T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" < "B")
    If Err.Number <> 0 Then
        R2T = "err " & Err.Number & " " & Err.Description
    Else
        R2T = Show(r)
    End If
End Function

Public Function R3T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("B" < "a")
    If Err.Number <> 0 Then
        R3T = "err " & Err.Number & " " & Err.Description
    Else
        R3T = Show(r)
    End If
End Function

Public Function R4T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" <= "A")
    If Err.Number <> 0 Then
        R4T = "err " & Err.Number & " " & Err.Description
    Else
        R4T = Show(r)
    End If
End Function

Public Function R5T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" < "A")
    If Err.Number <> 0 Then
        R5T = "err " & Err.Number & " " & Err.Description
    Else
        R5T = Show(r)
    End If
End Function

Public Function R6T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" > "A")
    If Err.Number <> 0 Then
        R6T = "err " & Err.Number & " " & Err.Description
    Else
        R6T = Show(r)
    End If
End Function

Public Function R7T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("_" < "a")
    If Err.Number <> 0 Then
        R7T = "err " & Err.Number & " " & Err.Description
    Else
        R7T = Show(r)
    End If
End Function

Public Function R8T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("Z" < "_")
    If Err.Number <> 0 Then
        R8T = "err " & Err.Number & " " & Err.Description
    Else
        R8T = Show(r)
    End If
End Function

Public Function R9T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("[" < "a")
    If Err.Number <> 0 Then
        R9T = "err " & Err.Number & " " & Err.Description
    Else
        R9T = Show(r)
    End If
End Function

Public Function R10T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("1" < "a")
    If Err.Number <> 0 Then
        R10T = "err " & Err.Number & " " & Err.Description
    Else
        R10T = Show(r)
    End If
End Function

Public Function R11T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (" " < "a")
    If Err.Number <> 0 Then
        R11T = "err " & Err.Number & " " & Err.Description
    Else
        R11T = Show(r)
    End If
End Function

Public Function R12T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" = "a ")
    If Err.Number <> 0 Then
        R12T = "err " & Err.Number & " " & Err.Description
    Else
        R12T = Show(r)
    End If
End Function

Public Function R13T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(233) = "e")
    If Err.Number <> 0 Then
        R13T = "err " & Err.Number & " " & Err.Description
    Else
        R13T = Show(r)
    End If
End Function

Public Function R14T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("e" < Chr(233))
    If Err.Number <> 0 Then
        R14T = "err " & Err.Number & " " & Err.Description
    Else
        R14T = Show(r)
    End If
End Function

Public Function R15T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(233) < "f")
    If Err.Number <> 0 Then
        R15T = "err " & Err.Number & " " & Err.Description
    Else
        R15T = Show(r)
    End If
End Function

Public Function R16T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(201) < "f")
    If Err.Number <> 0 Then
        R16T = "err " & Err.Number & " " & Err.Description
    Else
        R16T = Show(r)
    End If
End Function

Public Function R17T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(223) = "ss")
    If Err.Number <> 0 Then
        R17T = "err " & Err.Number & " " & Err.Description
    Else
        R17T = Show(r)
    End If
End Function

Public Function R18T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Chr(230) = "ae")
    If Err.Number <> 0 Then
        R18T = "err " & Err.Number & " " & Err.Description
    Else
        R18T = Show(r)
    End If
End Function

Public Function R19T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("coop" = "co-op")
    If Err.Number <> 0 Then
        R19T = "err " & Err.Number & " " & Err.Description
    Else
        R19T = Show(r)
    End If
End Function

Public Function R20T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("co-op" < "coop")
    If Err.Number <> 0 Then
        R20T = "err " & Err.Number & " " & Err.Description
    Else
        R20T = Show(r)
    End If
End Function

Public Function R21T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("its" < "its")
    If Err.Number <> 0 Then
        R21T = "err " & Err.Number & " " & Err.Description
    Else
        R21T = Show(r)
    End If
End Function

Public Function R22T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (sv = su)
    If Err.Number <> 0 Then
        R22T = "err " & Err.Number & " " & Err.Description
    Else
        R22T = Show(r)
    End If
End Function

Public Function R23T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (vv = vu)
    If Err.Number <> 0 Then
        R23T = "err " & Err.Number & " " & Err.Description
    Else
        R23T = Show(r)
    End If
End Function

Public Function R24T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (vv = su)
    If Err.Number <> 0 Then
        R24T = "err " & Err.Number & " " & Err.Description
    Else
        R24T = Show(r)
    End If
End Function

Public Function R25T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (su < sv)
    If Err.Number <> 0 Then
        R25T = "err " & Err.Number & " " & Err.Description
    Else
        R25T = Show(r)
    End If
End Function

Public Function R26T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("a" = Null)
    If Err.Number <> 0 Then
        R26T = "err " & Err.Number & " " & Err.Description
    Else
        R26T = Show(r)
    End If
End Function

Public Function R27T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("10" < 9)
    If Err.Number <> 0 Then
        R27T = "err " & Err.Number & " " & Err.Description
    Else
        R27T = Show(r)
    End If
End Function

Public Function R28T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("5" = 5)
    If Err.Number <> 0 Then
        R28T = "err " & Err.Number & " " & Err.Description
    Else
        R28T = Show(r)
    End If
End Function

Public Function R29T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (BinaryEquals("abc", "ABC"))
    If Err.Number <> 0 Then
        R29T = "err " & Err.Number & " " & Err.Description
    Else
        R29T = Show(r)
    End If
End Function

Public Function R30T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (InStr("ABC", "b"))
    If Err.Number <> 0 Then
        R30T = "err " & Err.Number & " " & Err.Description
    Else
        R30T = Show(r)
    End If
End Function

Public Function R31T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (InStr(1, "ABC", "b"))
    If Err.Number <> 0 Then
        R31T = "err " & Err.Number & " " & Err.Description
    Else
        R31T = Show(r)
    End If
End Function

Public Function R32T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (InStr(1, "ABC", "b", 0))
    If Err.Number <> 0 Then
        R32T = "err " & Err.Number & " " & Err.Description
    Else
        R32T = Show(r)
    End If
End Function

Public Function R33T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (InStrRev("ABCabc", "B"))
    If Err.Number <> 0 Then
        R33T = "err " & Err.Number & " " & Err.Description
    Else
        R33T = Show(r)
    End If
End Function

Public Function R34T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Replace("ABCabc", "b", "x"))
    If Err.Number <> 0 Then
        R34T = "err " & Err.Number & " " & Err.Description
    Else
        R34T = Show(r)
    End If
End Function

Public Function R35T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Split("aXbxc", "x"))
    If Err.Number <> 0 Then
        R35T = "err " & Err.Number & " " & Err.Description
    Else
        R35T = Show(r)
    End If
End Function

Public Function R36T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (Filter(Array("A", "b", "a"), "a"))
    If Err.Number <> 0 Then
        R36T = "err " & Err.Number & " " & Err.Description
    Else
        R36T = Show(r)
    End If
End Function

Public Function R37T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (StrComp("a", "A"))
    If Err.Number <> 0 Then
        R37T = "err " & Err.Number & " " & Err.Description
    Else
        R37T = Show(r)
    End If
End Function

Public Function R38T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = ("ABC" Like "a*")
    If Err.Number <> 0 Then
        R38T = "err " & Err.Number & " " & Err.Description
    Else
        R38T = Show(r)
    End If
End Function

Public Function R39T() As String
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    sv = "abc": su = "ABC": vv = "abc": vu = "ABC"
    r = (CollectionKeyT())
    If Err.Number <> 0 Then
        R39T = "err " & Err.Number & " " & Err.Description
    Else
        R39T = Show(r)
    End If
End Function
