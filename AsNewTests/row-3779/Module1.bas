Attribute VB_Name = "Module1"
Public Made As Long, Terms As Long
Sub Probe()
ReDim c(1) As New Class1
Debug.Print Made
c(0).X = 1
Debug.Print Made
End Sub
Public Sub HexDumpMain()
Probe
Debug.Print Terms
End Sub
