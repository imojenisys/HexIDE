Attribute VB_Name = "Module1"
Dim c As LetOnly, x As Variant
Public Sub HexDumpMain()
Set c = New LetOnly
x = "keep"
On Error Resume Next
c(1) = 5
Debug.Print "err " & Err.Number
End Sub
