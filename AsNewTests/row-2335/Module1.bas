Attribute VB_Name = "Module1"
Public s(1) As New Collection
Public Sub HexDumpMain()
Module1.s(0).Add 1
Debug.Print Module1.s(0).Count
Set s(0) = Nothing
Debug.Print Module1.s(0).Count
End Sub
