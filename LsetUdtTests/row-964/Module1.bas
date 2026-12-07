Attribute VB_Name = "Module1"
Type Bytes
    b(0 To 7) As Byte
End Type
Type T
    a As Integer
    b As Long
End Type
Dim source As Bytes, target As T, back As Bytes
Public Sub HexDumpMain()
For i = 0 To 7
    source.b(i) = i + 1
Next
LSet target = source
LSet back = target
For i = 0 To 7
    Debug.Print back.b(i)
Next
End Sub
