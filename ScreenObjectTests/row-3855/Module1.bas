Attribute VB_Name = "Module1"
Dim s As Object, v As Variant
Public Sub HexDumpMain()
On Error Resume Next
Set s = Screen
s.Height = 100
Debug.Print Err.Number & " " & Err.Description
End Sub
