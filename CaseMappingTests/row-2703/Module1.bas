Attribute VB_Name = "Module1"
Dim i As Long, c As String, u As Long, lo As Long
Public Sub HexDumpMain()
For i = 0 To 255
    c = Chr$(i)
    u = AscW(UCase$(c)): lo = AscW(LCase$(c))
    If u <> AscW(c) Or lo <> AscW(c) Then Debug.Print "case " & i & " " & AscW(c) & ": U " & u & " L " & lo
Next
Debug.Print "ucase wide: " & AscW(UCase$(ChrW(&HFF41))) & " lcase wide: " & AscW(LCase$(ChrW(&HFF21)))
Debug.Print "ucase greek: " & AscW(UCase$(ChrW(&H3B1))) & " lcase greek: " & AscW(LCase$(ChrW(&H391)))
Debug.Print "ucase final sigma: " & AscW(UCase$(ChrW(&H3C2))) & " ucase micro: " & AscW(UCase$(ChrW(&HB5)))
Debug.Print "ucase dotless: " & AscW(UCase$(ChrW(&H131))) & " lcase dotted: " & AscW(LCase$(ChrW(&H130)))
Debug.Print "ucase long s: " & AscW(UCase$(ChrW(&H17F))) & " lcase kelvin: " & AscW(LCase$(ChrW(&H212A)))
End Sub
