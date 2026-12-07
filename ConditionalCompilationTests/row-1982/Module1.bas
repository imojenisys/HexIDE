Attribute VB_Name = "Module1"
#Const N5 = 5
#Const S5 = "5"
#Const SA = "a"
#Const M = 32767
#Const ML = 2147483647
Sub Main()
#If ML + 1 = 2147483648# Then
    L "ML + 1 = 2147483648#: true"
#Else
    L "ML + 1 = 2147483648#: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
