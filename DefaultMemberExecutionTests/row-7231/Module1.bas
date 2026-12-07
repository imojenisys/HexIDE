Attribute VB_Name = "Module1"
Dim w As Widget, o, c
Public Sub HexDumpMain()
Set w = New Widget
Set o = w
c = Len(o)
Debug.Print CStr(c)
End Sub
