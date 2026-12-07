Attribute VB_Name = "Module1"
Dim e
Dim n
Public Sub HexDumpMain()
On Error Resume Next
e = CVErr(5)
n = Null
Select Case n
Case Is < e
    Debug.Print "case"
    Debug.Print Err.Number
Case Else
    Debug.Print "else"
End Select
End Sub
