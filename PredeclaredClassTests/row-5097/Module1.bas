Attribute VB_Name = "Module1"
Dim c As Class1
Public Sub HexDumpMain()
Debug.Print "before"
Class1.Value = 5
Set c = New Class1
c.Value = 7
Debug.Print Class1.Value
Debug.Print c.Value
Set c = Nothing
Debug.Print "end"
End Sub
