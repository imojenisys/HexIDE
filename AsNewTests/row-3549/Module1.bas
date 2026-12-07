Attribute VB_Name = "Module1"
Public Made As Long
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Private Sub Clear(x As C1)
    Set x = Nothing
    Debug.Print "  in Clear, x Is Nothing " & (x Is Nothing)
End Sub
Private Sub ClearSameName(o As C1)
    Set o = Nothing
    Debug.Print "  in ClearSameName, o Is Nothing " & (o Is Nothing)
End Sub
Private Sub Again()
    Dim o As New C1, p As C1
    Debug.Print "again:"
    o.Name = "first": o.Go
    Set o = Nothing
    Debug.Print "  after Set o = Nothing"
    o.Go
    Debug.Print "  o.Name now [" & o.Name & "]"
    Set o = p
    Debug.Print "  after Set o = p, p Nothing"
    o.Go
    Set p = o
    Set o = Nothing
    Debug.Print "  p still holds " & p.Id
    o.Go
    Debug.Print "  p Is o " & (p Is o)
    Debug.Print "  leaving"
End Sub
Private Sub ByRefClear()
    Dim o As New C1
    Debug.Print "a ByRef callee:"
    o.Go
    Clear o
    Debug.Print "  back"
    o.Go
    ClearSameName o
    Debug.Print "  back again"
    o.Go
    Debug.Print "  leaving"
End Sub
Private Sub TwoInOne()
    Dim a As New C1, b As New C1
    Debug.Print "two in one Dim:"
    b.Go
    a.Go
    Debug.Print "  leaving"
End Sub
Private Sub LoopVariable()
    Dim o As New C1, c As Collection, x As C1
    Debug.Print "a For Each variable:"
    Set c = New Collection
    Set x = New C1: x.Name = "a": c.Add x
    Set x = New C1: x.Name = "b": c.Add x
    Set x = Nothing
    For Each o In c
        Debug.Print "  loop " & o.Name
    Next
    Debug.Print "  after the loop"
    o.Go
    Set c = Nothing
    Dim q As New C1, e As Collection
    Set e = New Collection
    Debug.Print "  over an empty Collection:"
    For Each q In e
        Debug.Print "  never"
    Next
    Debug.Print "  after the empty loop"
    Debug.Print "  leaving"
End Sub
Private Sub InLoop()
    Dim i As Long
    Debug.Print "Dim in a loop:"
    For i = 1 To 3
        Dim q As New C1
        q.Go
    Next
    Debug.Print "  leaving"
End Sub
Public Sub HexDumpMain()
Again
ByRefClear
TwoInOne
InLoop
LoopVariable
End Sub
