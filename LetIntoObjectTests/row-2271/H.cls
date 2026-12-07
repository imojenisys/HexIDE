VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "H"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public o As C1
Public v As Variant
Private mo As C1
Public Sub LetInside()
    Set mo = New C1: mo.Name = "mo"
    On Error Resume Next
    mo = 5
    Debug.Print "  mo = 5 inside the class -> err " & Err.Number
    Debug.Print "  mo Is Nothing " & (mo Is Nothing)
End Sub
Private Sub Class_Terminate()
    Debug.Print "  H term"
End Sub
