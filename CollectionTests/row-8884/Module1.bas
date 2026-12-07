Attribute VB_Name = "Module1"
Dim c As Collection, v As Variant
Private Sub R(ByVal label As String)
    If Err.Number <> 0 Then Debug.Print label & " -> err " & Err.Number Else Debug.Print label & " -> ok"
    Err.Clear
End Sub
Public Sub HexDumpMain()
On Error Resume Next
Set c = New Collection
c.Add "apple", "a"
R "Add apple, a"
c.Add "pear"
R "Add pear"
Debug.Print "Count " & c.Count & ", TypeName(Count) " & TypeName(c.Count)
Debug.Print "c(1) " & c(1) & ", c(2) " & c(2) & ", c(a) " & c("a") & ", c(A) " & c("A")
Debug.Print "c.Item(1) " & c.Item(1) & ", c.Item(Index:=2) " & c.Item(Index:=2) & ", c!a " & c!a & ", c![A] " & c![A]
v = "-"
v = c(0)
R "c(0) " & v
v = "-"
v = c(3)
R "c(3) " & v
v = "-"
v = c(-1)
R "c(-1) " & v
v = "-"
v = c("zz")
R "c(zz) " & v
v = "-"
v = c(1.5)
R "c(1.5) " & v
v = "-"
v = c(2.5)
R "c(2.5) " & v
v = "-"
v = c(0.5)
R "c(0.5) " & v
v = "-"
v = c("2")
R "the String key 2 " & v
v = "-"
v = c(Empty)
R "c(Empty) " & v
v = "-"
v = c(Null)
R "c(Null) " & v
v = "-"
v = c(True)
R "c(True) " & v
v = "-"
v = c(CByte(1))
R "c(CByte(1)) " & v
v = "-"
v = c(CCur(2))
R "c(CCur(2)) " & v
v = "-"
v = c(#1/1/1900#)
R "c(date) " & v
v = "-"
v = c(2147483648#)
R "c(2147483648#) " & v
c.Add "dup", "a"
R "Add dup, a"
c.Add "dupA", "A"
R "Add dupA, A"
c.Add "one", "1"
R "Add one, key 1 as a String"
Debug.Print "c(1) " & c(1) & ", the String key 1 " & c("1")
c.Add "five", 5
R "Add five, 5"
c.Add "emptystr", ""
R "Add with an empty key"
Debug.Print "the empty key " & c("")
c.Add "null", Null
R "Add key Null"
c.Add "empty", Empty
R "Add key Empty"
c.Add "space", "a "
R "Add key a with a space"
c.Add "e-acute", "" & Chr(233)
R "Add key e-acute"
c.Add "E-acute", "" & Chr(201)
R "Add key E-acute"
Debug.Print "Count " & c.Count
Debug.Print "TypeName " & TypeName(c) & ", VarType " & VarType(c) & ", IsObject " & IsObject(c)
End Sub
