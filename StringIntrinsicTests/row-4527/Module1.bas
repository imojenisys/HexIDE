Attribute VB_Name = "Module1"
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Sub Main()
    Dim i As Long, c As String, u As Long, lo As Long, su As Long, sl As Long, p As String, breaks As String
    For i = 0 To 255
        c = Chr$(i)
        u = AscW(UCase$(c)): lo = AscW(LCase$(c))
        su = AscW(StrConv(c, vbUpperCase)): sl = AscW(StrConv(c, vbLowerCase))
        If u <> AscW(c) Or lo <> AscW(c) Or su <> u Or sl <> lo Then
            L "case " & i & " " & AscW(c) & ": U " & u & " L " & lo & " SU " & su & " SL " & sl
        End If
        p = StrConv("a" & c & "b", vbProperCase)
        If Right$(p, 1) = "B" Then breaks = breaks & " " & i
    Next
    L "proper breaks after:" & breaks
    L "proper first char after break: " & StrConv("x" & Chr$(32) & Chr$(233), vbProperCase) = "X " & Chr$(201)
    L "ucase wide: " & AscW(UCase$(ChrW(&HFF41))) & " lcase wide: " & AscW(LCase$(ChrW(&HFF21)))
    L "ucase greek: " & AscW(UCase$(ChrW(&H3B1))) & " lcase greek: " & AscW(LCase$(ChrW(&H391)))
    L "ucase final sigma: " & AscW(UCase$(ChrW(&H3C2))) & " ucase micro: " & AscW(UCase$(ChrW(&HB5)))
    L "ucase dotless: " & AscW(UCase$(ChrW(&H131))) & " lcase dotted: " & AscW(LCase$(ChrW(&H130)))
    L "ucase long s: " & AscW(UCase$(ChrW(&H17F))) & " lcase kelvin: " & AscW(LCase$(ChrW(&H212A)))
End Sub
Public Sub HexDumpMain()
Main
End Sub
