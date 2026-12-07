Attribute VB_Name = "Module1"
Dim p As PropertyBag
Dim b(0 To 23) As Byte
Public Sub HexDumpMain()
Set p = New PropertyBag
p.WriteProperty "A", 1
b(0) = 147
b(1) = 178
b(2) = 0
b(3) = 0
b(4) = 24
b(5) = 0
b(6) = 0
b(7) = 0
b(8) = 2
b(9) = 0
b(10) = 1
b(11) = 0
b(12) = 97
b(13) = 0
b(14) = 0
b(15) = 0
b(16) = 4
b(17) = 0
b(18) = 0
b(19) = 0
b(20) = 97
b(21) = 0
b(22) = 1
b(23) = 0
On Error Resume Next
p.Contents = b
Debug.Print Err.Number
Debug.Print p.ReadProperty("a")
End Sub
