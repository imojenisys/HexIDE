Attribute VB_Name = "Module1"
Sub Main()
#If CStr(Foo) = "" Then
    L "CStr(Foo) = """": true"
#Else
    L "CStr(Foo) = """": false"
#End If
    L "compiled"
End Sub
Public Sub L(ByVal s As String)
    Debug.Print s
End Sub
Public Sub HexDumpMain()
Main
End Sub
