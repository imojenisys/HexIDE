Attribute VB_Name = "Module1"
Sub Pair(ByVal a As String, ByVal b As String, ByVal name As String)
    Dim c As New Collection
    On Error Resume Next
    Err.Clear
    c.Add 1, a
    c.Add 2, b
    Debug.Print name & " " & Err.Number
End Sub
Public Sub HexDumpMain()
Pair "ae", Chr(230), "ae"
Pair "AE", Chr(198), "AE"
Pair "ss", Chr(223), "ss"
Pair "oe", Chr(156), "oe"
Pair "th", Chr(254), "th"
Pair "1", Chr(185), "superscript 1"
Pair "a" & Chr(0), "a", "NUL"
Pair "e", Chr(233), "e-acute"
Pair "co-op", "coop", "co-op"
Pair "a", Chr(170), "ordinal a"
Pair "o", Chr(246), "o-umlaut"
Pair "x" & Chr(160), "x ", "no-break space"
End Sub
