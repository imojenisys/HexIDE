Attribute VB_Name = "Module1"
Sub Main()
    On Error GoTo E
    Dim v As Variant
    v = 32767
    On v GoSub A, B
    Debug.Print "fell"
    Exit Sub
A:
    Debug.Print "A"
    Exit Sub
B:
    Debug.Print "B"
    Exit Sub
E:
    Debug.Print CStr(Err.Number)
End Sub
Public Sub HexDumpMain()
Main
End Sub
