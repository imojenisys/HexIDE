Attribute VB_Name = "Module1"
Dim p As PropertyBag, c As Collection, v As Variant, b(0 To 2) As Byte
Public Sub HexDumpMain()
Set p = New PropertyBag
Set c = New Collection
p.WriteProperty "keep", 9
On Error Resume Next
p.WriteProperty "arr", Array(1, 2)
Debug.Print Err.Number
Err.Clear
Debug.Print p.ReadProperty("keep")
End Sub
