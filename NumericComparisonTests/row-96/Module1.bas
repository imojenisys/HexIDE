Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
Debug.Print CSng(0.1) = CDbl(0.1)
Debug.Print CSng(0.1) = CDbl(0.100000006)
Debug.Print CCur(0.0313) = CDbl(0.03125)
Debug.Print CByte(0) < CInt(300)
Debug.Print CCur(1) < CDbl(1E30)
Debug.Print CDec(1) < CDbl(1E30)
Debug.Print CSng(1) < CDbl(1E300)
Debug.Print Err.Number = 0
End Sub
