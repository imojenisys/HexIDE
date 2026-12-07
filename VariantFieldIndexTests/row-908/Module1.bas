Attribute VB_Name = "Module1"
Dim k As Class1
Dim o As Object
Dim v As Variant
Public Sub HexDumpMain()
Set k = New Class1
Set o = k
k.V = Array(10, 20, 30)
On Error Resume Next
v = o.V(2)
Debug.Print v & " err " & Err.Number
End Sub
