Attribute VB_Name = "Module1"
Dim c As IFoo
Public Sub HexDumpMain()
On Error Resume Next
Set c = New D1i
c = 5
Debug.Print CStr(Err.Number)
Debug.Print TypeName(c)
End Sub
