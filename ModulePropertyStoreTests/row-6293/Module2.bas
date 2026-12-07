Attribute VB_Name = "Module2"
Public Property Get PI(i As Long) As Long
    PI = i
End Property
Public Property Let PI(i As Long, v As Long)
    Debug.Print CStr(i)
    Debug.Print CStr(v)
End Property
