Attribute VB_Name = "Module1"
Sub Main()
#If A <> 0 Then
    L "A=1:B=2: A <> 0: true"
#Else
    L "A=1:B=2: A <> 0: false"
#End If
#If A = -1 Then
    L "A=1:B=2: A = -1: true"
#Else
    L "A=1:B=2: A = -1: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
