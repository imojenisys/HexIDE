Attribute VB_Name = "Module1"
#Const S5 = "5"
#Const SA = "a"
#Const S10 = "10"
Sub Main()
#If SA = 5 Then
    L "SA = 5: true"
#Else
    L "SA = 5: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
