Attribute VB_Name = "Module1"
Dim c As Variant, x As Variant
Public Sub HexDumpMain()
Set c = New CoNd
x = "keep"
On Error Resume Next
x = c(1)
Debug.Print TypeName(x) & " " & CStr(x)
Debug.Print "err " & Err.Number
End Sub
