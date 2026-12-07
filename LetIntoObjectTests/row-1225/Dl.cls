VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Dl"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private m As Long
Public Property Get Value() As Long
Attribute Value.VB_UserMemId = 0
    Value = m
End Property
Public Property Let Value(ByVal x As Long)
    m = x
End Property
