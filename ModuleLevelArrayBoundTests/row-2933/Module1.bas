Attribute VB_Name = "Module1"
Dim d(Abs(Int(-2.5)) + Len("ab")) As Long
Public Sub HexDumpMain()
Debug.Print UBound(d)
End Sub
