VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "K1"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public Function Items() As Variant
    Items = Array("p", "q", "r")
End Function
Public Function Typed() As Integer()
    Dim a(2) As Integer
    a(0) = 7: a(1) = 8: a(2) = 9
    Typed = a
End Function
Public Function Bag() As Collection
    Dim c As New Collection
    c.Add "first": c.Add "second"
    Set Bag = c
End Function
