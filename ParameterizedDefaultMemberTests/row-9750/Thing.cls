VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Thing"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private v As Variant
Private Sub Class_Initialize()
v = 4
End Sub
Public Property Get Value()
Attribute Value.VB_UserMemId = 0
Debug.Print "Thing.Get"
Value = v
End Property
Public Property Let Value(ByVal n)
Debug.Print "Thing.Let " & n
v = n
End Property
Public Property Get Stored()
Stored = v
End Property
