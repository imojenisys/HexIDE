Attribute VB_Name = "Module1"
Sub Main()
#If LenB("ab") = 4 Then
    L "LenB(""ab"") = 4: true"
#Else
    L "LenB(""ab"") = 4: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
