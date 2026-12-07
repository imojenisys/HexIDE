Attribute VB_Name = "Module1"
Sub Main()
#If Empty Then
    L "Empty: true"
#Else
    L "Empty: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
