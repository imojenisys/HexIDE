Attribute VB_Name = "Module1"
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Function F()
    Dim F
    F = 3
End Function
Sub Main()
    L "F: " & F()
End Sub
Public Sub HexDumpMain()
Main
End Sub
