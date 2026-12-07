Attribute VB_Name = "Module1"
Sub Main()
#If X Then
    L "x = 3: X: true"
#Else
    L "x = 3: X: false"
#End If
#If X = 1 Then
    L "x = 3: X = 1: true"
#Else
    L "x = 3: X = 1: false"
#End If
#If Win32 Then
    L "x = 3: Win32: true"
#Else
    L "x = 3: Win32: false"
#End If
#If VBA7 Then
    L "x = 3: VBA7: true"
#Else
    L "x = 3: VBA7: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
