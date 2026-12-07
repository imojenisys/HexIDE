Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
On Error Resume Next
Screen.MousePointer = 1E+100
Debug.Print Err.Number & " " & Screen.MousePointer
End Sub
