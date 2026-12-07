Attribute VB_Name = "Module1"
Dim s As String
Sub Check(ByVal text As String, ByVal caller As Long)
    Debug.Print VarPtr(text) <> caller
End Sub
Public Sub HexDumpMain()
s = "abc"
Check s, VarPtr(s)
End Sub
