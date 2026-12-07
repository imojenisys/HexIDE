Attribute VB_Name = "Module1"
Dim result As Variant
Public Sub HexDumpMain()
On Error Resume Next
result = StrComp("", "a", 3000)
Debug.Print CStr(Err.Number)
If Err.Number = 0 Then
    If IsNull(result) Then
        Debug.Print "Null"
    Else
        Debug.Print CStr(result)
    End If
End If
End Sub
