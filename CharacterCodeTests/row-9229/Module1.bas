Attribute VB_Name = "Module1"
Private Sub Rows()
    Select Case Chr$(57)
        Case Is > 10: Debug.Print "Chr$(57) Case"
        Case Else: Debug.Print "Chr$(57) Else"
    End Select
    Select Case Mid$("9", 1)
        Case Is > 10: Debug.Print "Mid$(""9"", 1) Case"
        Case Else: Debug.Print "Mid$(""9"", 1) Else"
    End Select
    Select Case Mid("9", 1)
        Case Is > 10: Debug.Print "Mid(""9"", 1) Case"
        Case Else: Debug.Print "Mid(""9"", 1) Else"
    End Select
    Select Case Format$(9)
        Case Is > 10: Debug.Print "Format$(9) Case"
        Case Else: Debug.Print "Format$(9) Else"
    End Select
    Select Case Str$(19)
        Case Is > 10: Debug.Print "Str$(19) Case"
        Case Else: Debug.Print "Str$(19) Else"
    End Select
    Select Case Str(19)
        Case Is > 10: Debug.Print "Str(19) Case"
        Case Else: Debug.Print "Str(19) Else"
    End Select
End Sub
Public Sub HexDumpMain()
Rows
End Sub
