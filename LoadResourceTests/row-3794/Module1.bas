Attribute VB_Name = "Module1"
Dim p As StdPicture
Public Sub HexDumpMain()
Set p = LoadPicture("C:\Temp\artifacts\7e848684-7f85-4a8c-a2e1-c8e3d95f2b70.ico")
Debug.Print p.Type
Debug.Print p.Width
Debug.Print p.Height
End Sub
