Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
On Error Resume Next
Err.Raise 65536
Debug.Print Err.Number
End Sub
