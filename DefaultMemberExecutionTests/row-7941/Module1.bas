Attribute VB_Name = "Module1"
Dim w As Widget, o, c
Dim ob As Object
Public Sub HexDumpMain()
Set w = New Widget
Set o = w
Set ob = w
On Error Resume Next
c = ob = "42.0"
Debug.Print c
Debug.Print Err.Number
End Sub
