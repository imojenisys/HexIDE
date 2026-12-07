Attribute VB_Name = "Module1"
Dim k As Counter
Public Sub HexDumpMain()
Set k = New Counter
Debug.Print "after New " & k.Count
Set k = Nothing
Debug.Print "after Set Nothing"
End Sub
