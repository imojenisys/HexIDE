Attribute VB_Name = "Module1"
Dim i As Integer, t As String, a(1) As Integer, x As Integer
Sub Bump(n As Integer)
    n = n + 1
End Sub
Sub App(s As String)
    s = s & "x"
End Sub
Function BumpF(n As Integer) As Integer
    n = n + 10
    BumpF = n
End Function
Public Sub HexDumpMain()
i = 1
Bump i%
Debug.Print "Bump i%: " & i
Call Bump(i%)
Debug.Print "Call Bump(i%): " & i
Bump (i%)
Debug.Print "Bump (i%): " & i
t = "a"
App t$
Debug.Print "App t$: " & t
Bump a%(1)
Debug.Print "Bump a%(1): " & a(1)
x = BumpF(i%)
Debug.Print "BumpF(i%): " & i & " " & x
End Sub
