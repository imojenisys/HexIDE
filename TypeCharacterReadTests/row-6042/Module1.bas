Attribute VB_Name = "Module1"
Dim arrI(2) As Integer, arrS() As String
Function T(v As Variant) As String
    If IsArray(v) Then T = TypeName(v) & " " & LBound(v) & " To " & UBound(v): Exit Function
    T = TypeName(v) & " [" & CStr(v) & "]"
End Function
Public Sub HexDumpMain()
arrI(1) = 5
ReDim arrS(1)
arrS(1) = "e"
Debug.Print T(arrI%(1)) & "; " & T(arrS$(1)) & "; " & UBound(arrI%) & "; " & TypeName(arrI%)
End Sub
