Attribute VB_Name = "Module1"
Dim b As New Bag, held As Bag, item As Variant
Public Sub HexDumpMain()
Set held = b
For Each item In held
    Debug.Print item
    If item = "first" Then b.AddItem
Next
End Sub
