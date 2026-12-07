Attribute VB_Name = "Module1"
#Const ARG = ARG + 1
Sub Main()
#If ARG = 6 Then
    L "ARG after #Const ARG = ARG + 1: true"
#Else
    L "ARG after #Const ARG = ARG + 1: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
