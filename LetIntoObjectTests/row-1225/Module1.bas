Attribute VB_Name = "Module1"
Dim og As Object
Public Sub HexDumpMain()
Set og = New Dg
On Error Resume Next
og = 25
Debug.Print CStr(Err.Number)
End Sub
