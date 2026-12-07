Attribute VB_Name = "Module1"
Dim o As Object, w As Variant, v As Variant
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Public Sub HexDumpMain()
On Error Resume Next
Set o = New Collection
o.Add 1, "a"
Debug.Print "o(1) " & o(1) & ", o(a) " & o("a") & ", o.Item(1) " & o.Item(1) & ", o!a " & o!a & ", o.Count " & o.Count
o.Add
R "o.Add"
o.Add 1, , , , 5
R "o.Add with five"
o.Add 1, Item:=2
R "o.Add 1, Item:=2"
o.Add 1, Kay:="z"
R "o.Add 1, Kay:="
o.Add Key:="b"
R "o.Add Key:= alone"
v = "-"
v = o.Item
R "o.Item"
v = "-"
v = o.Count(1)
R "o.Count(1)"
o.Remove
R "o.Remove"
o.Remove 1, 2
R "o.Remove 1, 2"
v = "-"
v = o()
R "o()"
v = "-"
v = o(1, 2)
R "o(1, 2)"
v = "-"
v = o
R "v = o"
v = "-"
v = o.Foo
R "o.Foo"
o = 5
R "o = 5"
Debug.Print "TypeName(o) " & TypeName(o)
Set w = New Collection
w.Add 1, Kay:="z"
R "w.Add 1, Kay:="
w.Add
R "w.Add"
Debug.Print "w.Count " & w.Count
w = 5
R "w = 5"
Debug.Print "TypeName(w) " & TypeName(w)
End Sub
