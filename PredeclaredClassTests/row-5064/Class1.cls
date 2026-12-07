VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Class1"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_Exposed = False
Attribute VB_PredeclaredId = True
Option Explicit
Public Value As Long
Private Sub Class_Initialize()
    Debug.Print "Initialize"
End Sub
Private Sub Class_Terminate()
    Debug.Print "Terminate"
End Sub
