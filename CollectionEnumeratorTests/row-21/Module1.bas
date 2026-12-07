Attribute VB_Name = "Module1"
Dim c As New Collection, v As Variant
Public Sub HexDumpMain()
On Error Resume Next
v = c.[_NewEnum]
Debug.Print Err.Number
End Sub
