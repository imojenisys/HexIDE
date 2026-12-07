Attribute VB_Name = "Module1"
Dim vi As Integer, vl As Long, vd As Double, vc As Currency, vdt As Date, vb As Byte, vbo As Boolean, vs As String
Dim vsng As Single, vv As Variant
Public Sub HexDumpMain()
vs = "abcd"
vv = 12345
Debug.Print CStr(LenB(vi)) & " " & CStr(LenB(vl)) & " " & CStr(LenB(vd)) & " " & CStr(LenB(vc)) & " " & CStr(LenB(vdt)) & " " & CStr(LenB(vb)) & " " & CStr(LenB(vbo)) & " " & CStr(LenB(vs))
Debug.Print CStr(LenB(vsng)) & " " & CStr(LenB(vv)) & " " & CStr(Len(vv))
End Sub
