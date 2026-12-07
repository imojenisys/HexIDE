Attribute VB_Name = "Module1"
Dim p As Variant, arr(2) As String
Public Sub HexDumpMain()
arr(0) = "ab"
arr(1) = "cd"
arr(2) = "AE"
Debug.Print "Val " & Val(String:="12")
Debug.Print "StrConv " & StrConv(String:="a", Conversion:=1, LocaleID:=0) & " " & StrConv("b", Conversion:=1)
Debug.Print "Error " & Error(ErrorNumber:=6) & " " & Error$(ErrorNumber:=11)
Debug.Print "Round " & Round(Number:=2.567, NumDigitsAfterDecimal:=1) & " " & Round(Number:=2.5)
p = Split(Expression:="a b c")
Debug.Print "Split " & UBound(p) & " " & p(1)
p = Split(Expression:="a,b,c", Delimiter:=",", Limit:=2, Compare:=vbBinaryCompare)
Debug.Print "Split " & UBound(p) & " " & p(1)
Debug.Print "Join " & Join(SourceArray:=arr, Delimiter:="-") & " / " & Join(SourceArray:=arr)
p = Filter(SourceArray:=arr, Match:="a", Include:=True, Compare:=vbTextCompare)
Debug.Print "Filter " & UBound(p) & " " & p(1)
p = Filter(SourceArray:=arr, Match:="a")
Debug.Print "Filter " & UBound(p) & " " & p(0)
Debug.Print "MonthName " & MonthName(Month:=2, Abbreviate:=True) & " " & MonthName(Month:=2) & " " & MonthName(Abbreviate:=True, Month:=3)
Debug.Print "WeekdayName " & WeekdayName(Weekday:=1, Abbreviate:=True, FirstDayOfWeek:=vbMonday) & " " & WeekdayName(Weekday:=2, FirstDayOfWeek:=vbSunday)
Debug.Print "DateValue " & CDbl(DateValue(Date:="2000-01-02")) & ", TimeValue " & CDbl(TimeValue(Time:="12:00"))
Debug.Print "CDec " & CDec(Expression:=1.5) & ", CVDate " & CDbl(CVDate(Expression:=2))
Debug.Print "Hex " & Hex(Number:=255) & ", Oct " & Oct(Number:=8) & ", Str [" & Str(Number:=5) & "]"
Debug.Print "Hex$ " & Hex$(Number:=255) & ", Str$ [" & Str$(Number:=5) & "]"
Debug.Print "FreeFile " & FreeFile(RangeNumber:=1)
End Sub
