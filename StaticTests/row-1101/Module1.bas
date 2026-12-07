Attribute VB_Name = "Module1"
Dim k As Counter, j As Counter
Public Sub HexDumpMain()
Debug.Print "class:"
Set k = New Counter
k.Name = "k"
Set j = New Counter
j.Name = "j"
k.Hold
k.Hold
j.Hold
k.B
k.A
k.Tally
k.Tally
j.Tally
k.Outer
k.Outer
j.Outer
Debug.Print "  Set k = Nothing"
Set k = Nothing
Debug.Print "  Set j = Nothing"
Set j = Nothing
Set k = New Counter
k.Name = "k again"
k.Hold
k.Tally
Set k = Nothing
Debug.Print "end"
End Sub
