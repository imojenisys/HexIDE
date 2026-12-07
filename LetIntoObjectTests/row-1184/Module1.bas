Attribute VB_Name = "Module1"
Dim o As Object
Private Function GetO() As Object
Set GetO = New Dc
GetO = 27
End Function
Public Sub HexDumpMain()
Set o = GetO()
Debug.Print TypeName(o)
End Sub
