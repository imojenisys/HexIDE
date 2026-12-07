Attribute VB_Name = "Module1"
#Const S5 = "5"
#Const SA = "a"
#Const S10 = "10"
Sub Main()
#If 5 < SA Then
    L "5 < SA: true"
#Else
    L "5 < SA: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
