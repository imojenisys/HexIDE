Attribute VB_Name = "Module1"
Dim p As New PropertyBag, q As New PropertyBag, r As New PropertyBag, f As Object, v As Variant
Function HexBytes(ByVal b As Variant) As String
    Dim i As Long, s As String
    For i = LBound(b) To UBound(b)
        s = s & Right$("0" & Hex$(b(i)), 2)
    Next
    HexBytes = s
End Function
Public Sub HexDumpMain()
Set f = New StdFont
p.WriteProperty "F", f
q.WriteProperty "F", f
Debug.Print HexBytes(p.Contents)
Debug.Print HexBytes(q.Contents)
v = f.Name
r.WriteProperty "F", f
Debug.Print HexBytes(r.Contents)
Debug.Print HexBytes(p.Contents)
End Sub
