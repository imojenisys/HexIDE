Attribute VB_Name = "Module2"
Public Sub Module2Rows()
#If A Then
    L "Module2 reads Module1 A: true"
#Else
    L "Module2 reads Module1 A: false"
#End If
#If ARG = 5 Then
    L "Module2 reads ARG: true"
#Else
    L "Module2 reads ARG: false"
#End If
End Sub
