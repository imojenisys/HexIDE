Attribute VB_Name = "Module1"
Enum E
EA
EB
End Enum
Type InLB
l As Long
b As Byte
End Type
Type InFixed
s As String * 3
End Type
Type InLarge
v(1049) As Variant
End Type
Type T
a As Byte
b As Long
c As Byte
End Type
Dim u As T
Public Sub HexDumpMain()
Debug.Print Len(u)
Debug.Print TypeName(Len(u))
End Sub
