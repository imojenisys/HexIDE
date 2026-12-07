Attribute VB_Name = "Module1"
Dim e As CN, x As Variant
Public Sub HexDumpMain()
Set e = New CN
On Error Resume Next
e(1) = 5
If Err.Number <> 0 Then Debug.Print "err " & Err.Number
End Sub
