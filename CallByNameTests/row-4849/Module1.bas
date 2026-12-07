Attribute VB_Name = "Module1"
Dim c As New Box
Dim k As New Collection
Dim got As Object
Public Sub HexDumpMain()
CallByName c, "O", VbSet, k
Set got = CallByName(c, "O", VbGet)
Debug.Print got Is k
End Sub
