using System.Globalization;
using System.IO;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// The expressions and Mid statements measured on vb6.exe SP6, native and p-code alike, under en-GB on 2026-12-23.
/// https://github.com/hexide-io/HexIDE/issues/8022 gives the results and the file setup. Str of a Date is #8119.
/// </summary>
public class IntrinsicNullAndEmptyTests : BaseVBTestFixture
{
    private static readonly CultureInfo EnGb = CultureInfo.GetCultureInfo("en-GB");

    // The issue body, followed by the final comment's added rows and its More rows table.
    private const string Measured = """
        Format("a",emp)	String [a]
        Format(5,emp)	String [5]
        Left("abc",nul)	Err 94
        Left("abc",emp)	String []
        Right("abc",nul)	Err 94
        Right("abc",emp)	String []
        Mid("abc",nul)	Err 94
        Mid("abc",emp)	Err 5
        Mid("abc",1,nul)	Err 94
        Mid("abc",1,emp)	String []
        Mid("abc",nul,1)	Err 94
        Mid("abc",emp,1)	Err 5
        Left(nul,1)	Null
        Left(emp,1)	String []
        Right(nul,1)	Null
        Right(emp,1)	String []
        Mid(nul,1)	Null
        Mid(emp,1)	String []
        Left$(nul,1)	Err 94
        Left$(emp,1)	String []
        Right$(nul,1)	Err 94
        Right$(emp,1)	String []
        Mid$(nul,1)	Err 94
        Mid$(emp,1)	String []
        Space(nul)	Err 94
        Space(emp)	String []
        Space$(nul)	Err 94
        Space$(emp)	String []
        String(3,nul)	Null
        String(3,emp)	String [<Chr(0)><Chr(0)><Chr(0)>]
        String$(3,nul)	Err 94
        String$(3,emp)	String [<Chr(0)><Chr(0)><Chr(0)>]
        String(nul,"a")	Err 94
        String(emp,"a")	String []
        String$(nul,"a")	Err 94
        String$(emp,"a")	String []
        Chr(nul)	Err 94
        Chr(emp)	String [<Chr(0)>]
        Chr$(nul)	Err 94
        Chr$(emp)	String [<Chr(0)>]
        Asc(nul)	Err 94
        Asc(emp)	Err 5
        Hex(nul)	Null
        Hex(emp)	String [0]
        Hex$(nul)	Err 94
        Hex$(emp)	String [0]
        Oct(nul)	Null
        Oct(emp)	String [0]
        Oct$(nul)	Err 94
        Oct$(emp)	String [0]
        Str(nul)	Null
        Str(emp)	String [ 0]
        Str$(nul)	Err 94
        Str$(emp)	String [ 0]
        Val(nul)	Err 94
        Val(emp)	Double [0]
        Int(nul)	Null
        Int(emp)	Integer [0]
        Fix(nul)	Null
        Fix(emp)	Integer [0]
        Abs(nul)	Null
        Abs(emp)	Integer [0]
        Sgn(nul)	Err 94
        Sgn(emp)	Integer [0]
        Sqr(nul)	Err 94
        Sqr(emp)	Double [0]
        Exp(nul)	Err 94
        Exp(emp)	Double [1]
        Sin(nul)	Err 94
        Sin(emp)	Double [0]
        Cos(nul)	Err 94
        Cos(emp)	Double [1]
        Tan(nul)	Err 94
        Tan(emp)	Double [0]
        Atn(nul)	Err 94
        Atn(emp)	Double [0]
        Log(nul)	Err 94
        Log(emp)	Err 5
        Round(nul)	Null
        Round(emp)	Integer [0]
        Round(1.25,nul)	Err 94
        Round(1.25,emp)	Double [1]
        Rnd(nul)	Err 94
        Rnd(emp)	Single [1.953125E-02]
        LCase(nul)	Null
        LCase(emp)	String []
        LCase$(nul)	Err 94
        LCase$(emp)	String []
        UCase(nul)	Null
        UCase(emp)	String []
        UCase$(nul)	Err 94
        UCase$(emp)	String []
        Trim(nul)	Null
        Trim(emp)	String []
        Trim$(nul)	Err 94
        Trim$(emp)	String []
        LTrim(nul)	Null
        LTrim(emp)	String []
        LTrim$(nul)	Err 94
        LTrim$(emp)	String []
        RTrim(nul)	Null
        RTrim(emp)	String []
        RTrim$(nul)	Err 94
        RTrim$(emp)	String []
        Len(nul)	Null
        Len(emp)	Long [0]
        LenB(nul)	Null
        LenB(emp)	Long [0]
        StrReverse(nul)	Err 94
        StrReverse(emp)	String []
        StrConv(nul,1)	Null
        StrConv(emp,1)	String []
        StrConv("a",nul)	Err 94
        StrConv("a",emp)	String [a]
        InStr(nul,"abc","b")	Err 94
        InStr(emp,"abc","b")	Err 5
        InStr(nul,"b")	Null
        InStr(emp,"b")	Long [0]
        InStr("abc",nul)	Null
        InStr("abc",emp)	Long [1]
        InStr(1,"abc",nul)	Null
        InStr(1,"abc",emp)	Long [1]
        InStr(1,nul,"b")	Null
        InStr(1,emp,"b")	Long [0]
        InStrRev(nul,"b")	Err 94
        InStrRev(emp,"b")	Long [0]
        InStrRev("abc",nul)	Err 94
        InStrRev("abc",emp)	Long [3]
        InStrRev("abc","b",nul)	Err 94
        InStrRev("abc","b",emp)	Err 5
        StrComp(nul,"b")	Null
        StrComp(emp,"b")	Integer [-1]
        StrComp("b",nul)	Null
        StrComp("b",emp)	Integer [1]
        StrComp("a","b",nul)	Err 94
        StrComp("a","b",emp)	Integer [-1]
        Replace(nul,"a","b")	Err 94
        Replace(emp,"a","b")	String []
        Replace("a",nul,"b")	Err 94
        Replace("a",emp,"b")	String [a]
        Replace("a","a",nul)	Err 94
        Replace("a","a",emp)	String []
        UBound(Split(nul))	Err 94
        UBound(Split(emp))	Long [-1]
        UBound(Split("a,b",nul))	Err 94
        UBound(Split("a,b",emp))	Long [0]
        Join(Array("a",nul),",")	Err 94
        Join(Array("a",emp),",")	String [a,]
        Filter(Array("a"),nul)(0)	Err 94
        Filter(Array("a"),emp)(0)	String [a]
        Year(nul)	Null
        Year(emp)	Integer [1899]
        Month(nul)	Null
        Month(emp)	Integer [12]
        Day(nul)	Null
        Day(emp)	Integer [30]
        Weekday(nul)	Null
        Weekday(emp)	Integer [7]
        Hour(nul)	Null
        Hour(emp)	Integer [0]
        Minute(nul)	Null
        Minute(emp)	Integer [0]
        Second(nul)	Null
        Second(emp)	Integer [0]
        DateAdd("d",nul,#1/2/2003#)	Err 94
        DateAdd("d",emp,#1/2/2003#)	Date [02/01/2003]
        DateAdd("d",1,nul)	Null
        DateAdd("d",1,emp)	Date [31/12/1899]
        DateAdd(nul,1,#1/2/2003#)	Err 94
        DateAdd(emp,1,#1/2/2003#)	Err 5
        DateDiff("d",nul,#1/2/2003#)	Null
        DateDiff("d",emp,#1/2/2003#)	Long [37623]
        DateDiff("d",#1/2/2003#,nul)	Null
        DateDiff("d",#1/2/2003#,emp)	Long [-37623]
        DatePart("d",nul)	Null
        DatePart("d",emp)	Integer [30]
        DateSerial(nul,1,1)	Err 94
        DateSerial(emp,1,1)	Date [01/01/2000]
        DateSerial(2003,nul,1)	Err 94
        DateSerial(2003,emp,1)	Date [01/12/2002]
        TimeSerial(nul,1,1)	Err 94
        TimeSerial(emp,1,1)	Date [00:01:01]
        DateValue(nul)	Err 94
        DateValue(emp)	Err 13
        TimeValue(nul)	Err 94
        TimeValue(emp)	Err 13
        MonthName(nul)	Err 94
        MonthName(emp)	Err 5
        WeekdayName(nul)	Err 94
        WeekdayName(emp)	Err 5
        FormatNumber(nul)	String []
        FormatNumber(emp)	String []
        FormatCurrency(nul)	String []
        FormatCurrency(emp)	String []
        FormatPercent(nul)	String []
        FormatPercent(emp)	String []
        FormatDateTime(nul)	String []
        FormatDateTime(emp)	String [00:00:00]
        FormatNumber(5,nul)	Err 94
        FormatNumber(5,emp)	String [5]
        CStr(nul)	Err 94
        CStr(emp)	String []
        CLng(nul)	Err 94
        CLng(emp)	Long [0]
        CInt(nul)	Err 94
        CInt(emp)	Integer [0]
        CDbl(nul)	Err 94
        CDbl(emp)	Double [0]
        CSng(nul)	Err 94
        CSng(emp)	Single [0]
        CBool(nul)	Err 94
        CBool(emp)	Boolean [False]
        CDate(nul)	Err 94
        CDate(emp)	Date [00:00:00]
        CByte(nul)	Err 94
        CByte(emp)	Byte [0]
        CCur(nul)	Err 94
        CCur(emp)	Currency [0]
        CDec(nul)	Err 94
        CDec(emp)	Decimal [0]
        CVar(nul)	Null
        CVar(emp)	Empty []
        CVErr(nul)	Err 94
        CVErr(emp)	Error value
        IIf(nul,1,2)	Integer [2]
        IIf(emp,1,2)	Integer [2]
        Choose(nul,1,2)	Err 94
        Choose(emp,1,2)	Null
        Switch(nul,1)	Null
        Switch(emp,1)	Null
        RGB(nul,0,0)	Err 94
        RGB(emp,0,0)	Long [0]
        QBColor(nul)	Err 94
        QBColor(emp)	Long [0]
        IsNumeric(nul)	Boolean [False]
        IsNumeric(emp)	Boolean [True]
        IsDate(nul)	Boolean [False]
        IsDate(emp)	Boolean [False]
        Error(nul)	Err 94
        Error(emp)	String []
        Error$(nul)	Err 94
        Error$(emp)	String []
        Environ(nul)	Err 94
        Environ(emp)	Err 5
        Partition(nul,0,10,5)	Null
        Partition(emp,0,10,5)	String [ 0: 4]
        TypeName(nul)	String [Null]
        TypeName(emp)	String [Empty]
        VarType(nul)	Long [1]
        VarType(emp)	Long [0]
        CurDir(nul)	Err 13
        CurDir(emp)	Err 13
        Dir(nul)	Err 13
        Dir(emp)	Err 13
        nul &"x"	String [x]
        emp &"x"	String [x]
        nul +1	Null
        emp +1	Integer [1]
        - nul	Null
        - emp	Integer [0]
        Not(nul)	Null
        Not(emp)	Integer [-1]
        (nul=1)	Null
        (emp=1)	Boolean [False]
        VBA.Time$	String [the time]
        VBA.Date$	String [the date as mm-dd-yyyy]
        VBA.Time	Date [the time]
        VBA.Left$(nul,1)	Err 94
        VBA.Left(nul,1)	Null
        VBA.Left$("abc",1)	String [a]
        VBA.Mid$("abc",2)	String [bc]
        VBA.Chr$(65)	String [A]
        VBA.Strings.Left$("abc",1)	String [a]
        VBA.UCase$("a")	String [A]
        VBA.Format$(5,"0.0")	String [5.0]
        VBA.Hex$(255)	String [FF]
        VBA.Hex$(nul)	Err 94
        VBA.Str$(5)	String [ 5]
        Format("1,5","0.00")	String [15.00]
        Format("1,234.5","0.00")	String [1234.50]
        FormatNumber("1,5")	String [15.00]
        Str("1,5")	String [ 15]
        Str("12")	String [ 12]
        Str(" 12 ")	String [ 12]
        Str("1.50")	String [ 1.5]
        Str("-3")	String [-3]
        Str("abc")	Err 13
        Str("&H10")	String [ 16]
        Str("1e3")	String [ 1000]
        Str(True)	String [True]
        Str("")	Err 13
        Hex("255")	String [FF]
        Hex("abc")	Err 13
        Hex("")	Err 13
        Oct("8")	String [10]
        Int("2.7")	Double [2]
        Fix("-2.7")	Double [-2]
        Abs("-3")	Double [3]
        Sgn("-3")	Integer [-1]
        Sqr("9")	Double [3]
        Round("2.567",1)	Double [2.6]
        Int("")	Err 13
        Abs("")	Err 13
        Space("2")&"|"	String [  |]
        String("3","a")	String [aaa]
        String(3,"97")	String [999]
        String(3,97)	String [aaa]
        String(3,"")	Err 5
        Chr("65")	String [A]
        Left("abc","2")	String [ab]
        Left("abc",1.5)	String [ab]
        Left("abc",2.5)	String [ab]
        Left("abc",True)	Err 5
        nul And True	Null
        nul And False	Boolean [False]
        nul Or True	Boolean [True]
        nul Or False	Null
        emp And True	Integer [0]
        emp Or True	Integer [-1]
        IsNull(nul)	Boolean [True]
        nul & nul	Null
        emp & emp	String []
        nul Like "a"	Null
        "a" Like nul	Null
        nul Xor True	Null
        nul Mod 2	Null
        emp Mod 2	Integer [0]
        2 Mod nul	Null
        nul ^ 2	Null
        emp ^ 2	Double [0]

        LeftB("abc", nul)	Err 94
        RightB("abc", nul)	Err 94
        MidB("abc", nul)	Err 94
        MidB("abc", 1, nul)	Err 94
        InStrB(nul, "abc", "b")	Err 94
        InStr(1, "abc", "b", nul)	Err 94
        InStrRev("abcb", "b", nul)	Err 94
        InStrRev("abcb", "b", -1, nul)	Err 94
        Replace("aaa", "a", "b", nul)	Err 94
        Replace("aaa", "a", "b", 1, nul)	Err 94
        Replace("aaa", "a", "b", 1, 1, nul)	Err 94
        UBound(Split("a,b,c", ",", nul))	Err 94
        UBound(Split("a,b,c", ",", -1, nul))	Err 94
        MonthName(1, nul)	Err 94
        WeekdayName(1, nul)	Err 94
        WeekdayName(1, False, nul)	Err 94
        Weekday(#1/5/2000#, nul)	Err 94
        DatePart("ww", #1/5/2000#, nul)	Err 94
        DatePart("ww", #1/5/2000#, 1, nul)	Err 94
        DateDiff("ww", #1/5/2000#, #2/5/2000#, nul)	Err 94
        DateDiff("ww", #1/5/2000#, #2/5/2000#, 1, nul)	Err 94
        StrComp("a", "A", nul)	Err 94
        StrConv("abc", nul)	Err 94
        FreeFile(nul)	Err 94
        EOF(nul)	Err 94
        LOF(nul)	Err 94
        Loc(nul)	Err 94
        Seek(nul)	Err 94
        Input(nul, 1)	Err 94
        Input(1, nul)	Err 94
        InputB(nul, 1)	Err 94
        AscB(nul)	Err 94
        AscW(nul)	Err 94
        ChrW(nul)	Err 94
        UBound(Filter(Array("a", "b"), "a", nul))	Err 94
        UBound(Filter(Array("a", "b"), "a", True, nul))	Err 94
        UBound(Array(1, 2), nul)	Err 94
        LBound(Array(1, 2), nul)	Err 94
        DateAdd("d", nul, #1/1/2000#)	Err 94
        DateSerial(2000, nul, 1)	Err 94
        RGB(nul, 1, 1)	Err 94
        CVDate(nul)	Null
        GetAttr(nul)	Err 94
        FileLen(nul)	Err 94
        LeftB("abc", emp)	String []
        RightB("abc", emp)	String []
        MidB("abc", emp)	Err 5
        MidB("abc", 1, emp)	String []
        InStrB(emp, "abc", "b")	Err 5
        InStr(1, "abc", "b", emp)	Long [2]
        InStrRev("abcb", "b", emp)	Err 5
        InStrRev("abcb", "b", -1, emp)	Long [4]
        Replace("aaa", "a", "b", emp)	Err 5
        Replace("aaa", "a", "b", 1, emp)	String [aaa]
        Replace("aaa", "a", "b", 1, 1, emp)	String [baa]
        UBound(Split("a,b,c", ",", emp))	Long [-1]
        UBound(Split("a,b,c", ",", -1, emp))	Long [2]
        MonthName(1, emp)	String [January]
        WeekdayName(1, emp)	String [Monday]
        WeekdayName(1, False, emp)	String [Monday]
        Weekday(#1/5/2000#, emp)	Integer [3]
        DatePart("ww", #1/5/2000#, emp)	Integer [2]
        DatePart("ww", #1/5/2000#, 1, emp)	Integer [1]
        DateDiff("ww", #1/5/2000#, #2/5/2000#, emp)	Long [4]
        DateDiff("ww", #1/5/2000#, #2/5/2000#, 1, emp)	Long [4]
        StrComp("a", "A", emp)	Integer [1]
        StrConv("abc", emp)	String [abc]
        FreeFile(emp)	Integer [2]
        EOF(emp)	Err 52
        LOF(emp)	Err 52
        Loc(emp)	Err 52
        Seek(emp)	Err 52
        Input(emp, 1)	String []
        Input(1, emp)	Err 52
        InputB(emp, 1)	String []
        AscB(emp)	Err 5
        AscW(emp)	Err 5
        ChrW(emp)	String [<0>]
        UBound(Filter(Array("a", "b"), "a", emp))	Long [0]
        UBound(Filter(Array("a", "b"), "a", True, emp))	Long [0]
        UBound(Array(1, 2), emp)	Err 9
        LBound(Array(1, 2), emp)	Err 9
        DateAdd("d", emp, #1/1/2000#)	Date [01/01/2000]
        DateSerial(2000, emp, 1)	Date [01/12/1999]
        RGB(emp, 1, 1)	Long [65792]
        CVDate(emp)	Date [00:00:00]
        GetAttr(emp)	Err 53
        FileLen(emp)	Err 53
        LeftB("abc", True)	Err 5
        RightB("abc", True)	Err 5
        MidB("abc", True)	Err 5
        MidB("abc", 1, True)	Err 5
        InStrB(True, "abc", "b")	Err 5
        InStr(True, "abc", "b")	Err 5
        InStr(1, "abc", "b", True)	Err 5
        InStrRev("abcb", "b", True)	Long [4]
        InStrRev("abcb", "b", -1, True)	Err 5
        Replace("aaa", "a", "b", True)	Err 5
        Replace("aaa", "a", "b", 1, True)	String [bbb]
        Replace("aaa", "a", "b", 1, 1, True)	Err 5
        UBound(Split("a,b,c", ",", True))	Long [2]
        UBound(Split("a,b,c", ",", -1, True))	Err 5
        MonthName(True)	Err 5
        MonthName(1, True)	String [Jan]
        WeekdayName(1, True)	String [Mon]
        WeekdayName(1, False, True)	Err 5
        WeekdayName(True)	Err 5
        Weekday(#1/5/2000#, True)	Err 5
        DatePart("ww", #1/5/2000#, True)	Err 5
        DatePart("ww", #1/5/2000#, 1, True)	Err 5
        DateDiff("ww", #1/5/2000#, #2/5/2000#, True)	Err 5
        DateDiff("ww", #1/5/2000#, #2/5/2000#, 1, True)	Long [4]
        StrComp("a", "A", True)	Err 5
        StrConv("abc", True)	Err 5
        FreeFile(True)	Integer [256]
        EOF(True)	Err 52
        LOF(True)	Err 52
        Loc(True)	Err 52
        Seek(True)	Err 52
        Input(True, 1)	Err 5
        Input(1, True)	Err 52
        InputB(True, 1)	Err 5
        AscB(True)	Byte [84]
        AscW(True)	Integer [84]
        ChrW(True)	String [<-1>]
        UBound(Filter(Array("a", "b"), "a", True))	Long [0]
        UBound(Filter(Array("a", "b"), "a", True, True))	Err 5
        UBound(Array(1, 2), True)	Err 9
        LBound(Array(1, 2), True)	Err 9
        Mid("abc", True)	Err 5
        Space(True)	Err 5
        String(True, "a")	Err 5
        Round(1.25, True)	Err 5
        Choose(True, 1, 2)	Null
        DateAdd("d", True, #1/1/2000#)	Date [31/12/1999]
        DateSerial(2000, True, 1)	Date [01/11/1999]
        TimeSerial(True, 1, 1)	Date [00:58:59]
        QBColor(True)	Err 5
        RGB(True, 1, 1)	Err 5
        Partition(True, 0, 10, 5)	String [  :-1]
        IIf(True, 1, 2)	Integer [1]
        Environ(True)	Err 5
        Error(True)	String [Application-defined or object-defined error]
        CVDate(True)	Date [29/12/1899]
        GetAttr(True)	Err 53
        FileLen(True)	Err 53

        Mid(s, nul) = "ZZ"	Err 94
        Mid(s, 2, nul) = "ZZ"	Err 94
        Mid(s, emp) = "ZZ"	Err 5
        Mid(s, True) = "ZZ"	Err 5
        Mid(s, 0) = "ZZ"	Err 5
        Mid(s, 2, emp) = "ZZ"	String [abcdef]
        Mid(s, 2, True) = "ZZ"	Err 5
        Mid(s, 2) = "ZZ"	String [aZZdef]
        Mid(s, 2, 1) = "ZZ"	String [aZcdef]
        Mid$(s, nul) = "ZZ"	Err 94
        Mid$(s, 2, nul) = "ZZ"	Err 94
        Mid$(s, emp) = "ZZ"	Err 5
        Mid$(s, True) = "ZZ"	Err 5
        Mid$(s, 0) = "ZZ"	Err 5
        Mid$(s, 2, emp) = "ZZ"	String [abcdef]
        Mid$(s, 2, True) = "ZZ"	Err 5
        Mid$(s, 2) = "ZZ"	String [aZZdef]
        Mid$(s, 2, 1) = "ZZ"	String [aZcdef]
        Dir("P.vbp", nul)	Err 94
        Dir("P.vbp", emp)	String [P.vbp]
        Dir("P.vbp", True)	Err 5
        Dir("nosuch.zzz", nul)	Err 94
        Dir("nosuch.zzz", emp)	String []
        Dir("nosuch.zzz", True)	Err 5
        Time$	String [the time]
        Date$	String [the date as mm-dd-yyyy]
        Len(Time$)	Long [8]
        Len(Date$)	Long [10]
        Replace$("aaa", "a", "b")	Refused #742
        VBA.Replace$("aaa", "a", "b")	String [bbb]
        """;

