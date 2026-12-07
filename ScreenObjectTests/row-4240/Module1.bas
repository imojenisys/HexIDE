Attribute VB_Name = "Module1"
Dim v As Variant
Public Sub HexDumpMain()
On Error Resume Next
v = Screen.ActiveForm.Caption
Debug.Print CStr(Err.Number)
End Sub
