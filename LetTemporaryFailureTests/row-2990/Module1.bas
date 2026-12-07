Attribute VB_Name = "Module1"

Dim v As Variant
Function MakeC() As Collection
    Set MakeC = New Collection
End Function
Function MakeV() As Variant
    Set MakeV = New Collection
End Function
Function MakeK() As Class1
    Set MakeK = New Class1
End Function
Public Sub HexDumpMain()
v = "-"
On Error Resume Next
v = 5
v = New Collection
Debug.Print TypeName(v)
Debug.Print Err.Number
End Sub
