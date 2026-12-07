Attribute VB_Name = "Module1"
Dim c As New Box
Public Sub HexDumpMain()
Debug.Print CStr(CallByName(c, "H", VbMethod, 1, 2, 3))
End Sub
