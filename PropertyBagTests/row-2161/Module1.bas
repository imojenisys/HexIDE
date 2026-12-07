Attribute VB_Name = "Module1"
Dim p As New PropertyBag, v As Variant
Public Sub HexDumpMain()
On Error Resume Next
p.WriteProperty Null, 1
Debug.Print Err.Number
End Sub
