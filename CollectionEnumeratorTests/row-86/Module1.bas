Attribute VB_Name = "Module1"
Dim c As New Collection, v As Variant
Public Sub HexDumpMain()
Set v = c.[_NewEnum]
Debug.Print CStr(TypeName(c.[_NewEnum]))
End Sub
