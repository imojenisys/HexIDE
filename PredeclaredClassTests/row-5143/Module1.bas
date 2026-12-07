Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
Debug.Print "before"
Class1.Value = 5
Set Class1 = Nothing
Debug.Print Class1 Is Nothing
Debug.Print Class1.Value
Debug.Print "end"
End Sub
