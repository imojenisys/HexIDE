Attribute VB_Name = "Module1"
Type Pointer
v As Variant
End Type
Type Plain
x As Long
End Type
Dim p As Pointer, n As Plain
Public Sub HexDumpMain()
On Error Resume Next
LSet n = p
Debug.Print Err.Number
End Sub
