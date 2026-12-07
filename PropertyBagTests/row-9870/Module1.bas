Attribute VB_Name = "Module1"
Dim p As PropertyBag
Public Sub HexDumpMain()
Set p = New PropertyBag
p.WriteProperty "A", CSng(2.5)
Debug.Print TypeName(p.ReadProperty("a"))
Debug.Print CStr(p.ReadProperty("A"))
End Sub
