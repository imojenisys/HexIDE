Attribute VB_Name = "Module1"
Enum E
M = VbCompareMethod.vbDatabaseCompare
End Enum
Public Sub HexDumpMain()
Debug.Print E.M
Debug.Print TypeName(E.M)
End Sub
