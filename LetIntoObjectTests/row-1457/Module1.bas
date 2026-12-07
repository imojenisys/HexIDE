Attribute VB_Name = "Module1"
Dim f As Df
Public Sub HexDumpMain()
Set f = New Df
f = 15
Debug.Print TypeName(f) & ":" & f.Value
End Sub
