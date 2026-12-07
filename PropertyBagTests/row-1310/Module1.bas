Attribute VB_Name = "Module1"
Dim p As PropertyBag, q As PropertyBag
Function HexBytes(ByVal b As Variant) As String
    Dim i As Long, s As String
    For i = LBound(b) To UBound(b)
        s = s & Right$("0" & Hex$(b(i)), 2)
    Next
    HexBytes = s
End Function
Public Sub HexDumpMain()
Set p = New PropertyBag
Set q = New PropertyBag
p.WriteProperty "A", 1
p.WriteProperty "B", "x"
Debug.Print HexBytes(p.Contents)
q.Contents = p.Contents
Debug.Print HexBytes(q.Contents)
Debug.Print q.ReadProperty("a")
End Sub
