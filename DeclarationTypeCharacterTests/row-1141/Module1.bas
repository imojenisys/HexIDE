Attribute VB_Name = "Module1"
Dim mA%(3), mB$()
Sub Main()
    Dim lA&(2), lB#()
    Debug.Print T(mA) & ", " & T(mA(0))
    ReDim mB(2)
    Debug.Print T(mB) & ", " & T(mB(0))
    ReDim mB$(4)
    Debug.Print T(mB)
    Debug.Print T(lA) & ", " & T(lA(0))
    ReDim lB(1)
    Debug.Print T(lB) & ", " & T(lB(0))
End Sub
Function T(v)
    If IsArray(v) Then T = TypeName(v) & " " & LBound(v) & " To " & UBound(v): Exit Function
    T = TypeName(v) & " [" & CStr(v) & "]"
End Function
Public Sub HexDumpMain()
Main
End Sub
