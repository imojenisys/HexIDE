Attribute VB_Name = "Module1"
Dim c As New Box
Dim k As New Collection
Public Sub HexDumpMain()
CallByName c, "O", VbSet, k
Debug.Print c.O Is k
End Sub
