Attribute VB_Name = "Module1"
Dim v As Variant
Public Sub HexDumpMain()
v = GetSetting(AppName:="a", Section:="s", Key:="k", DefaultValue:="d")
End Sub
