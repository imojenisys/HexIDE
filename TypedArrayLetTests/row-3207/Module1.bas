Attribute VB_Name = "Module1"
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Function Desc(a() As String) As String
    Dim i As Long, s As String
    s = TypeName(a) & " " & LBound(a) & " To " & UBound(a) & ":"
    For i = LBound(a) To UBound(a)
        s = s & " [" & a(i) & "]"
    Next
    Desc = s
End Function
Public Sub Store(a() As String, v As Variant)
    a = v
End Sub
Sub Main()
    Dim f(1) As String, v As Variant, k As Integer
    On Error Resume Next
    For k = 0 To 3
        f(0) = "a": f(1) = "b"
        Select Case k
        Case 0: v = Split("p q")
        Case 1: v = Empty
        Case 2: v = 5
        Case 3: v = Split("p q r")
        End Select
        Err.Clear
        Store f, v
        L "byref fixed <- case " & k & ": err " & Err.Number & ", " & Desc(f)
    Next
End Sub
Public Sub HexDumpMain()
Main
End Sub
