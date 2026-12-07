Attribute VB_Name = "Module1"
Public Made As Long, Fail As Boolean
Dim d As Boolean, o As Class1
Public Sub HexDumpMain()
d = Class1.IsDefault
Debug.Print d
Debug.Print Made, Err.Number
End Sub
