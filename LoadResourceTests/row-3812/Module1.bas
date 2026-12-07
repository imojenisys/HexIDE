Attribute VB_Name = "Module1"
Dim p As StdPicture
Public Sub HexDumpMain()
Set p = LoadPicture("C:\Temp\artifacts\fd008b53-3bef-492b-8ba2-863c3570d2d0.ico")
Debug.Print p.Type
Debug.Print p.Width
Debug.Print p.Height
End Sub
