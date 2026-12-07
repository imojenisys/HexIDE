Attribute VB_Name = "Module1"
Dim c As New Collection, v As Variant
Public Sub HexDumpMain()
Set v = c.[_NewEnum]
On Error Resume Next
v.Foo
Debug.Print Err.Number
End Sub
