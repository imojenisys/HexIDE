Attribute VB_Name = "Module1"
Dim o As Object, v As Variant
Public Sub HexDumpMain()
Set o = New PropertyBag
On Error Resume Next
o.WriteProperty "a", 1, 1, 1
Debug.Print Err.Number
End Sub
