Attribute VB_Name = "Module1"
Type T
c(1) As Class1
End Type
Dim u As T
Public Sub HexDumpMain()
Debug.Print Len(u)
Debug.Print TypeName(Len(u))
End Sub
