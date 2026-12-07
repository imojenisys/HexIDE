VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Class1"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_Exposed = False
Attribute VB_PredeclaredId = True
Public IsDefault As Boolean
Public Tag As Long
Private Sub Class_Initialize()
    Made = Made + 1
    If Made <= 3 Then
        IsDefault = (Me Is Class1)
        Debug.Print IsDefault
        If Fail Then Err.Raise 5
    End If
End Sub
Private Sub Class_Terminate()
    Debug.Print "Terminate"
End Sub
