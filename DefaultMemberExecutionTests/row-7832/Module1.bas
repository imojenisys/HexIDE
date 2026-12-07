Attribute VB_Name = "Module1"
Dim w As Widget, o, c
Public Sub HexDumpMain()
Set w = New Widget
Set o = w
On Error Resume Next
c = Format(o, "0.0")
Debug.Print Err.Number
Debug.Print IsEmpty(c)
End Sub
