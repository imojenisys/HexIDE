Attribute VB_Name = "Module1"
Sub Main()
#If "True" Then
    L """True"": true"
#Else
    L """True"": false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
