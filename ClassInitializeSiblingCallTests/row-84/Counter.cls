VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Counter"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public Count As Long
Private Sub Class_Initialize()
    Debug.Print "init start"
    Reset
    Bump
    Debug.Print "init end " & Count
End Sub
Private Sub Reset()
    Debug.Print "zero"
    Count = 0
End Sub
Public Sub Bump()
    Count = Count + 1
    Debug.Print "bump " & Count
End Sub
Private Sub Class_Terminate()
    Debug.Print "terminate " & Count
End Sub
