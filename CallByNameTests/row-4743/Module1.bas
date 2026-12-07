Attribute VB_Name = "Module1"
Dim k As New Collection
Public Sub HexDumpMain()
k.Add "a"
On Error Resume Next
Debug.Print CallByName(k, "Count", VbGet)
Debug.Print Err.Number
End Sub