    public static IEnumerable<TheoryDataRow<string, string>> Cases()
    {
        foreach (var row in Measured.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var columns = row.Split('\t');
            yield return new TheoryDataRow<string, string>(columns[0], columns[1]);
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Measured_VB6_result(string expression, string expected)
    {
        using var locale = VbLocale.Use(EnGb);
        var nameEnd = expression.IndexOf('(');
        var name = nameEnd < 0 ? expression : expression[..nameEnd];
        var openFile = name is "FreeFile" or "EOF" or "LOF" or "Loc" or "Seek" or "Input" or "InputB";
        DirectoryInfo? folder = null;
        try
        {
            var setup = "";
            string? inputPath = null;
            if (openFile || name is "Dir" or "CurDir" or "GetAttr" or "FileLen")
            {
                folder = Directory.CreateTempSubdirectory("hexide-intrinsics-");
                File.WriteAllText(Path.Combine(folder.FullName, "P.vbp"), "");
                var dataPath = Path.Combine(folder.FullName, "data.bin");
                File.WriteAllText(dataPath, "hello\r\n");
                setup = $"ChDir \"{folder.FullName}\"\n";
                if (openFile)
                {
                    inputPath = dataPath;
                    setup += "Open \"data.bin\" For Input As #1\n";
                }
            }

            var statement = expression.EndsWith(" = \"ZZ\"", StringComparison.Ordinal);
            var result = statement ? "s" : "r";
            var action = statement ? expression : $"r = {expression}";
            var program = setup + $$"""
                Dim nul As Variant, emp As Variant, r As Variant, s As String
                nul = Null
                s = "abcdef"
                On Error Resume Next
                {{action}}
                Debug.Print Err.Number
                Debug.Print TypeName({{result}})
                If Not IsNull({{result}}) And Not IsError({{result}}) Then Debug.Print CStr({{result}})
                """ + "\n";

            if (expected == "Refused #742")
            {
                var refused = () => Run(program);
                (await refused.Should().ThrowAsync<NotImplementedException>()).WithMessage("*Replace$*#742*");
                return;
            }

            if (inputPath is not null)
            {
                var vb = new BasicInterpreter(new MockStdLib(debug, written, dialogs, SettingsStore), context, rootEnv,
                    program, compilationConstants: Compilation);
                try { await vb.Execute(); }
                finally { vb.BuiltIns.Files.CloseAll(); }

                // Linux lets the folder be deleted even while its file is open.
                using var released = File.Open(inputPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            }
            else
            {
                await Run(program);
            }

            var error = expected.StartsWith("Err ", StringComparison.Ordinal)
                ? long.Parse(expected.AsSpan(4), CultureInfo.InvariantCulture) : 0L;
            debug[0].Should().Be(new Vb6Value(error), "Err.Number for {0}", expression);
            if (error != 0) return;

            var type = expected.Split(' ')[0];
            debug[1].Value.Should().Be(type, "TypeName for {0}", expression);
            if (type is "Null" or "Error") return;

            var expectedText = expected[(type.Length + 2)..^1];
            var actualText = debug[2].Value.Should().BeOfType<string>().Subject;
            switch (expectedText)
            {
                case "the time":
                    actualText.Should().MatchRegex(@"\A[0-9]{2}:[0-9]{2}:[0-9]{2}\z");
                    break;
                case "the date as mm-dd-yyyy":
                    actualText.Should().MatchRegex(@"\A[0-9]{2}-[0-9]{2}-[0-9]{4}\z");
                    break;
                default:
                    actualText.Should().Be(expectedText.Replace("<Chr(0)>", "\0").Replace("<0>", "\0").Replace("<-1>", "\uFFFF"));
                    break;
            }
        }
        finally
        {
            folder?.Delete(recursive: true);
        }
    }
}
