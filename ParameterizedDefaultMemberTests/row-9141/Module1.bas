Attribute VB_Name = "Module1"
Dim e As CV, x As Variant
Public Sub HexDumpMain()
Set e = New CV
On Error Resume Next
e(1) = 5
Debug.Print CStr(e.Value(0)) & " " & e.Value(1) & " " & e.Value(2)
If Err.Number <> 0 Then Debug.Print "err " & Err.Number
End Sub
