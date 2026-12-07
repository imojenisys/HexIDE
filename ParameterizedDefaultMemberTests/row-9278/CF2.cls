VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "CF2"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public Function Value(ByVal i As Long) As Variant
Attribute Value.VB_UserMemId = 0
Debug.Print "Function " & i
Value = i * 10
End Function
