VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "C1"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public Name As String
Public Id As Long
Private Sub Class_Initialize()
    Made = Made + 1
    Id = Made
    Debug.Print "  init " & Id
End Sub
Private Sub Class_Terminate()
    If Name = "" Then Debug.Print "  term " & Id Else Debug.Print "  term " & Id & " " & Name
End Sub
Public Sub Go()
    Debug.Print "  go " & Id
End Sub
