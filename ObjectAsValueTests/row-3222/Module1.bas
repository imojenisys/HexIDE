Attribute VB_Name = "Module1"
Dim o As Plain
Dim c
Function ByValLong(ByVal n As Long)
    ByValLong = n
End Function
Function ByValString(ByVal s As String)
    ByValString = s
End Function
Function ByValVariant(ByVal n As Variant)
    ByValVariant = TypeName(n)
End Function
Public Sub HexDumpMain()
Set o = New Plain
On Error Resume Next
Select Case o
Case 42
c = 1
End Select
Debug.Print Err.Number
Debug.Print IsEmpty(c)
End Sub
