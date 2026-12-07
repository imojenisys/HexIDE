VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Class1"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private Type T
i As Integer
v As Variant
s As String * 3
End Type
Private u As T
Public Sub Measure()
Debug.Print Len(u)
Debug.Print TypeName(Len(u))
End Sub
