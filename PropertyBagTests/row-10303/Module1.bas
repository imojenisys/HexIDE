Attribute VB_Name = "Module1"
Dim p As PropertyBag, v As Object
Public Sub HexDumpMain()
Set p = New PropertyBag
Debug.Print TypeName(p)
p.WriteProperty "nul", Null
p.WriteProperty "none", Nothing
p.WriteProperty "dt", #1/2/2003 4:05:06 AM#
Debug.Print IsNull(p.ReadProperty("nul"))
Set v = p.ReadProperty("none")
Debug.Print v Is Nothing
Debug.Print TypeName(p.ReadProperty("dt"))
Debug.Print p.ReadProperty("dt") = #1/2/2003 4:05:06 AM#
End Sub
