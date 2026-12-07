Attribute VB_Name = "Module1"
Dim p As PropertyBag
Dim b(0 To 2) As Byte
Public Sub HexDumpMain()
Set p = New PropertyBag
p.WriteProperty "A", 1
b(0) = 0
b(1) = 1
b(2) = 2
On Error Resume Next
p.Contents = b
Debug.Print Err.Number
Debug.Print p.ReadProperty("a")
End Sub
