VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "K1"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public Function Bag() As Collection
    Dim c As New Collection
    c.Add "first": c.Add "second"
    Set Bag = c
End Function
Public Property Get Prop() As Variant
    Prop = Array("u", "v")
End Property
Public Function Echo(ByVal t As String) As Variant
    Echo = Split(t)
End Function
