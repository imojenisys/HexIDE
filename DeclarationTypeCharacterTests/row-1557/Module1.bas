Attribute VB_Name = "Module1"
Dim x%()
Sub Main()
    ReDim x(2)
    Debug.Print TypeName(x)
    ReDim x%(3)
    Debug.Print TypeName(x) & " " & UBound(x)
End Sub
Public Sub HexDumpMain()
Main
End Sub
