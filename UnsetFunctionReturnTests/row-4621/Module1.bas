Attribute VB_Name = "Module1"
Public Function Blank() As stdole.OLE_COLOR
End Function
Public Sub HexDumpMain()
Debug.Print TypeName(Blank())
Debug.Print VarType(Blank())
Debug.Print Blank()
End Sub
