Attribute VB_Name = "Module1"
Sub Main()
#If Q = 4 Then
    L "Q in Module1: true"
#Else
    L "Q in Module1: false"
#End If
    Other2
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
