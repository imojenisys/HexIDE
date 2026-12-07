Attribute VB_Name = "Module1"
Private Type T
a() As New Collection
End Type
Dim u As T
Public Sub HexDumpMain()
ReDim u.a(1)
u.a(1).Add 7
ReDim Preserve u.a(2)
Debug.Print u.a(1).Count
Debug.Print u.a(2).Count
Erase u.a
On Error Resume Next
Debug.Print LBound(u.a)
Debug.Print Err.Number
End Sub
