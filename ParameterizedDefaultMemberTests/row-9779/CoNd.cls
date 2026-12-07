VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "CoNd"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private t As ThingN
Private Sub Class_Initialize()
Set t = New ThingN
End Sub
Public Property Get Item(ByVal i As Long) As ThingN
Attribute Item.VB_UserMemId = 0
Debug.Print "Item " & i
Set Item = t
End Property
