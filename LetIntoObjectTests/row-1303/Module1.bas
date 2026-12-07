Attribute VB_Name = "Module1"
Dim d As Dc
Private Function GetD() As Dc
Set GetD = New Dc
GetD = 21
End Function
Public Sub HexDumpMain()
Set d = GetD()
Debug.Print TypeName(d)
End Sub
