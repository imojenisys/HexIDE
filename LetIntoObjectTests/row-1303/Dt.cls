VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Dt"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private m As Variant
Public Property Get Value() As Variant
Attribute Value.VB_UserMemId = 0
    Value = m
End Property
Public Property Let Value(ByVal x As Variant)
    Debug.Print "Let " & x
    m = x
End Property
Private Sub Class_Terminate()
Debug.Print "Terminate"
End Sub
