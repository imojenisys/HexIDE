Attribute VB_Name = "Module1"
Dim c As Collection
Public Sub HexDumpMain()
Set c = New Collection
c.Add 1, "あ"
Debug.Print c("ｱ")
End Sub
