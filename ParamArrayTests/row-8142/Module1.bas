Attribute VB_Name = "Module1"
Dim o As Ob
Private Sub R(ParamArray a() As Variant)
    a = Array(7)
    Debug.Print "reassigned"
End Sub
Public Sub HexDumpMain()
Set o = New Ob
o.Id = "1"
R o
Debug.Print "back"
Set o = Nothing
Debug.Print "done"
End Sub
