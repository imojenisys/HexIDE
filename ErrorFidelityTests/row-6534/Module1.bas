Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
On Error Resume Next
Err.Raise &H8002000A
Debug.Print Err.Number
Debug.Print Err.Description
Debug.Print Err.HelpContext
End Sub
