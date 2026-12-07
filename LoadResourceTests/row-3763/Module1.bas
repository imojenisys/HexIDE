Attribute VB_Name = "Module1"
Dim p As StdPicture
Public Sub HexDumpMain()
Set p = LoadPicture("C:\Temp\artifacts\801297dd-8403-4bff-83ef-fe248c1f4029.bmp")
Debug.Print p.Type
Debug.Print p.Width
Debug.Print p.Height
End Sub
