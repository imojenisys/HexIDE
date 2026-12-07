Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
Debug.Print TypeName(Screen.FontCount) & " " & Screen.FontCount
Debug.Print TypeName(Screen.Fonts(0)) & " " & Screen.Fonts(0)
Debug.Print Screen.Fonts(Screen.FontCount - 1)
End Sub
