Attribute VB_Name = "Module1"
Dim c As Boolean
Function Boom() As Long
    Boom = 1 / 0
End Function
Function BoomV()
    Dim d As Double
    d = 1 / 0
End Function
Function BoomArr() As Long()
    Dim d As Double
    d = 1 / 0
End Function
Function Ask() As Long
    Debug.Print "ask"
    Ask = 1 / 0
End Function
Function T(ByVal label, ByVal v)
    Debug.Print label
    T = v
End Function
Function LimitOr(ByVal pass) As Long
    If pass = 2 Then
        LimitOr = 1 / 0
    Else
        LimitOr = 5
    End If
End Function
Function StepOr(ByVal pass) As Long
    If pass = 2 Then
        StepOr = 1 / 0
    Else
        StepOr = 2
    End If
End Function
Function StartOr(ByVal pass) As Long
    If pass = 2 Then
        StartOr = 1 / 0
    Else
        StartOr = 1
    End If
End Function
Sub ForInSub(ByVal pass)
    Dim i As Long, n, trail
    On Error Resume Next
    i = 3
    For i = 1 To LimitOr(pass)
        n = n + 1
        trail = trail & " " & i
        If n >= 8 Then Exit For
    Next
    Debug.Print n & ":" & trail & ":" & i & "|" & Err.Number
End Sub
Public Sub HexDumpMain()
On Error Resume Next
c = True
For c = 1 To Boom()
Debug.Print c
Next
End Sub
