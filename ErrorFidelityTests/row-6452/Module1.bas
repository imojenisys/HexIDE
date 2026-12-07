Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
On Error Resume Next
Err.Raise &H800A0005, "MySrc", "My text"
Debug.Print Err.Number
Debug.Print Err.Description
Debug.Print Err.Source
End Sub
