Attribute VB_Name = "Module1"
Dim s As Screen
Public Sub HexDumpMain()
Set s = Screen
Debug.Print TypeName(s) & " " & s.Width
End Sub
