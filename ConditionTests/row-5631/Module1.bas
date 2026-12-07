Attribute VB_Name = "Module1"
Dim k As Integer, s As String
Function P(ByVal form As Integer, v As Variant) As String
    Dim n As Integer, c As String
    On Error GoTo Fail
    Select Case form
    Case 1
        If v Then c = "T" Else c = "E"
    Case 2
        If v Then
            c = "T"
        Else
            c = "E"
        End If
    Case 3
        If False Then
            c = "X"
        ElseIf v Then
            c = "T"
        Else
            c = "E"
        End If
    Case 4
        While v
            n = n + 1
            If n >= 2 Then GoTo Done
        Wend
    Case 5
        Do While v
            n = n + 1
            If n >= 2 Then Exit Do
        Loop
    Case 6
        Do Until v
            n = n + 1
            If n >= 2 Then Exit Do
        Loop
    Case 7
        Do
            n = n + 1
            If n >= 3 Then Exit Do
        Loop While v
    Case 8
        Do
            n = n + 1
            If n >= 3 Then Exit Do
        Loop Until v
    End Select
Done:
    P = c & n
    Exit Function
Fail:
    P = "err " & Err.Number
End Function
Public Sub HexDumpMain()
For k = 1 To 8
    s = s & "|" & P(k, Null)
Next
Debug.Print Mid(s, 2)
End Sub
