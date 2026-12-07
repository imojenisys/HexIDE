Attribute VB_Name = "Module1"
Sub Q2()
    On Error Resume Next
    GoSub A
    Debug.Print "back " & Err.Number
    Resume Next
    Debug.Print "after " & Err.Number
    Exit Sub
A:
    Err.Raise 5
    Debug.Print "A after " & Err.Number
    Return
End Sub
Sub Main()
    On Error Resume Next
    Q2
    If Err.Number <> 0 Then Debug.Print "caller " & Err.Number
End Sub
Public Sub HexDumpMain()
Main
End Sub
