Attribute VB_Name = "Module1"
Dim p As New PropertyBag, q As New PropertyBag, f As Object, g As Object, v As Variant
Function HexBytes(ByVal b As Variant) As String
    Dim i As Long, s As String
    For i = LBound(b) To UBound(b)
        s = s & Right$("0" & Hex$(b(i)), 2)
    Next
    HexBytes = s
End Function
Public Sub HexDumpMain()
Set f = New StdFont
f.Name = "Tahoma"
f.Size = 10.5
f.Bold = True
f.Italic = True
v = f.Name
p.WriteProperty "F", f
Debug.Print HexBytes(p.Contents)
Debug.Print HexBytes(p.Contents)
q.Contents = p.Contents
Debug.Print HexBytes(q.Contents)
Set g = q.ReadProperty("F")
Debug.Print g Is f
Debug.Print TypeName(g)
Debug.Print g.Name
Debug.Print g.Size
Debug.Print g.Weight
Debug.Print g.Charset
Debug.Print g.Bold
Debug.Print g.Italic
Debug.Print g.Underline
Debug.Print g.Strikethrough
v = q.ReadProperty("F")
Debug.Print TypeName(v)
Debug.Print v
End Sub
