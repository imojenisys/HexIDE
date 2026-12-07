Attribute VB_Name = "Module1"
Public Made As Long, Fail As Boolean
Dim d As Boolean, o As Class1
Public Sub HexDumpMain()
d = Class1.IsDefault
Set o = New Class1
Debug.Print d
Debug.Print o.IsDefault
Debug.Print Made, Err.Number
Set o = Nothing
End Sub
