Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
Debug.Print TypeName(Screen.ActiveForm) & " " & (Screen.ActiveForm Is Nothing)
Debug.Print TypeName(Screen.ActiveControl) & " " & (Screen.ActiveControl Is Nothing)
End Sub
