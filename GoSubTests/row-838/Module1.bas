Attribute VB_Name = "Module1"
Dim Calls As Long, EHit As Long, Depth As Long
Sub G5()
    Const ID = "G5 "
    Dim s As String, v
    On 256 GoTo A, B, C
s = s & "fell "
A:
s = s & "A"
GoTo Done
B:
s = s & "B"
GoTo Done
C:
s = s & "C"
Done:
Log s
End Sub
Sub Main()
    On Error GoTo MH
    G5
    Exit Sub
MH:
    Log "error " & Err.Number & " " & Err.Description
    Resume Next
End Sub
Sub Log(ByVal text As String)
    Debug.Print text
End Sub
Function Pick() As Integer
    Calls = Calls + 1
    Pick = 2
End Function
Public Sub HexDumpMain()
Main
End Sub
