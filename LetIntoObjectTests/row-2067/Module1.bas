Attribute VB_Name = "Module1"
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Private Function FUnset() As Object
End Function
Private Function FLet() As Object
    On Error Resume Next
    FLet = 5
    R "  FLet = 5, before any Set"
End Function
Private Function FColl() As Collection
End Function
Public Sub HexDumpMain()
Debug.Print "TypeName(FUnset()) " & TypeName(FUnset()) & ", Is Nothing " & (FUnset() Is Nothing)
Debug.Print "TypeName(FLet()) " & TypeName(FLet())
Debug.Print "TypeName(FColl()) " & TypeName(FColl()) & ", Is Nothing " & (FColl() Is Nothing)
End Sub
