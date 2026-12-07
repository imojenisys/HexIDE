Attribute VB_Name = "Module1"
Type T
s As String
End Type
Dim a(0 To 3) As T, v
Public Sub HexDumpMain()
For Each v In a
Next
End Sub
