Attribute VB_Name = "Module1"
Dim o As Object, v As Variant
Public Sub HexDumpMain()
Set o = New PropertyBag
On Error Resume Next
v = o.ReadProperty("a", 1, 2)
Debug.Print Err.Number
End Sub
