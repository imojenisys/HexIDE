VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "SetOnly"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Public Property Set Item(ByVal i As Long, ByVal v As Object)
Attribute Item.VB_UserMemId = 0
Debug.Print "Let " & i & " " & v
End Property
