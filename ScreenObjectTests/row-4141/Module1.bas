Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
On Error Resume Next
Screen.MousePointer = vbHourglass
Debug.Print Err.Number & " " & Screen.MousePointer
End Sub
