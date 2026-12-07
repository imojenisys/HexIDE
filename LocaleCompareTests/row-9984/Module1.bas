Attribute VB_Name = "Module1"
Dim result As Variant
Public Sub HexDumpMain()
On Error Resume Next
Err.Clear
result = InStr(1, "Straße", "ss", 2052)
If Err.Number <> 0 Then
    Debug.Print CStr(-Err.Number)
Else
    Debug.Print CStr(result)
End If
End Sub
