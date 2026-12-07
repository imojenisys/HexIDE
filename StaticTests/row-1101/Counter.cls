VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "Counter"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Private f As Ends
Public Name As String
Public Sub Hold()
    Static s As Ends
    Static n As Long
    If f Is Nothing Then Set f = New Ends: f.Name = Name & ".f"
    If s Is Nothing Then Set s = New Ends: s.Name = Name & ".Hold"
    n = n + 1
    Debug.Print "  " & Name & " hold " & n
End Sub
Public Sub A()
    Static sa As Ends
    If sa Is Nothing Then Set sa = New Ends: sa.Name = Name & ".A"
    Debug.Print "  " & Name & " A"
End Sub
Public Sub B()
    Static sb As Ends
    If sb Is Nothing Then Set sb = New Ends: sb.Name = Name & ".B"
    Debug.Print "  " & Name & " B"
End Sub
Public Static Sub Tally()
    Dim c As Long
    c = c + 1
    Debug.Print "  " & Name & " tally " & c
End Sub
Public Sub Outer()
    Inner
End Sub
Private Sub Inner()
    Static calls As Long
    calls = calls + 1
    Debug.Print "  " & Name & " inner " & calls
End Sub
Private Sub Class_Initialize()
    Static times As Long
    times = times + 1
    Debug.Print "  Counter init, times " & times
End Sub
Private Sub Class_Terminate()
    Debug.Print "  Counter term " & Name
End Sub
