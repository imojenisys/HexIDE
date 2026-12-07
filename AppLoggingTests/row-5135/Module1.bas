Attribute VB_Name = "Module1"
Public Sub HexDumpMain()
App.StartLogging "C:\Temp\hexide-app-log-49a84cb1-f1ad-4a8f-9e65-261adbd46afe\applog.txt", vbLogToFile
App.LogEvent 42
Debug.Print App.LogMode
Debug.Print App.LogPath
End Sub
