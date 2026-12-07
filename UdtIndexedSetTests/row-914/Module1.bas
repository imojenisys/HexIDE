Attribute VB_Name = "Module1"
Private Type T
    w As Variant
End Type
Dim u As T
Public Sub HexDumpMain()
On Error Resume Next
Set u.w(1) = New Collection
Debug.Print Err.Number
End Sub
