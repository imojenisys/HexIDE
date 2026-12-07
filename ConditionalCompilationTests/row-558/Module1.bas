Attribute VB_Name = "Module1"
Sub Main()
#If Len(5) = 2 Then
    L "Len(5) = 2: true"
#Else
    L "Len(5) = 2: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
