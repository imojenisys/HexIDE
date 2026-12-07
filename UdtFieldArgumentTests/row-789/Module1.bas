Attribute VB_Name = "Module1"
Private Type T
v As Variant
End Type
Dim u As T
Public Sub HexDumpMain()
u.v = "abc"
On Error Resume Next
u.v(1) = 9
Debug.Print Err.Number
End Sub
