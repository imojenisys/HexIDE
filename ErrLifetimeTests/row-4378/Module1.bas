Attribute VB_Name = "Module1"
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Function E() As String
    E = Err.Number & " [" & Err.Description & "]"
End Function
Sub Main()
    On Error Resume Next
    Err.Clear: Err.Raise 11: Err.Raise 13: L "standard-kept: " & E()
    Err.Clear: Err.Raise 1000, "S1", "custom": Err.Raise 5: L "custom-kept: " & E()
    Err.Clear: Err.Number = 5: Err.Raise 6: L "number-only-then-raise: " & E()
    Err.Clear: Err.Description = "manual": Err.Raise 13: L "manual-description-kept: " & E()
    Err.Clear: Err.Raise 11: Err.Raise 13, , "": L "empty-description-given: " & E()
    Err.Clear: Err.Raise 11: Err.Raise 13, , "given": L "description-given: " & E()
    Err.Clear: Err.Raise 1000, "S1", "custom": Err.Raise 5, "S2": L "source-given: " & E()
    Err.Clear: Err.Raise 11: Err.Description = "": Err.Raise 13: L "description-emptied: " & E()
    Err.Clear: Err.Raise 11: Dim x As Integer: x = 1 / 0: L "runtime-error-after-raise: " & E()
    Err.Clear: Err.Raise 1000, , "custom": x = 1 / 0: L "runtime-error-after-custom: " & E()
    Err.Clear: Err.Raise 1000, , "custom": Err.Raise 1000: L "same-number-custom-kept: " & E()
    Err.Clear: Err.Raise 5: L "plain-raise-source: " & E()
End Sub
Public Sub HexDumpMain()
Main
End Sub
