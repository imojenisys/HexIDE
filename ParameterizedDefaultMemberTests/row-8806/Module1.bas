Attribute VB_Name = "Module1"
Dim e As Variant, x As Variant
Public Sub HexDumpMain()
Set e = New CVT
On Error Resume Next
e(1) = 5
If Err.Number <> 0 Then Debug.Print "err " & Err.Number
End Sub
