Attribute VB_Name = "Module1"
Private Type T
a() As New Collection
End Type
Dim u As T, w As T
Public Sub HexDumpMain()
ReDim u.a(1)
u.a(0).Add 7
w = u
Debug.Print w.a(0) Is u.a(0)
u.a(0).Add 1
Debug.Print w.a(0).Count
End Sub
