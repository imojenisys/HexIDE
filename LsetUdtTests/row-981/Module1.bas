Attribute VB_Name = "Module1"
Type Pointer
s As String
End Type
Type Plain
x As Long
End Type
Dim p As Pointer, n As Plain
Public Sub HexDumpMain()
On Error Resume Next
LSet p = n
Debug.Print Err.Number
End Sub
