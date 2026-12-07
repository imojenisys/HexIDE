Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
On Error Resume Next
Err.Raise &H7FFFFFFF
Debug.Print Err.Number
End Sub
