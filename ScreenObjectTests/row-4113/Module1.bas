Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
On Error Resume Next
Screen.MousePointer = 32768
Debug.Print Err.Number & " " & Screen.MousePointer
End Sub
