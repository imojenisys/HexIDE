Attribute VB_Name = "Module1"
Dim p As New PropertyBag, integers(1 To 2) As Integer, matrix(1 To 2, 1 To 2) As Byte
Public Sub HexDumpMain()
p.WriteProperty "s", "hi"
On Error Resume Next
p.Contents = Array(1, 2)
Debug.Print Err.Number
Debug.Print p.ReadProperty("s")
End Sub
