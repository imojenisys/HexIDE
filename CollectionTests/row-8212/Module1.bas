Attribute VB_Name = "Module1"
Dim d As Collection, i As Long
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Public Sub HexDumpMain()
On Error Resume Next
Set d = New Collection
d.Add "x"
d.Add "y"
d.Add "b0", , 1
R "Add b0 before 1"
d.Add "a9", , , 3
R "Add a9 after 3"
d.Add "bk", "kk", 2
R "Add bk key kk before 2"
d.Add "ak", , "kk"
R "Add ak before key kk"
d.Add "ak2", , , "kk"
R "Add ak2 after key kk"
For i = 1 To d.Count: Debug.Print "  d(" & i & ") " & d(i): Next
d.Add "bad", , 0
R "Before 0"
d.Add "bad", , d.Count + 1
R "Before Count + 1"
d.Add "bad", , , 0
R "After 0"
d.Add "bad", , 1, 1
R "Before and After"
d.Add "bad", , "nokey"
R "Before a missing key"
d.Add "bad", , Null
R "Before Null"
d.Add "bad", , Empty
R "Before Empty"
d.Add "bad", "kk", 0
R "a duplicate key, Before 0"
d.Add "bad", 5, , 0
R "a numeric key, After 0"
d.Add "bad", 5, 1, 1
R "a numeric key, Before and After"
d.Add "bad", "kk", "nokey"
R "a duplicate key, Before a missing key"
d.Add "last", , , d.Count
R "After Count"
Debug.Print "Count " & d.Count & ", last " & d(d.Count)
d.Add Item:="n1", Key:="nk"
R "Add Item:=, Key:="
d.Add "n2", Before:=1
R "Add Before:=1"
d.Add After:=2, Item:="n3"
R "Add After:=2, Item:="
Debug.Print "d(1) " & d(1) & ", d(2) " & d(2) & ", d(3) " & d(3) & ", d!nk " & d!nk
d.Remove 1
R "Remove 1"
d.Remove "nk"
R "Remove nk"
d.Remove "nk"
R "Remove nk again"
d.Remove 0
R "Remove 0"
d.Remove Null
R "Remove Null"
d.Remove True
R "Remove True"
d.Remove Index:=1
R "Remove Index:=1"
d.Remove "KK"
R "Remove KK"
Debug.Print "Count " & d.Count & ", d(1) " & d(1)
End Sub
