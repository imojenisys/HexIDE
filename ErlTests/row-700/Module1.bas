Attribute VB_Name = "Module1"
Dim x As Integer
Sub E1()
    On Error GoTo h
10  x = 1
20  x = 1 / 0
30  x = 2
    Exit Sub
h:
    Debug.Print "E1: Erl " & Erl & " " & TypeName(Erl) & " err " & Err.Number
End Sub
Sub E2()
    On Error GoTo h
10  x = 1
20  x = 2
    x = 1 / 0
    Exit Sub
h:
    Debug.Print "E2: Erl " & Erl
End Sub
Sub E3()
    On Error GoTo h
    x = 1 / 0
    Exit Sub
h:
    Debug.Print "E3: Erl " & Erl
End Sub
Sub Callee()
    x = 1 / 0
End Sub
Sub NumberedCallee()
5   x = 0
6   x = 1 / 0
End Sub
Sub E4()
    On Error GoTo h
30  x = 1
40  Callee
50  x = 2
    Exit Sub
h:
    Debug.Print "E4: Erl " & Erl
End Sub
Sub E5()
    On Error GoTo h
30  x = 1
40  NumberedCallee
50  x = 2
    Exit Sub
h:
    Debug.Print "E5: Erl " & Erl
End Sub
Sub E7()
    On Error Resume Next
100 x = 1 / 0
    Debug.Print "E7 on 100: Erl " & Erl & " err " & Err.Number
200 x = 3
    Debug.Print "E7 after 200: Erl " & Erl
    x = 1 / 0
    Debug.Print "E7 again: Erl " & Erl
End Sub
Sub E8()
    On Error GoTo h
65529 x = 1 / 0
    Exit Sub
h:
    Debug.Print "E8: Erl " & Erl & " " & TypeName(Erl)
End Sub
Sub E9()
    On Error GoTo h
70000 x = 1 / 0
    Exit Sub
h:
    Debug.Print "E9: Erl " & Erl
End Sub
Sub E10()
    On Error GoTo h
10  x = 1
lbl: x = 1 / 0
    Exit Sub
h:
    Debug.Print "E10: Erl " & Erl
End Sub
Sub E11()
    On Error GoTo h
10  Err.Raise 1234
    Exit Sub
h:
    Debug.Print "E11: Erl " & Erl & " err " & Err.Number
End Sub
Sub E12()
    On Error GoTo h
10  x = 1
20  If x = 1 Then x = 1 / 0
    Exit Sub
h:
    Debug.Print "E12: Erl " & Erl
End Sub
Sub E13()
    Dim i As Integer
    On Error GoTo h
10  For i = 1 To 3
20      If i = 2 Then x = 1 / 0
30  Next
    Exit Sub
h:
    Debug.Print "E13: Erl " & Erl & " i " & i
End Sub
Public Sub HexDumpMain()
Debug.Print "no error yet: Erl " & Erl & " " & TypeName(Erl)
E1
E2
E3
E4
E5
E7
E8
E9
E10
E11
E12
E13
End Sub
