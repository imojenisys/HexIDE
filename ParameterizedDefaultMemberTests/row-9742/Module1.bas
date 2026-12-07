Attribute VB_Name = "Module1"
Dim c As Object, x As Variant
Public Sub HexDumpMain()
Set c = New LetOnly
x = "keep"
On Error Resume Next
x = c(1)
Debug.Print "err " & Err.Number
End Sub
