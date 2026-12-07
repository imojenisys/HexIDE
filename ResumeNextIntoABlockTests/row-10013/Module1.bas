Attribute VB_Name = "Module1"
Dim v, c, d, n
Public Sub HexDumpMain()
v = Null
n = 0
If v Then
    c = "Then"
Else
    c = "Else"
End If
If v Then d = "Then" Else d = "Else"
Do While v
    n = n + 1
    If n >= 2 Then Exit Do
Loop
Debug.Print c & "|" & d & "|" & n
End Sub
