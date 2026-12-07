Attribute VB_Name = "Module1"
Dim p As PropertyBag, c As Collection, v As Variant
Public Sub HexDumpMain()
Set p = New PropertyBag
Set c = New Collection
On Error Resume Next
p.WriteProperty "arr", Array(1, 2)
Debug.Print Err.Description
End Sub
