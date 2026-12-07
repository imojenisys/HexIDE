Attribute VB_Name = "Module1"
Sub Main()
#If M <> 0 Then
    L "M = 32767: M <> 0: true"
#Else
    L "M = 32767: M <> 0: false"
#End If
#If M = -1 Then
    L "M = 32767: M = -1: true"
#Else
    L "M = 32767: M = -1: false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
