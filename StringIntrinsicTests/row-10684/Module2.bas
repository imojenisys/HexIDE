Attribute VB_Name = "Module2"
Option Compare Text

Public Sub TextRows()
    Dim r As Variant
    On Error Resume Next
    Err.Clear
    r = StrComp("a", "A", 0)
    L "text-strcomp-0: " & Show(r)
    Err.Clear
    r = StrComp("a", "A", Empty)
    L "text-strcomp-cmp-empty: " & Show(r)
End Sub
