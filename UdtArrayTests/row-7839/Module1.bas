Attribute VB_Name = "Module1"
Type Holder
    s() As String
    b() As Byte
    n As Long
End Type
Dim u As Holder, v, longs(1) As Long
Public Sub HexDumpMain()
v = Split("p q")
u.s = v
v(0) = "changed"
Debug.Print u.s(0)
Debug.Print u.s(1)
v = "ab"
u.b = v
Debug.Print LBound(u.b)
Debug.Print UBound(u.b)
Debug.Print u.b(0)
Debug.Print u.b(1)
Debug.Print u.b(2)
Debug.Print u.b(3)
On Error Resume Next
v = Empty
u.s = v
Debug.Print Err.Number
Err.Clear
v = longs
u.s = v
Debug.Print Err.Number
Err.Clear
v = "ab"
u.s = v
Debug.Print Err.Number
Err.Clear
Set v = Nothing
u.s = v
Debug.Print Err.Number
Debug.Print u.s(0)
Err.Clear
v = Empty
u.b = v
Debug.Print Err.Number
Err.Clear
v = Split("p q")
u.b = v
Debug.Print Err.Number
Err.Clear
v = longs
u.b = v
Debug.Print Err.Number
Err.Clear
Set v = Nothing
u.b = v
Debug.Print Err.Number
Debug.Print u.b(0)
End Sub
