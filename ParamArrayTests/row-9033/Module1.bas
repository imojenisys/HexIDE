Attribute VB_Name = "Module1"
Private Sub TakesArray(x() As Variant)
End Sub
Private Sub TakesVariant(v As Variant)
End Sub
Private Sub R(ParamArray a() As Variant)
    Erase a
End Sub
Public Sub HexDumpMain()
R 1
End Sub
