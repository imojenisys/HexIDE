Attribute VB_Name = "Module1"
Dim p As New PropertyBag
Public Sub HexDumpMain()
Debug.Print TypeName(p.Contents)
Debug.Print CStr(LBound(p.Contents))
Debug.Print CStr(UBound(p.Contents))
End Sub
