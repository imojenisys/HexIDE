Attribute VB_Name = "Module1"
Dim k As Class1, o As Object, x As Variant, e As Long
Public Sub HexDumpMain()
Set k = New Class1
Set o = IIf(True, k, Nothing)
Debug.Print "IIf(True, k, Nothing): " & TypeName(o)
Set o = IIf(False, k, Nothing)
Debug.Print "IIf(False, k, Nothing): " & TypeName(o)
Set o = Choose(1, k, Nothing)
Debug.Print "Choose(1, k, Nothing): " & TypeName(o)
Set o = Choose(2, k, Nothing)
Debug.Print "Choose(2, k, Nothing): " & TypeName(o)
On Error Resume Next
Err.Clear
x = IIf(k, 1, 2)
e = Err.Number
Err.Clear
Debug.Print "IIf(k, 1, 2): err " & e
End Sub
