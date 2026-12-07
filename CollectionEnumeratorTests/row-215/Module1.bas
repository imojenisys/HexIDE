Attribute VB_Name = "Module1"
Dim c As New Collection, held As Object
Public Sub HexDumpMain()
On Error Resume Next
Set held = c.[_NewEnum]
Debug.Print Err.Number
End Sub
