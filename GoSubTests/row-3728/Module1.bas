Attribute VB_Name = "Module1"
Sub Main()
    On Error Resume Next
    Dim v As Variant
    v = 256
    On v GoSub A, B
    Debug.Print "next " & Err.Number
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
