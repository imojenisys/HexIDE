Attribute VB_Name = "Module1"
Private Type T1
x As Integer
s As String * 3
End Type
Private u1 As T1
Private arr(2) As T1
Public Sub HexDumpMain()
Debug.Print VBA.Strings.Len(u1)
End Sub
