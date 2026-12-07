Attribute VB_Name = "Module1"
Dim w As Widget, o, c
Public Sub HexDumpMain()
Set w = New Widget
Set o = w
On Error Resume Next
c = w = "abc"
Debug.Print c
End Sub
