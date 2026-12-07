Attribute VB_Name = "Module1"
Const K = 5
Function T(v As Variant) As String
    If IsArray(v) Then T = TypeName(v) & " " & LBound(v) & " To " & UBound(v): Exit Function
    T = TypeName(v) & " [" & CStr(v) & "]"
End Function
Public Sub HexDumpMain()
Debug.Print K&
End Sub
