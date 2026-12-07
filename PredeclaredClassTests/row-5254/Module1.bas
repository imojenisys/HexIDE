Attribute VB_Name = "Module1"
Public Made As Long, Fail As Boolean
Dim d As Boolean, o As Class1
Public Sub HexDumpMain()
Set o = New Class1
Debug.Print Class1.IsDefault
Debug.Print o.IsDefault
Debug.Print Made, Err.Number
Set o = Nothing
End Sub
