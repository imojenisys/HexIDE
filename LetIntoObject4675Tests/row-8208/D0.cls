VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "D0"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public Property Get Value() As Long
Attribute Value.VB_UserMemId = 0
    Value = 0
End Property
Public Property Let Value(v As Long)
    Debug.Print CStr(v)
End Property
