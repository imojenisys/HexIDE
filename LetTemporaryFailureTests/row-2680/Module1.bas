Attribute VB_Name = "Module1"

Dim v As Variant
Dim arr(1) As Variant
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
arr(0) = "-"
On Error Resume Next
arr(0) = New Collection
Debug.Print TypeName(arr(0))
Debug.Print Err.Number
End Sub
