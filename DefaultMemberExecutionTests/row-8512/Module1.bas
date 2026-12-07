Attribute VB_Name = "Module1"
Dim w As Widget, o, c
Dim m(1 To 3, 5 To 9)
Public Sub HexDumpMain()
Set w = New Widget
Set o = w
c = UBound(m, w)
Debug.Print CStr(c)
End Sub
