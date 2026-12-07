VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Box"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public x As Integer
Private pv As Variant
Private ov As Object
Public Property Get P() As Variant
    P = pv
End Property
Public Property Let P(ByVal v As Variant)
    pv = v
End Property
Public Property Get O() As Object
    Set O = ov
End Property
Public Property Set O(ByVal v As Object)
    Set ov = v
End Property
Public Property Get Item(ByVal i As Integer) As String
    Item = "item " & i
End Property
Public Function F(ByVal a As Integer, ByVal b As Integer) As Long
    F = a + b
End Function
Public Function G(Optional ByVal a As Variant, Optional ByVal b As Integer = 7) As String
    G = IsMissing(a) & "," & b
End Function
Public Function H(ParamArray rest() As Variant) As String
    H = "count " & (UBound(rest) + 1)
End Function
Public Sub S(ByVal a As Variant)
    Debug.Print a
End Sub
Public Sub Twice(ByRef n As Integer)
    n = n * 2
End Sub
