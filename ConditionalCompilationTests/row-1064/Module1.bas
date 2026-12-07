Attribute VB_Name = "Module1"
Sub Main()
#If Len("abc") = 3 Then
    L "Len(""abc"") = 3: true"
#Else
    L "Len(""abc"") = 3: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
