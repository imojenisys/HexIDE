Attribute VB_Name = "Module1"
Dim p As New PropertyBag, q As New PropertyBag
Function HexBytes(ByVal b As Variant) As String
    Dim i As Long, s As String
    For i = LBound(b) To UBound(b)
        s = s & Right$("0" & Hex$(b(i)), 2)
    Next
    HexBytes = s
End Function
Public Sub HexDumpMain()
p.WriteProperty "a" & ChrW(&HD800), 1
Debug.Print HexBytes(p.Contents)
q.Contents = p.Contents
Debug.Print q.ReadProperty("a" & ChrW(&HD800)) = 1
End Sub
