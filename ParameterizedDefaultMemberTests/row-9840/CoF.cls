VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "CoF"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private t As Thing
Private Sub Class_Initialize()
Set t = New Thing
End Sub
Public Function Item(ByVal i As Long) As Thing
Attribute Item.VB_UserMemId = 0
Debug.Print "Item " & i
Set Item = t
End Function
Public Property Get State()
State = t.Stored
End Property
