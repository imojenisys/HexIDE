Attribute VB_Name = "Module1"
Sub Main()
#If NEG <> 0 Then
    L "NEG = -1: NEG <> 0: true"
#Else
    L "NEG = -1: NEG <> 0: false"
#End If
#If NEG = -1 Then
    L "NEG = -1: NEG = -1: true"
#Else
    L "NEG = -1: NEG = -1: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
