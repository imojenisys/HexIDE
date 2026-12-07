Attribute VB_Name = "Module2"
#Const Q = 9
Public Sub Other2()
#If Q = 9 Then
    L "Q in Module2 after its own #Const: true"
#Else
    L "Q in Module2 after its own #Const: false"
#End If
End Sub
