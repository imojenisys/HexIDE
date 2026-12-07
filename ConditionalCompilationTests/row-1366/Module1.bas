Attribute VB_Name = "Module1"
Sub Main()
#If X Then
    L "X = +1: X: true"
#Else
    L "X = +1: X: false"
#End If
#If X = 1 Then
    L "X = +1: X = 1: true"
#Else
    L "X = +1: X = 1: false"
#End If
#If Win32 Then
    L "X = +1: Win32: true"
#Else
    L "X = +1: Win32: false"
#End If
#If VBA7 Then
    L "X = +1: VBA7: true"
#Else
    L "X = +1: VBA7: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
