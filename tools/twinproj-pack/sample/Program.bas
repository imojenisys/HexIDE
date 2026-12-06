Attribute VB_Name = "Program"
Option Explicit

' Uses the class, so the output proves both files were compiled.
Public Sub Main()
    Dim c As Counter
    Set c = New Counter
    c.Add 40
    c.Add 2
    Dim line As String
    line = "total=" & CStr(c.Total) & " word=" & c.Word & " type=" & TypeName(c)
    Debug.Print line
    If Len(Command$) > 0 Then
        Dim f As Integer
        f = FreeFile
        Open Command$ For Output As #f
        Print #f, line
        Close #f
    End If
End Sub
