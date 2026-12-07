Attribute VB_Name = "Module1"
Type T
l As Long
End Type
Dim arr(2) As T
Public Sub HexDumpMain()
Debug.Print Len(arr(1))
Debug.Print TypeName(Len(arr(1)))
End Sub
