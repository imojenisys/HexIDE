Attribute VB_Name = "Module1"
Dim p As PropertyBag, q As PropertyBag, b(0 To 2) As Byte
Function HexBytes(ByVal b As Variant) As String
    Dim i As Long, s As String
    For i = LBound(b) To UBound(b)
        s = s & Right$("0" & Hex$(b(i)), 2)
    Next
    HexBytes = s
End Function
Public Sub HexDumpMain()
b(0) = 1
b(1) = 2
b(2) = 255
Set p = New PropertyBag
Set q = New PropertyBag
p.WriteProperty "DT", #1/2/2003 4:05:06 AM#
Debug.Print HexBytes(p.Contents)
q.Contents = p.Contents
Debug.Print HexBytes(q.Contents)
Debug.Print TypeName(q.ReadProperty("dt")) = TypeName(p.ReadProperty("dt"))
End Sub
