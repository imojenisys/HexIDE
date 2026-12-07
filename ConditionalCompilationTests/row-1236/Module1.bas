Attribute VB_Name = "Module1"
Sub Main()
#If Abs(-1) = 1 Then
    L "Abs(-1) = 1: true"
#Else
    L "Abs(-1) = 1: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
