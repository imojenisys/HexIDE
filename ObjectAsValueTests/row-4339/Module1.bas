Attribute VB_Name = "Module1"
Dim o As Plain
Dim c
Dim m(1 To 3, 5 To 9)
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
c = LBound(m, o)
Debug.Print Err.Number
End Sub
