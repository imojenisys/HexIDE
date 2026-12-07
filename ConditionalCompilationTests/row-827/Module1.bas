Attribute VB_Name = "Module1"
Sub Main()
#If 1 Then
    L "first"
#ElseIf 1 / 0 Then
    L "second"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
