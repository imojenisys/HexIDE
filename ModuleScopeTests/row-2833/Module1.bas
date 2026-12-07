Attribute VB_Name = "Module1"
Dim p As Project1.Point
Public Sub HexDumpMain()
p.X = 3
Debug.Print p.X
Debug.Print Project1.Module2.MyEnum.Foo
Debug.Print Project1.Foo
End Sub
