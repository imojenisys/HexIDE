Attribute VB_Name = "Module1"
Dim a(1) As Long
Sub Check(ByRef x As Long, ByVal caller As Long)
    Debug.Print VarPtr(x) = caller
End Sub
Public Sub HexDumpMain()
Check a(1), VarPtr(a(1))
End Sub
