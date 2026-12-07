Attribute VB_Name = "Module1"
Public Enum EFwd
    a = b + 1
    b = 5
End Enum
Public Sub HexDumpMain()
Debug.Print EFwd.a
End Sub
