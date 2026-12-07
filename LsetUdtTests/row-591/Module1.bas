Attribute VB_Name = "Module1"
Type Inner
a As Integer
b As Long
End Type
Type InLB
L As Long
B As Byte
End Type
Type InIB
N As Integer
B As Byte
End Type
Type T
a As Byte
b As Double
End Type
Type Bytes
b(0 To 15) As Byte
End Type
Dim s As T, d As Bytes
Public Sub HexDumpMain()
For i = 0 To 15
d.b(i) = 238
Next
s.a = 7
s.b = 1.5
LSet d = s
For i = 0 To 15
Debug.Print d.b(i)
Next
End Sub
