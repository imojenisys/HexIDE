Attribute VB_Name = "Module1"
Dim f As Object
Public Sub HexDumpMain()
Set f = New StdFont
On Error Resume Next
f.Name = "ms sans serif"
Debug.Print "" & Err.Number
Debug.Print "" & f.Name
Debug.Print "" & f.Size
Debug.Print "" & f.Weight
Debug.Print "" & f.Charset
Debug.Print "" & f.Bold
Debug.Print "" & f.Italic
Debug.Print "" & f.Underline
Debug.Print "" & f.Strikethrough
End Sub
