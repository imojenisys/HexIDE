Attribute VB_Name = "Module1"
Dim p As PropertyBag, b(0 To 2) As Byte, v As Variant
Public Sub HexDumpMain()
Set p = New PropertyBag
b(0) = 1
b(1) = 2
b(2) = 255
p.WriteProperty "Bytes", b
v = p.ReadProperty("bytes")
Debug.Print TypeName(v)
Debug.Print CStr(LBound(v))
Debug.Print CStr(UBound(v))
Debug.Print v(0)
Debug.Print v(1)
Debug.Print v(2)
End Sub
