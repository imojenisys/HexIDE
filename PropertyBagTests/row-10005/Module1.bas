Attribute VB_Name = "Module1"
Dim p As New PropertyBag, q As New PropertyBag
Dim b(0 To 27) As Byte
Function HexBytes(ByVal b As Variant) As String
    Dim i As Long, s As String
    For i = LBound(b) To UBound(b)
        s = s & Right$("0" & Hex$(b(i)), 2)
    Next
    HexBytes = s
End Function
Public Sub HexDumpMain()
p.WriteProperty "a", CVErr(5)
Debug.Print HexBytes(p.Contents)
b(0) = 147
b(1) = 178
b(2) = 0
b(3) = 0
b(4) = 28
b(5) = 0
b(6) = 0
b(7) = 0
b(8) = 10
b(9) = 0
b(10) = 1
b(11) = 0
b(12) = 97
b(13) = 0
b(14) = 0
b(15) = 0
b(16) = 0
b(17) = 0
b(18) = 0
b(19) = 0
b(20) = 97
b(21) = 0
b(22) = 5
b(23) = 0
b(24) = 10
b(25) = 128
b(26) = 0
b(27) = 0
q.Contents = b
Debug.Print TypeName(q.ReadProperty("a"))
Debug.Print CStr(q.ReadProperty("a"))
End Sub
