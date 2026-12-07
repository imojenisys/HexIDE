Attribute VB_Name = "Module1"
Dim x As Variant, e As Long
Private Function F(ByVal tag As String, ByVal v As Variant) As Variant
    Debug.Print "  evaluated " & tag
    F = v
End Function
Private Function D(ByVal v As Variant) As String
    On Error Resume Next
    Err.Clear
    D = TypeName(v) & " [" & CStr(v) & "]"
    If Err.Number <> 0 Then D = TypeName(v)
    Err.Clear
End Function
Public Sub HexDumpMain()
On Error Resume Next
Debug.Print "Choose order:"
x = Choose(2, F("one", "a"), F("two", "b"), F("three", "c"))
Debug.Print "  -> " & D(x)
Err.Clear
x = Empty
x = Choose(1, 1, 1 / 0)
e = Err.Number
Err.Clear
Debug.Print "Choose(1, 1, 1 / 0): err " & e & " " & D(x)
Debug.Print "Choose(1.5): " & D(Choose(1.5, "a", "b", "c"))
Debug.Print "Choose(2.5): " & D(Choose(2.5, "a", "b", "c"))
Debug.Print "Choose(1.4): " & D(Choose(1.4, "a", "b", "c"))
Debug.Print "Choose(1.6): " & D(Choose(1.6, "a", "b", "c"))
Debug.Print "Choose(0.5): " & D(Choose(0.5, "a", "b", "c"))
Debug.Print "Choose(3.5): " & D(Choose(3.5, "a", "b", "c"))
Debug.Print "Choose(-0.6): " & D(Choose(-0.6, "a", "b", "c"))
Debug.Print "Choose(0): " & D(Choose(0, "a", "b", "c"))
Debug.Print "Choose(4): " & D(Choose(4, "a", "b", "c"))
Debug.Print "Choose(-1): " & D(Choose(-1, "a", "b", "c"))
Debug.Print "Choose(1), no choices: " & D(Choose(1))
Err.Clear
x = Empty
x = Choose(Null, "a", "b")
e = Err.Number
Err.Clear
Debug.Print "Choose(Null): err " & e & " " & D(x)
Err.Clear
x = Empty
x = Choose("2", "a", "b")
e = Err.Number
Err.Clear
Debug.Print "Choose(2 as a String): err " & e & " " & D(x)
Err.Clear
x = Empty
x = Choose("x", "a", "b")
e = Err.Number
Err.Clear
Debug.Print "Choose(x): err " & e & " " & D(x)
Err.Clear
x = Empty
x = Choose(True, "a", "b")
e = Err.Number
Err.Clear
Debug.Print "Choose(True): err " & e & " " & D(x)
Err.Clear
x = Empty
x = Choose(40000, "a", "b")
e = Err.Number
Err.Clear
Debug.Print "Choose(40000): err " & e & " " & D(x)
Err.Clear
x = Empty
x = Choose(1E+20, "a", "b")
e = Err.Number
Err.Clear
Debug.Print "Choose(1E+20): err " & e & " " & D(x)
Debug.Print "Choose(2, 5, x): " & D(Choose(2, 5, "x"))
Err.Clear
x = Empty
x = Choose(1, 5, 6) * 7000
e = Err.Number
Err.Clear
Debug.Print "Choose(1, 5, 6) * 7000: err " & e & " " & D(x)
End Sub
