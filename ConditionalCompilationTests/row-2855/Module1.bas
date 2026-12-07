Attribute VB_Name = "Module1"
#Const A = 1
#Const S = "x"
#Const B = A + 1
#Const C = Not A
#Const D = Win32
#Const E = Nope
Sub Main()
#If Foo Then
    L "Foo: true"
#Else
    L "Foo: false"
#End If
#If Not Foo Then
    L "Not Foo: true"
#Else
    L "Not Foo: false"
#End If
#If Foo = 0 Then
    L "Foo = 0: true"
#Else
    L "Foo = 0: false"
#End If
#If Foo = "" Then
    L "Foo = """": true"
#Else
    L "Foo = """": false"
#End If
#If Win16 Then
    L "Win16: true"
#Else
    L "Win16: false"
#End If
#If Win32 Then
    L "Win32: true"
#Else
    L "Win32: false"
#End If
#If Not Win32 Then
    L "Not Win32: true"
#Else
    L "Not Win32: false"
#End If
#If Win32 = 1 Then
    L "Win32 = 1: true"
#Else
    L "Win32 = 1: false"
#End If
#If Win32 = -1 Then
    L "Win32 = -1: true"
#Else
    L "Win32 = -1: false"
#End If
#If Win32 = True Then
    L "Win32 = True: true"
#Else
    L "Win32 = True: false"
#End If
#If Not Win16 Then
    L "Not Win16: true"
#Else
    L "Not Win16: false"
#End If
#If VBA6 Then
    L "VBA6: true"
#Else
    L "VBA6: false"
#End If
#If VBA7 Then
    L "VBA7: true"
#Else
    L "VBA7: false"
#End If
#If Win64 Then
    L "Win64: true"
#Else
    L "Win64: false"
#End If
#If Mac Then
    L "Mac: true"
#Else
    L "Mac: false"
#End If
#If Not Win64 Then
    L "Not Win64: true"
#Else
    L "Not Win64: false"
#End If
#If 1 + 1 = 2 Then
    L "1 + 1 = 2: true"
#Else
    L "1 + 1 = 2: false"
#End If
#If 5 \ 2 = 2 Then
    L "5 \ 2 = 2: true"
#Else
    L "5 \ 2 = 2: false"
#End If
#If 7 Mod 3 = 1 Then
    L "7 Mod 3 = 1: true"
#Else
    L "7 Mod 3 = 1: false"
#End If
#If 2 ^ 3 = 8 Then
    L "2 ^ 3 = 8: true"
#Else
    L "2 ^ 3 = 8: false"
#End If
#If 7 / 2 = 3.5 Then
    L "7 / 2 = 3.5: true"
#Else
    L "7 / 2 = 3.5: false"
#End If
#If -1 Then
    L "-1: true"
#Else
    L "-1: false"
#End If
#If 0 Then
    L "0: true"
#Else
    L "0: false"
#End If
#If 0.4 Then
    L "0.4: true"
#Else
    L "0.4: false"
#End If
#If 1 And 2 Then
    L "1 And 2: true"
#Else
    L "1 And 2: false"
#End If
#If 1 Or 2 Then
    L "1 Or 2: true"
#Else
    L "1 Or 2: false"
#End If
#If 3 Xor 3 Then
    L "3 Xor 3: true"
#Else
    L "3 Xor 3: false"
#End If
#If Not 0 Then
    L "Not 0: true"
#Else
    L "Not 0: false"
#End If
#If Not 1 Then
    L "Not 1: true"
#Else
    L "Not 1: false"
#End If
#If Not -1 Then
    L "Not -1: true"
#Else
    L "Not -1: false"
#End If
#If True Then
    L "True: true"
#Else
    L "True: false"
#End If
#If False Then
    L "False: true"
#Else
    L "False: false"
#End If
#If True = -1 Then
    L "True = -1: true"
#Else
    L "True = -1: false"
#End If
#If 1 Eqv 1 Then
    L "1 Eqv 1: true"
#Else
    L "1 Eqv 1: false"
#End If
#If 0 Imp 0 Then
    L "0 Imp 0: true"
#Else
    L "0 Imp 0: false"
#End If
#If "a" = "a" Then
    L """a"" = ""a"": true"
#Else
    L """a"" = ""a"": false"
#End If
#If "a" & "b" = "ab" Then
    L """a"" & ""b"" = ""ab"": true"
#Else
    L """a"" & ""b"" = ""ab"": false"
#End If
#If "B" > "a" Then
    L """B"" > ""a"": true"
#Else
    L """B"" > ""a"": false"
#End If
#If "10" < "9" Then
    L """10"" < ""9"": true"
#Else
    L """10"" < ""9"": false"
#End If
#If "a" = "A" Then
    L """a"" = ""A"": true"
#Else
    L """a"" = ""A"": false"
#End If
#If &H10 = 16 Then
    L "&H10 = 16: true"
#Else
    L "&H10 = 16: false"
#End If
#If 1.5 = 1.5 Then
    L "1.5 = 1.5: true"
#Else
    L "1.5 = 1.5: false"
#End If
#If 2 > 1 And 3 > 2 Then
    L "2 > 1 And 3 > 2: true"
#Else
    L "2 > 1 And 3 > 2: false"
#End If
#If 1 <> 2 Then
    L "1 <> 2: true"
#Else
    L "1 <> 2: false"
#End If
#If 2 >= 2 Then
    L "2 >= 2: true"
#Else
    L "2 >= 2: false"
#End If
#If A Then
    L "A: true"
#Else
    L "A: false"
#End If
#If B = 2 Then
    L "B = 2: true"
#Else
    L "B = 2: false"
#End If
#If S = "x" Then
    L "S = ""x"": true"
#Else
    L "S = ""x"": false"
#End If
#If C Then
    L "C: true"
#Else
    L "C: false"
#End If
#If C = -2 Then
    L "C = -2: true"
#Else
    L "C = -2: false"
#End If
#If D = Win32 Then
    L "D = Win32: true"
#Else
    L "D = Win32: false"
#End If
#If E = 0 Then
    L "E = 0: true"
#Else
    L "E = 0: false"
#End If
#If E = "" Then
    L "E = """": true"
#Else
    L "E = """": false"
#End If
#If a = 1 Then
    L "a = 1: true"
#Else
    L "a = 1: false"
#End If
#If ARG = 5 Then
    L "ARG = 5: true"
#Else
    L "ARG = 5: false"
#End If
#If FLAG Then
    L "FLAG: true"
#Else
    L "FLAG: false"
#End If
#If ARG = "5" Then
    L "ARG = ""5"": true"
#Else
    L "ARG = ""5"": false"
#End If
#If LATE Then
    L "LATE before its #Const: true"
#Else
    L "LATE before its #Const: false"
#End If
#Const LATE = 1
#If LATE Then
    L "LATE after its #Const: true"
#Else
    L "LATE after its #Const: false"
#End If
#Const P = 1
    Other
    Module2Rows
#If 1 Then ' a comment
    L "comment after Then: compiled"
#End If
#If 1 Then
#If 0 Then
    L "nested: inner true"
#Else
    L "nested: inner false"
#End If
#End If
#If 0 Then
    L "elseif: first"
#ElseIf 1 Then
    L "elseif: second"
#ElseIf 1 Then
    L "elseif: third"
#Else
    L "elseif: else"
#End If
    L "end"
End Sub
Sub Other()
#If P Then
    L "P from Main, read in Other: true"
#Else
    L "P from Main, read in Other: false"
#End If
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
