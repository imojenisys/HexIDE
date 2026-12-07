Attribute VB_Name = "Module1"
#Const N5 = 5
#Const S5 = "5"
#Const SA = "a"
#Const M = 32767
#Const ML = 2147483647
Sub Main()
#If N5 = "5.0" Then
    L "N5 = ""5.0"": true"
#Else
    L "N5 = ""5.0"": false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
