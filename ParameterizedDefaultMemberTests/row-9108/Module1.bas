Attribute VB_Name = "Module1"
Dim e As CV, x As Variant
Public Sub HexDumpMain()
Set e = New CV
On Error Resume Next
x = e(1)
Debug.Print CStr(x) & " " & TypeName(x)
If Err.Number <> 0 Then Debug.Print "err " & Err.Number
End Sub
