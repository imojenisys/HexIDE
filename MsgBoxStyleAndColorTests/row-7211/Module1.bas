Attribute VB_Name = "Module1"
Dim k As Answer
Dim c
Public Sub HexDumpMain()
Set k = New Answer
k.Value = 7
c = CInt(k)
Debug.Print c
End Sub
