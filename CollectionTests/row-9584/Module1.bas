Attribute VB_Name = "Module1"
Dim f As Collection, x As Variant, y As Variant, i As Long
Dim g As Collection
Dim k As Collection
Dim o As Object
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Public Sub HexDumpMain()
On Error Resume Next
Set f = New Collection
f.Add "a"
f.Add "b"
f.Add "c"
For Each x In f: Debug.Print "plain " & x: Next
Debug.Print "after the loop, TypeName(x) " & TypeName(x)
For Each x In f
    Debug.Print "remove current " & x
    If x = "a" Then f.Remove 1
Next
f.Add "d"
For Each x In f
    Debug.Print "remove next " & x
    If x = "b" Then f.Remove 2
Next
i = 0
For Each x In f
    Debug.Print "add at the end " & x
    i = i + 1
    If i = 1 Then f.Add "z"
Next
i = 0
For Each x In f
    Debug.Print "add before " & x
    i = i + 1
    If i = 1 Then f.Add "first", , 1
Next
Set f = New Collection
f.Add "a"
f.Add "b"
f.Add "c"
f.Add "d"
For Each x In f
    Debug.Print "remove current and next " & x
    If x = "a" Then f.Remove 1: f.Remove 1
Next
Set f = New Collection
f.Add "a"
f.Add "b"
f.Add "c"
For Each x In f
    Debug.Print "remove everything " & x
    If x = "b" Then f.Remove 1: f.Remove 1: f.Remove 1
Next
Debug.Print "Count " & f.Count
Set f = New Collection
f.Add "a"
f.Add "b"
f.Add "c"
For Each x In f
    If x = "b" Then Exit For
Next
Debug.Print "after Exit For, x " & x
For Each x In f
    For Each y In f
        If x = "a" Then Debug.Print "nested " & x & y
    Next
Next
Set f = New Collection
f.Add "a"
f.Add "b"
For Each x In f
    Debug.Print "replace the Collection " & x
    Set f = New Collection: f.Add "new"
Next
Debug.Print "f(1) " & f(1)
Set g = New Collection
x = "unchanged"
For Each x In g: Debug.Print "never": Next
Debug.Print "after an empty loop, TypeName(x) " & TypeName(x)
Set k = New Collection
k.Add 1
k.Add 2
For Each x In k: x = x * 10: Next
Debug.Print "k(1) after writing x " & k(1)
Set f = New Collection
f.Add "s"
f.Add 2
For Each o In f: Debug.Print "Object loop variable " & TypeName(o): Next
R "Object loop variable over a String"
Set f = New Collection
f.Add 1
f.Add CByte(2)
f.Add "3"
f.Add 4.5!
f.Add Null
f.Add Empty
f.Add #1/2/2003#
For Each x In f: Debug.Print "TypeName " & TypeName(x): Next
End Sub
