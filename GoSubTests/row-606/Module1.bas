Attribute VB_Name = "Module1"
Sub Q4()
    Dim k As Long
    On Error Resume Next
    Err.Raise 5
    Debug.Print "after the raise " & Err.Number
    k = k + 1
    If k > 2 Then
        Debug.Print "stopped"
        Exit Sub
    End If
    Resume Next
    Debug.Print "after Resume Next " & Err.Number
End Sub
Sub Main()
    On Error Resume Next
    Q4
    If Err.Number <> 0 Then Debug.Print "caller " & Err.Number
End Sub
Public Sub HexDumpMain()
Main
End Sub
