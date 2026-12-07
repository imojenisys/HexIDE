Attribute VB_Name = "Module1"
Private Type T
a() As New Collection
End Type
Dim u As T
Public Sub HexDumpMain()
ReDim u.a(1)
Debug.Print u.a(0) Is Nothing
u.a(0).Add 7
Debug.Print u.a(0).Count
Debug.Print TypeName(u.a(0))
Debug.Print u.a(1).Count
Set u.a(0) = Nothing
Debug.Print u.a(0) Is Nothing
Debug.Print u.a(0).Count
End Sub
