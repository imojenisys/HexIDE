Attribute VB_Name = "Module1"
Sub P()
    On Error Resume Next
    Dim v As Variant, vi As Variant, vz As Variant, vs As Variant, vt As Variant, vd As Variant, vE As Variant
    Dim a As Integer, l As Long, y As Byte, z As Double, c As Currency, s As Single, f As Boolean, st As String
    v = Empty
    vd = CDec(0): z = 0: v = vd / z
    Debug.Print TypeName(v) & ": " & v & " Err " & Err.Number
End Sub
Public Sub HexDumpMain()
P
End Sub
