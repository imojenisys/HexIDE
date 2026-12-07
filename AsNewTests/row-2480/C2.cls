VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "C2"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private Sub Class_Initialize()
    Debug.Print "  C2 init raises"
    Err.Raise 5
End Sub
Public Sub Go()
    Debug.Print "  C2 go"
End Sub
