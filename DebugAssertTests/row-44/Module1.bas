Attribute VB_Name = "Module1"
Private Function G() As Boolean
    Debug.Print "G called"
    G = False
End Function
Private Sub Rows()
    On Error Resume Next
    Debug.Print "before"
    Debug.Assert False
    Debug.Print "after False"
    Debug.Assert G()
    Debug.Print "after G()"
    Debug.Assert "abc"
    Debug.Print "after ""abc"", err " & Err.Number
    Err.Clear
    Debug.Assert 1 / 0
    Debug.Print "after 1 / 0, err " & Err.Number
End Sub
Public Sub HexDumpMain()
Rows
End Sub
