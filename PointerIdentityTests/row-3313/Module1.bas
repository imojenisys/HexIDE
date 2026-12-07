Attribute VB_Name = "Module1"
Dim a(1) As Variant
Public Sub HexDumpMain()
Debug.Print VarPtr(a(1)) - VarPtr(a(0)) = 16
End Sub
