Attribute VB_Name = "Module1"
Dim p As New PropertyBag
Public Sub HexDumpMain()
p.WriteProperty "5", 9
Debug.Print p.ReadProperty(5)
End Sub
