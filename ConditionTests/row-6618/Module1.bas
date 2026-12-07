Attribute VB_Name = "Module1"

Dim a, b
Public Sub HexDumpMain()
If Null Then a = "T" Else a = "E"
If Null Then
    b = "T"
Else
    b = "E"
End If
Debug.Print a & b
End Sub
