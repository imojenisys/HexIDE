Attribute VB_Name = "Module1"
Sub Main()
#If N <> 0 Then
    L "N = -32768: N <> 0: true"
#Else
    L "N = -32768: N <> 0: false"
#End If
#If N = -1 Then
    L "N = -32768: N = -1: true"
#Else
    L "N = -32768: N = -1: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
