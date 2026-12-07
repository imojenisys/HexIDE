Attribute VB_Name = "Module1"
Dim c As Variant, x As Variant
Public Sub HexDumpMain()
Set c = New CoF
x = "keep"
On Error Resume Next
c(1) = 5
Debug.Print "err " & Err.Number
Debug.Print "stored " & c.State
End Sub
