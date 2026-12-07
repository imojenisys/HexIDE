Attribute VB_Name = "Module1"
Dim e As Variant, x As Variant
Public Sub HexDumpMain()
Set e = New CVE
On Error Resume Next
x = e(1)
If Err.Number <> 0 Then Debug.Print "err " & Err.Number
End Sub
