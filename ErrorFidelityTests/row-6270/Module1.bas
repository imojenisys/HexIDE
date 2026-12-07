Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
On Error Resume Next
Err.Clear
Err.Raise &H80004005
Debug.Print Err.Description
Err.Clear
Err.Raise &H80004003
Debug.Print Err.Description
Err.Clear
Err.Raise &H8000FFFF
Debug.Print Err.Description
Err.Clear
Err.Raise &H80070002
Debug.Print Err.Description
Err.Clear
Err.Raise &H80020009
Debug.Print Err.Description
Err.Clear
Err.Raise &H80040000
Debug.Print Err.Description
Err.Clear
Err.Raise &H80040005
Debug.Print Err.Description
Err.Clear
Err.Raise &H80040200
Debug.Print Err.Description
Err.Clear
Err.Raise &H800403E8
Debug.Print Err.Description
Err.Clear
Err.Raise &H8004FFFF
Debug.Print Err.Description
Err.Clear
Err.Raise &H8007FFFF
Debug.Print Err.Description
Err.Clear
Err.Raise &HC0000005
Debug.Print Err.Description
Err.Clear
Err.Raise &H80000000
Debug.Print Err.Description
Err.Clear
Err.Raise &HFFFFFFFF
Debug.Print Err.Description
Err.Clear
Err.Raise &HFFFFFFFB
Debug.Print Err.Description
Err.Clear
Err.Raise &HFFFF8000
Debug.Print Err.Description
End Sub
