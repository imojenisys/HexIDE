Attribute VB_Name = "Module1"
Sub Main()
#If 0 Then
#If 1 Then
#ElseIf 1 / 0 Then
#End If
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
