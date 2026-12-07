Attribute VB_Name = "Module1"
Dim c As Collection, e As Collection, v As Variant, i As Long, s As String
Dim arr(2)
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Public Sub HexDumpMain()
On Error Resume Next
Debug.Print "e Is Nothing " & (e Is Nothing)
i = -1
i = e.Count
R "e.Count on Nothing " & i
v = "-"
v = e(1)
R "e(1) on Nothing"
e.Add 1
R "e.Add on Nothing"
For Each v In e
    Debug.Print "  body, v " & TypeName(v)
Next
R "For Each on Nothing"
Set c = New Collection
Set e = c
e.Add "via e"
Debug.Print "c.Count " & c.Count & ", e Is c " & (e Is c)
Set e = New Collection
Debug.Print "e Is c after a new one " & (e Is c)
s = "orig"
c.Add s, "s"
s = "new"
Debug.Print "c(s) " & c("s")
c(1) = "x"
R "c(1) = x"
c!s = "y"
R "c!s = y"
c.Item(1) = 5
R "c.Item(1) = 5"
Set c(1) = New Collection
R "Set c(1) = New Collection"
c.Foo
R "c.Foo"
v = "-"
v = c
R "v = c"
Set v = c
Debug.Print "TypeName(v) " & TypeName(v) & ", v.Count " & v.Count & ", v(1) " & v(1) & ", v!s " & v!s
arr(1) = "elem"
c.Add arr, "arr"
arr(1) = "changed"
v = c("arr")
Debug.Print "the array item " & v(1) & ", " & TypeName(c("arr"))
c.Add c, "self"
Debug.Print "self " & (c("self") Is c)
With c
    .Add 9, "nine"
    Debug.Print "With " & .Count & " " & .Item("nine") & " " & !nine
End With
Call c.Add(6, "six")
Debug.Print "Call c.Add " & c("six")
Debug.Print "TypeOf c Is Collection " & (TypeOf c Is Collection) & ", Is Object " & (TypeOf c Is Object) _
    & ", Is VBA.Collection " & (TypeOf c Is VBA.Collection)
End Sub
