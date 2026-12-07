Attribute VB_Name = "Module1"
Dim p As PropertyBag
Public Sub HexDumpMain()
Set p = New PropertyBag
p.WriteProperty "A", CCur(3.25)
Debug.Print TypeName(p.ReadProperty("a"))
Debug.Print CStr(p.ReadProperty("A"))
End Sub
