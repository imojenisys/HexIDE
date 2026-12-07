Attribute VB_Name = "Module1"
Dim a(4) As Double, matrix(1, 1) As Double
Dim neg(2) As Double, zeros(2) As Double, mixed(2) As Double, z() As Double
Public Sub HexDumpMain()
a(0) = -10000
a(1) = 3000
a(2) = 4200
a(3) = 6800
a(4) = 1000
neg(0) = -100
neg(1) = -200
neg(2) = -300
mixed(0) = 100
mixed(1) = 200
On Error Resume Next
x = MIRR(matrix, 0.1, 0.12)
Debug.Print Err.Number
End Sub
