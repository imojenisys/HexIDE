Attribute VB_Name = "Module1"
Option Compare Text
Sub Main()
#If "Z" < "a" Then
    L """Z"" < ""a"": true"
#Else
    L """Z"" < ""a"": false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
