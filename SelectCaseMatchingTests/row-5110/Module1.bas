Attribute VB_Name = "Module1"
Type T
    n As Integer
End Type
Type TV
    x As Variant
End Type
Sub S()
    On Error Resume Next
    Dim a(1) As Integer, va
    Dim r As String
    a(0) = 5
    va = a
    r = "none"
    Select Case va(0)
    Case Is < 5.4
        r = "case"
    Case Else
        r = "else"
    End Select
    Debug.Print r & " | " & Err.Number
End Sub
Function F() As Integer
    F = 5
End Function
Function FV()
    FV = 5
End Function
Function FS() As String
    FS = "10"
End Function
Public Sub HexDumpMain()
S
End Sub
