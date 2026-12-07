VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "ThingA"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public Property Get Item(ByVal k)
Attribute Item.VB_UserMemId = 0
Debug.Print "ThingA.Get"
Item = 3
End Property
Public Property Let Item(ByVal k, ByVal v)
Debug.Print "ThingA.Let"
End Property
