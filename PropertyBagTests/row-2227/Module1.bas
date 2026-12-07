Attribute VB_Name = "Module1"
Dim p As New PropertyBag, v As Variant
Public Sub HexDumpMain()
On Error Resume Next
v = p.ReadProperty(Empty)
Debug.Print Err.Number
End Sub
