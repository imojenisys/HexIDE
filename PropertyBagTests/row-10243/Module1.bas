Attribute VB_Name = "Module1"
Dim p As New PropertyBag, q As New PropertyBag, r As New PropertyBag, f As Object, g As Object, v As Variant
Function HexBytes(ByVal b As Variant) As String
    Dim i As Long, s As String
    For i = LBound(b) To UBound(b)
        s = s & Right$("0" & Hex$(b(i)), 2)
    Next
    HexBytes = s
End Function
Public Sub HexDumpMain()
Set f = New StdFont
f.Size = 10
p.WriteProperty "F", f
q.Contents = p.Contents
Set g = q.ReadProperty("F")
v = g.Name
r.WriteProperty "F", g
Debug.Print HexBytes(r.Contents)
End Sub
