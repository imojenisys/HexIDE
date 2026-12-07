Attribute VB_Name = "Module1"
Dim p As PropertyBag, v As Variant
Public Sub HexDumpMain()
Set p = New PropertyBag
On Error Resume Next
v = p.ReadProperty("X")
Debug.Print Err.Description
Err.Clear
p.WriteProperty "a", Array(1)
Debug.Print Err.Description
End Sub
