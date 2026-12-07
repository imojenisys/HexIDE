Attribute VB_Name = "Module1"
Dim d() As String, o, c
Public Sub HexDumpMain()
Set o = Nothing
On Error Resume Next
c = Join(d, o)
Debug.Print Err.Number
Debug.Print "[" & c & "]"
End Sub
