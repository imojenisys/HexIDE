Attribute VB_Name = "Module1"
Public Made As Long
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Private Sub Raises()
    On Error Resume Next
    Dim e As New C2
    Debug.Print "raises:"
    e.Go: R "  e.Go"
    e.Go: R "  e.Go again"
    Debug.Print "  Is Nothing " & (e Is Nothing): R "  Is Nothing"
End Sub
Private Sub Handled()
    On Error GoTo Handler
    Dim e As New C2
    Debug.Print "with a handler:"
    e.Go
    Debug.Print "  after"
    Exit Sub
Handler:
    Debug.Print "  handler " & Err.Number
End Sub
Public Sub HexDumpMain()
Raises
Handled
End Sub
