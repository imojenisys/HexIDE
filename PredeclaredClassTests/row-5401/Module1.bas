Attribute VB_Name = "Module1"
Public Made As Long, Fail As Boolean
Dim v As Long, b As Boolean
Public Sub HexDumpMain()
On Error Resume Next
Fail = True
v = Class1.Tag
Debug.Print Err.Number
Err.Clear
v = Class1.Tag
Debug.Print Err.Number
Err.Clear
b = True
b = (Class1 Is Nothing)
Debug.Print Err.Number, b, Made
Err.Clear
Fail = False
v = Class1.Tag
Debug.Print Made, Err.Number
End Sub
