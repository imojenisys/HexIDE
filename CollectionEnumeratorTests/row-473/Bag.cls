VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Bag"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private items As New Collection
Private Sub Class_Initialize()
    items.Add "first"
    items.Add "second"
End Sub
Public Function NewEnum() As IUnknown
Attribute NewEnum.VB_UserMemId = -4
    Set NewEnum = items.[_NewEnum]
End Function
Public Sub AddItem()
    items.Add "third"
End Sub
