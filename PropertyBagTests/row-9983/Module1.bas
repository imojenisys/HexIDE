Attribute VB_Name = "Module1"
Dim p As PropertyBag, g As Object
Dim b(0 To 55) As Byte
Public Sub HexDumpMain()
Set p = New PropertyBag
b(0) = 147
b(1) = 178
b(2) = 0
b(3) = 0
b(4) = 56
b(5) = 0
b(6) = 0
b(7) = 0
b(8) = 9
b(9) = 0
b(10) = 4
b(11) = 0
b(12) = 117
b(13) = 243
b(14) = 13
b(15) = 188
b(16) = 0
b(17) = 0
b(18) = 0
b(19) = 0
b(20) = 102
b(21) = 0
b(22) = 111
b(23) = 0
b(24) = 110
b(25) = 0
b(26) = 116
b(27) = 0
b(28) = 3
b(29) = 82
b(30) = 227
b(31) = 11
b(32) = 145
b(33) = 143
b(34) = 206
b(35) = 17
b(36) = 157
b(37) = 227
b(38) = 0
b(39) = 170
b(40) = 0
b(41) = 75
b(42) = 184
b(43) = 81
b(44) = 1
b(45) = 1
b(46) = 0
b(47) = 0
b(48) = 0
b(49) = 0
b(50) = 128
b(51) = 56
b(52) = 1
b(53) = 0
b(54) = 0
b(55) = 0
p.Contents = b
Set g = p.ReadProperty("font")
Debug.Print g.Name
Debug.Print g.Size
End Sub
