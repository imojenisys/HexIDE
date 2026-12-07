Attribute VB_Name = "Module1"
Dim v As Variant
Public Sub HexDumpMain()
On Error Resume Next
v = Screen.Fonts(40000)
Debug.Print Err.Number & " " & v
End Sub
