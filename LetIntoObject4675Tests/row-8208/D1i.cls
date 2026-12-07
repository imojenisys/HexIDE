VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "D1i"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Implements IFoo
Public Property Get Item(i As Long) As Long
Attribute Item.VB_UserMemId = 0
    Item = i
End Property
Public Property Let Item(i As Long, v As Long)
End Property
Private Sub IFoo_M()
End Sub
