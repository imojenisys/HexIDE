Attribute VB_Name = "Module1"
Public k As Collection
Private Sub Fill()
    Set k = New Collection
    k.Add "x", "kx"
    k.Add "y", "ky"
End Sub
Sub Main()
    Dim v As Variant, vk As Variant, o As Object
    On Error GoTo Failed
    Fill
    v = CallByName(k, "Item", VbLet, "a")
    Exit Sub
Failed:
    Debug.Print "err " & Err.Number
End Sub
Public Sub HexDumpMain()
Main
End Sub
