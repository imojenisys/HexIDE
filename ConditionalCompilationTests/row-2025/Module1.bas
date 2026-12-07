Attribute VB_Name = "Module1"
#Const N5 = 5
#Const S5 = "5"
#Const SA = "a"
#Const M = 32767
#Const ML = 2147483647
Sub Main()
#If M * 2 = 65534 Then
    L "M * 2 = 65534: true"
#Else
    L "M * 2 = 65534: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
