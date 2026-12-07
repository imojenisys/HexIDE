Attribute VB_Name = "Module1"
Dim b As Byte, s As String, v As Variant
Public Sub HexDumpMain()
b = 5
s = "12345"
Debug.Print Len(b)
Debug.Print Len(s)
Debug.Print Len(v)
v = 5
Debug.Print Len(v)
v = 12345
Debug.Print Len(v)
End Sub
