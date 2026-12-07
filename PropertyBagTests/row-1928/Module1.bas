Attribute VB_Name = "Module1"
Dim p As New PropertyBag, q As New PropertyBag, b(1 To 24) As Byte, v As Variant, i As Integer
Public Sub HexDumpMain()
p.WriteProperty "a", 1
v = p.Contents
For i = 1 To 24
    b(i) = v(i - 1)
Next
v = b
q.Contents = b
Debug.Print q.ReadProperty("a")
End Sub
