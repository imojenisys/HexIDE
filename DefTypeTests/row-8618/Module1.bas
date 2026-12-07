Attribute VB_Name = "Module1"
DefObj O
Dim om
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Private Function OFun()
    Set OFun = New Collection
End Function
Private Sub OTake(o7)
    Debug.Print "  OTake " & TypeName(o7)
End Sub
Private Sub OLet(o7)
    On Error Resume Next
    o7 = 5: R "  OLet: o7 = 5"
End Sub
Private Function OBad()
    On Error Resume Next
    OBad = 5: R "  OBad: OBad = 5"
End Function
Private Sub Show()
    On Error Resume Next
    Dim o5
    Debug.Print "Dim o5 " & TypeName(o5) & ", module om " & TypeName(om)
    Set o5 = New Collection: R "Set o5"
    Debug.Print "o5 " & TypeName(o5)
    Set om = New Collection: R "Set om"
    Debug.Print "om " & TypeName(om)
    o5 = 5: R "o5 = 5"
    Dim o8
    o8 = 5: R "o8 = 5"
    o6 = 5: R "o6 = 5, undeclared"
    Debug.Print "OFun " & TypeName(OFun())
    OTake New Collection
    OTake Nothing
    Dim on1
    OLet on1
    Debug.Print "OBad " & TypeName(OBad())
End Sub
Public Sub HexDumpMain()
Show
End Sub
