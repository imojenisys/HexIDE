Attribute VB_Name = "Module1"
Type T
c As New Class1
i As Integer
End Type
Dim u As T
Public Sub HexDumpMain()
Debug.Print Len(u)
Debug.Print TypeName(Len(u))
End Sub
