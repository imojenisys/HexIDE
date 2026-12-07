Attribute VB_Name = "Module1"
Dim c As New Box
Public Sub HexDumpMain()
c.x = 5
Debug.Print CStr(CallByName(c, "x", 3))
End Sub
