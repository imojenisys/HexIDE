Attribute VB_Name = "Module1"
Sub Main()
#If "1" Then
    L """1"": true"
#Else
    L """1"": false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
