using System;
using System.Linq;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>Name and Size of a <c>New StdFont</c>, set and read back. VB6 SP6 on Windows 10 at 96 dpi, native and p-code alike, 2026-12-31 (#4926).</summary>
public class StdFontNameAndSizeTests : BaseVBTestFixture
{
    // What's assigned, and then Name | Size | Charset | Weight Bold, or the first three.
    private const string Names = """
        Size = 0.75 => Arial | 1.5 | 0
        Size = 1.5 => Small Fonts | 2.25 | 0
        Size = 2.25 => Small Fonts | 2.25 | 0
        Size = 3 => Small Fonts | 3 | 0
        Size = 3.75 => Small Fonts | 3.75 | 0
        Size = 4.5 => Arial | 4.5 | 0
        Size = 5.25 => Small Fonts | 5.25 | 0
        Size = 6 => Small Fonts | 6 | 0
        Size = 6.75 => Small Fonts | 6.75 | 0
        Size = 7.5 => Small Fonts | 7.5 | 0
        Size = 8.25 => MS Sans Serif | 8.25 | 0
        Size = 9 => Arial | 9 | 0
        Size = 9.75 => MS Sans Serif | 9.75 | 0
        Size = 10.5 => Arial | 10.5 | 0
        Size = 11.25 => Arial | 11.25 | 0
        Size = 12 => MS Sans Serif | 12 | 0
        Size = 12.75 => Arial | 12.75 | 0
        Size = 13.5 => MS Sans Serif | 13.5 | 0
        Size = 14.25 => Arial | 14.25 | 0
        Size = 15 => MS Sans Serif | 15 | 0
        Size = 15.75 => Arial | 15.75 | 0
        Size = 16.5 => Arial | 16.5 | 0
        Size = 17.25 => MS Sans Serif | 17.25 | 0
        Size = 18 => MS Sans Serif | 18 | 0
        Size = 18.75 => Arial | 18.75 | 0
        Size = 19.5 => Arial | 19.5 | 0
        Size = 20.25 => Arial | 20.25 | 0
        Size = 21 => Arial | 21 | 0
        Size = 21.75 => Arial | 21.75 | 0
        Size = 22.5 => MS Sans Serif | 22.5 | 0
        Size = 23.25 => Arial | 23.25 | 0
        Size = 24 => MS Sans Serif | 24 | 0
        Size = 24.75 => Arial | 24.75 | 0
        Size = 25.5 => Arial | 25.5 | 0
        Size = 26.25 => Arial | 26.25 | 0
        Size = 27 => Arial | 27 | 0
        Size = 27.75 => Arial | 27.75 | 0
        Size = 28.5 => Arial | 28.5 | 0
        Size = 29.25 => Arial | 29.25 | 0
        Size = 30 => MS Sans Serif | 30 | 0
        Size = 30.75 => Arial | 30.75 | 0
        Size = 31.5 => Arial | 31.5 | 0
        Size = 32.25 => Arial | 32.25 | 0
        Size = 33 => Arial | 33 | 0
        Size = 33.75 => Arial | 33.75 | 0
        Size = 34.5 => Arial | 34.5 | 0
        Size = 35.25 => Arial | 35.25 | 0
        Size = 36 => Arial | 36 | 0
        Size = 36.75 => Arial | 36.75 | 0
        Size = 37.5 => Arial | 37.5 | 0
        Size = 38.25 => Arial | 38.25 | 0
        Size = 39 => Arial | 39 | 0
        Size = 39.75 => Arial | 39.75 | 0
        Size = 40.5 => Arial | 40.5 | 0
        Size = 41.25 => Arial | 41.25 | 0
        Size = 42 => Arial | 42 | 0
        Size = 42.75 => Arial | 42.75 | 0
        Size = 43.5 => Arial | 43.5 | 0
        Size = 44.25 => Arial | 44.25 | 0
        Size = 45 => Arial | 45 | 0
        Size = 48 => Arial | 48 | 0
        Size = 54 => Arial | 54 | 0
        Size = 60 => Arial | 60 | 0
        Size = 72 => Arial | 72 | 0
        Size = 96 => Arial | 96 | 0
        Name = "Arial" => Arial | 8.25 | 0 | 400 False
        Size = 12; Name = "Arial" => Arial | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Arial" => Arial | 14.25 | 0 | 700 True
        Name = "Arial Black" => Arial Black | 8.25 | 0 | 900 True
        Size = 12; Name = "Arial Black" => Arial Black | 12 | 0 | 900 True
        Bold = True: Size = 14; Name = "Arial Black" => Arial Black | 14.25 | 0 | 900 True
        Name = "Calibri" => Calibri | 8.25 | 0 | 400 False
        Size = 12; Name = "Calibri" => Calibri | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Calibri" => Calibri | 14.25 | 0 | 700 True
        Name = "Cambria" => Cambria | 8.25 | 0 | 400 False
        Size = 12; Name = "Cambria" => Cambria | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Cambria" => Cambria | 14.25 | 0 | 700 True
        Name = "Comic Sans MS" => Comic Sans MS | 8.25 | 0 | 400 False
        Size = 12; Name = "Comic Sans MS" => Comic Sans MS | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Comic Sans MS" => Comic Sans MS | 14.25 | 0 | 700 True
        Name = "Consolas" => Consolas | 8.25 | 0 | 400 False
        Size = 12; Name = "Consolas" => Consolas | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Consolas" => Consolas | 14.25 | 0 | 700 True
        Name = "Courier" => Courier | 9.75 | 0 | 400 False
        Size = 12; Name = "Courier" => Courier | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Courier" => Courier | 12 | 0 | 700 True
        Name = "Courier New" => Courier New | 8.25 | 0 | 400 False
        Size = 12; Name = "Courier New" => Courier New | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Courier New" => Courier New | 14.25 | 0 | 700 True
        Name = "Fixedsys" => Fixedsys | 9 | 0 | 400 False
        Size = 12; Name = "Fixedsys" => Fixedsys | 9 | 0 | 400 False
        Bold = True: Size = 14; Name = "Fixedsys" => Fixedsys | 9 | 0 | 700 True
        Name = "Georgia" => Georgia | 8.25 | 0 | 400 False
        Size = 12; Name = "Georgia" => Georgia | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Georgia" => Georgia | 14.25 | 0 | 700 True
        Name = "Impact" => Impact | 8.25 | 0 | 400 False
        Size = 12; Name = "Impact" => Impact | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Impact" => Impact | 14.25 | 0 | 700 True
        Name = "Lucida Console" => Lucida Console | 8.25 | 0 | 400 False
        Size = 12; Name = "Lucida Console" => Lucida Console | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Lucida Console" => Lucida Console | 14.25 | 0 | 700 True
        Name = "Microsoft Sans Serif" => Microsoft Sans Serif | 8.25 | 0 | 400 False
        Size = 12; Name = "Microsoft Sans Serif" => Microsoft Sans Serif | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Microsoft Sans Serif" => Microsoft Sans Serif | 14.25 | 0 | 700 True
        Name = "MS Sans Serif" => MS Sans Serif | 8.25 | 0 | 400 False
        Size = 12; Name = "MS Sans Serif" => MS Sans Serif | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "MS Sans Serif" => MS Sans Serif | 13.5 | 0 | 700 True
        Name = "MS Serif" => MS Serif | 8.25 | 0 | 400 False
        Size = 12; Name = "MS Serif" => MS Serif | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "MS Serif" => MS Serif | 13.5 | 0 | 700 True
        Name = "MS Shell Dlg" => MS Shell Dlg | 8.25 | 0 | 400 False
        Size = 12; Name = "MS Shell Dlg" => MS Shell Dlg | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "MS Shell Dlg" => MS Shell Dlg | 14.25 | 0 | 700 True
        Name = "Segoe UI" => Segoe UI | 8.25 | 0 | 400 False
        Size = 12; Name = "Segoe UI" => Segoe UI | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Segoe UI" => Segoe UI | 14.25 | 0 | 700 True
        Name = "Small Fonts" => Small Fonts | 8.25 | 0 | 400 False
        Size = 12; Name = "Small Fonts" => Small Fonts | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Small Fonts" => Small Fonts | 13.5 | 0 | 700 True
        Name = "Symbol" => Symbol | 8.25 | 2 | 400 False
        Size = 12; Name = "Symbol" => Symbol | 12 | 2 | 400 False
        Bold = True: Size = 14; Name = "Symbol" => Symbol | 14.25 | 2 | 700 True
        Name = "System" => System | 9.75 | 0 | 700 True
        Size = 12; Name = "System" => System | 9.75 | 0 | 700 True
        Bold = True: Size = 14; Name = "System" => System | 9.75 | 0 | 700 True
        Name = "Tahoma" => Tahoma | 8.25 | 0 | 400 False
        Size = 12; Name = "Tahoma" => Tahoma | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Tahoma" => Tahoma | 14.25 | 0 | 700 True
        Name = "Terminal" => Terminal | 6 | 255 | 700 True
        Size = 12; Name = "Terminal" => Terminal | 12 | 255 | 400 False
        Bold = True: Size = 14; Name = "Terminal" => Terminal | 13.5 | 255 | 700 True
        Name = "Times New Roman" => Times New Roman | 8.25 | 0 | 400 False
        Size = 12; Name = "Times New Roman" => Times New Roman | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Times New Roman" => Times New Roman | 14.25 | 0 | 700 True
        Name = "Trebuchet MS" => Trebuchet MS | 8.25 | 0 | 400 False
        Size = 12; Name = "Trebuchet MS" => Trebuchet MS | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Trebuchet MS" => Trebuchet MS | 14.25 | 0 | 700 True
        Name = "Verdana" => Verdana | 8.25 | 0 | 400 False
        Size = 12; Name = "Verdana" => Verdana | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "Verdana" => Verdana | 14.25 | 0 | 700 True
        Name = "Webdings" => Webdings | 8.25 | 2 | 400 False
        Size = 12; Name = "Webdings" => Webdings | 12 | 2 | 400 False
        Bold = True: Size = 14; Name = "Webdings" => Webdings | 14.25 | 2 | 700 True
        Name = "Wingdings" => Wingdings | 8.25 | 2 | 400 False
        Size = 12; Name = "Wingdings" => Wingdings | 12 | 2 | 400 False
        Bold = True: Size = 14; Name = "Wingdings" => Wingdings | 14.25 | 2 | 700 True
        Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Size = 12; Name = "No Such Font" => MS Sans Serif | 12 | 0 | 400 False
        Bold = True: Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Courier"; Size = 6 => Courier | 9.75 | 0 | 400 False
        Name = "Courier"; Size = 9 => Courier | 9.75 | 0 | 400 False
        Name = "Courier"; Size = 11 => Courier | 9.75 | 0 | 400 False
        Name = "Courier"; Size = 14 => Courier | 12 | 0 | 400 False
        Name = "Courier"; Size = 20 => Courier | 19.5 | 0 | 400 False
        Name = "Courier"; Size = 26 => Courier | 24 | 0 | 400 False
        Name = "Courier"; Size = 40 => Courier | 39 | 0 | 400 False
        Name = "System"; Size = 6 => System | 9.75 | 0 | 700 True
        Name = "System"; Size = 9 => System | 9.75 | 0 | 700 True
        Name = "System"; Size = 11 => System | 9.75 | 0 | 700 True
        Name = "System"; Size = 14 => System | 9.75 | 0 | 700 True
        Name = "System"; Size = 20 => System | 19.5 | 0 | 700 True
        Name = "System"; Size = 26 => System | 19.5 | 0 | 700 True
        Name = "System"; Size = 40 => System | 39 | 0 | 700 True
        Name = "Fixedsys"; Size = 6 => Fixedsys | 9 | 0 | 400 False
        Name = "Fixedsys"; Size = 9 => Fixedsys | 9 | 0 | 400 False
        Name = "Fixedsys"; Size = 11 => Fixedsys | 9 | 0 | 400 False
        Name = "Fixedsys"; Size = 14 => Fixedsys | 9 | 0 | 400 False
        Name = "Fixedsys"; Size = 20 => Fixedsys | 18 | 0 | 400 False
        Name = "Fixedsys"; Size = 26 => Fixedsys | 27 | 0 | 400 False
        Name = "Fixedsys"; Size = 40 => Fixedsys | 36 | 0 | 400 False
        Name = "Terminal"; Size = 6 => Terminal | 6 | 255 | 700 True
        Name = "Terminal"; Size = 9 => Terminal | 9 | 255 | 400 False
        Name = "Terminal"; Size = 11 => Terminal | 9 | 255 | 400 False
        Name = "Terminal"; Size = 14 => Terminal | 13.5 | 255 | 400 False
        Name = "Terminal"; Size = 20 => Terminal | 18 | 255 | 400 False
        Name = "Terminal"; Size = 26 => Terminal | 24 | 255 | 400 False
        Name = "Terminal"; Size = 40 => Terminal | 40.5 | 255 | 400 False
        Name = "MS Serif"; Size = 6 => MS Serif | 6 | 0 | 400 False
        Name = "MS Serif"; Size = 9 => MS Serif | 8.25 | 0 | 400 False
        Name = "MS Serif"; Size = 11 => MS Serif | 9.75 | 0 | 400 False
        Name = "MS Serif"; Size = 14 => MS Serif | 13.5 | 0 | 400 False
        Name = "MS Serif"; Size = 20 => MS Serif | 20.25 | 0 | 400 False
        Name = "MS Serif"; Size = 26 => MS Serif | 24 | 0 | 400 False
        Name = "MS Serif"; Size = 40 => MS Serif | 39 | 0 | 400 False
        Name = "Small Fonts"; Size = 6 => Small Fonts | 6 | 0 | 400 False
        Name = "Small Fonts"; Size = 9 => Small Fonts | 8.25 | 0 | 400 False
        Name = "Small Fonts"; Size = 11 => Small Fonts | 10.5 | 0 | 400 False
        Name = "Small Fonts"; Size = 14 => Small Fonts | 13.5 | 0 | 400 False
        Name = "Small Fonts"; Size = 20 => Small Fonts | 20.25 | 0 | 400 False
        Name = "Small Fonts"; Size = 26 => Small Fonts | 24.75 | 0 | 400 False
        Name = "Small Fonts"; Size = 40 => Small Fonts | 37.5 | 0 | 400 False
        Name = "Times New Roman"; Size = 6 => Times New Roman | 6 | 0 | 400 False
        Name = "Times New Roman"; Size = 9 => Times New Roman | 9 | 0 | 400 False
        Name = "Times New Roman"; Size = 11 => Times New Roman | 11.25 | 0 | 400 False
        Name = "Times New Roman"; Size = 14 => Times New Roman | 14.25 | 0 | 400 False
        Name = "Times New Roman"; Size = 20 => Times New Roman | 20.25 | 0 | 400 False
        Name = "Times New Roman"; Size = 26 => Times New Roman | 26.25 | 0 | 400 False
        Name = "Times New Roman"; Size = 40 => Times New Roman | 39.75 | 0 | 400 False
        Name = "Verdana"; Size = 6 => Verdana | 6 | 0 | 400 False
        Name = "Verdana"; Size = 9 => Verdana | 9 | 0 | 400 False
        Name = "Verdana"; Size = 11 => Verdana | 11.25 | 0 | 400 False
        Name = "Verdana"; Size = 14 => Verdana | 14.25 | 0 | 400 False
        Name = "Verdana"; Size = 20 => Verdana | 20.25 | 0 | 400 False
        Name = "Verdana"; Size = 26 => Verdana | 26.25 | 0 | 400 False
        Name = "Verdana"; Size = 40 => Verdana | 39.75 | 0 | 400 False
        """;

    // The same for a name that comes after another, and isn't there in most rows.
    private const string NameAfterName = """
        Name = "Verdana"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "Verdana"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "Verdana"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "Verdana"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "Verdana"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "Verdana"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Verdana"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Courier New"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "Courier New"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "Courier New"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "Courier New"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "Courier New"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "Courier New"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Courier New"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Courier"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "Courier"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "Courier"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "Courier"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "Courier"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "Courier"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Courier"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "System"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "System"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "System"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "System"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "System"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "System"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "System"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Terminal"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "Terminal"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "Terminal"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "Terminal"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "Terminal"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "Terminal"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Terminal"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Wingdings"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "Wingdings"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "Wingdings"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "Wingdings"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "Wingdings"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "Wingdings"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Wingdings"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Arial Black"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "Arial Black"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "Arial Black"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "Arial Black"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "Arial Black"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "Arial Black"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Arial Black"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "MS Serif"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "MS Serif"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "MS Serif"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "MS Serif"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "MS Serif"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "MS Serif"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "MS Serif"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Small Fonts"; Name = "No Such Font" => MS Sans Serif | 8.25 | 0 | 400 False
        Bold = True; Name = "Small Fonts"; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Name = "Small Fonts"; Bold = True; Name = "No Such Font" => Arial | 8.25 | 0 | 700 True
        Size = 14; Name = "Small Fonts"; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Name = "Small Fonts"; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 400 False
        Bold = True; Size = 14; Name = "Small Fonts"; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "Small Fonts"; Bold = True; Size = 14; Name = "No Such Font" => Arial | 14.25 | 0 | 700 True
        Name = "No Such Font"; Size = 14 => Arial | 14.25 | 0 | 400 False
        Name = "No Such Font"; Size = 18 => MS Sans Serif | 18 | 0 | 400 False
        Name = "No Such Font"; Bold = True => Arial | 8.25 | 0 | 700 True
        Name = "Verdana"; Name = "No Such Font"; Size = 14 => Arial | 14.25 | 0 | 400 False
        Name = "Verdana"; Name = "" => MS Sans Serif | 8.25 | 0 | 400 False
        Name = "Verdana"; Size = 14; Name = "No Such Font"; Size = 12 => MS Sans Serif | 12 | 0 | 400 False
        Name = "Wingdings"; Name = "Arial" => Arial | 8.25 | 0 | 400 False
        Name = "System"; Name = "Arial" => Arial | 8.25 | 0 | 400 False
        Name = "Terminal"; Name = "Arial" => Arial | 8.25 | 0 | 400 False
        Name = "Courier"; Name = "Arial" => Arial | 8.25 | 0 | 400 False
        Name = "Arial Black"; Name = "Arial" => Arial | 8.25 | 0 | 400 False
        Size = 14; Name = "Courier"; Name = "Arial" => Arial | 14.25 | 0 | 400 False
        """;

    // What's assigned, and then the error's number and Size.
    private const string Sizes = """
        Size = 1 => 0 1.5
        Size = 2 => 0 2.25
        Size = 6 => 0 6
        Size = 7 => 0 6.75
        Size = 8 => 0 8.25
        Size = 8.25 => 0 8.25
        Size = 9 => 0 9
        Size = 9.75 => 0 9.75
        Size = 10 => 0 9.75
        Size = 11 => 0 11.25
        Size = 12 => 0 12
        Size = 13 => 0 12.75
        Size = 14 => 0 14.25
        Size = 14.25 => 0 14.25
        Size = 16 => 0 15.75
        Size = 18 => 0 18
        Size = 20 => 0 20.25
        Size = 22 => 0 21.75
        Size = 24 => 0 24
        Size = 26 => 0 26.25
        Size = 28 => 0 27.75
        Size = 30 => 0 30
        Size = 36 => 0 36
        Size = 48 => 0 48
        Size = 72 => 0 72
        Size = 100 => 0 99.75
        Size = 200 => 0 200.25
        Size = 1000 => 0 999.75
        Size = 0 => 380 8.25
        Size = -8 => 380 8.25
        Size = 0.5 => 0 1.5
        Size = 8.4 => 0 8.25
        Size = "24" => 0 24
        Size = "a" => 13 8.25
        Size = 2160 => 0 2160
        Size = 3000 => 0 3000
        Name = "Arial"; Size = 1 => 0 1.5
        Name = "Arial"; Size = 2 => 0 2.25
        Name = "Arial"; Size = 6 => 0 6
        Name = "Arial"; Size = 7 => 0 6.75
        Name = "Arial"; Size = 8 => 0 8.25
        Name = "Arial"; Size = 8.25 => 0 8.25
        Name = "Arial"; Size = 9 => 0 9
        Name = "Arial"; Size = 9.75 => 0 9.75
        Name = "Arial"; Size = 10 => 0 9.75
        Name = "Arial"; Size = 11 => 0 11.25
        Name = "Arial"; Size = 12 => 0 12
        Name = "Arial"; Size = 13 => 0 12.75
        Name = "Arial"; Size = 14 => 0 14.25
        Name = "Arial"; Size = 14.25 => 0 14.25
        Name = "Arial"; Size = 16 => 0 15.75
        Name = "Arial"; Size = 18 => 0 18
        Name = "Arial"; Size = 20 => 0 20.25
        Name = "Arial"; Size = 22 => 0 21.75
        Name = "Arial"; Size = 24 => 0 24
        Name = "Arial"; Size = 26 => 0 26.25
        Name = "Arial"; Size = 28 => 0 27.75
        Name = "Arial"; Size = 30 => 0 30
        Name = "Arial"; Size = 36 => 0 36
        Name = "Arial"; Size = 48 => 0 48
        Name = "Arial"; Size = 72 => 0 72
        Name = "Arial"; Size = 100 => 0 99.75
        Name = "Arial"; Size = 200 => 0 200.25
        Name = "Arial"; Size = 1000 => 0 999.75
        Name = "Arial"; Size = 0 => 380 8.25
        Name = "Arial"; Size = -8 => 380 8.25
        Name = "Arial"; Size = 0.5 => 0 1.5
        Name = "Arial"; Size = 8.4 => 0 8.25
        Name = "Arial"; Size = "24" => 0 24
        Name = "Arial"; Size = "a" => 13 8.25
        Name = "Arial"; Size = 2160 => 0 2160
        Name = "Arial"; Size = 3000 => 0 3000
        Name = "MS Sans Serif"; Size = 1 => 0 8.25
        Name = "MS Sans Serif"; Size = 2 => 0 8.25
        Name = "MS Sans Serif"; Size = 6 => 0 8.25
        Name = "MS Sans Serif"; Size = 7 => 0 8.25
        Name = "MS Sans Serif"; Size = 8 => 0 8.25
        Name = "MS Sans Serif"; Size = 8.25 => 0 8.25
        Name = "MS Sans Serif"; Size = 9 => 0 8.25
        Name = "MS Sans Serif"; Size = 9.75 => 0 9.75
        Name = "MS Sans Serif"; Size = 10 => 0 9.75
        Name = "MS Sans Serif"; Size = 11 => 0 9.75
        Name = "MS Sans Serif"; Size = 12 => 0 12
        Name = "MS Sans Serif"; Size = 13 => 0 12
        Name = "MS Sans Serif"; Size = 14 => 0 13.5
        Name = "MS Sans Serif"; Size = 14.25 => 0 13.5
        Name = "MS Sans Serif"; Size = 16 => 0 15
        Name = "MS Sans Serif"; Size = 18 => 0 18
        Name = "MS Sans Serif"; Size = 20 => 0 19.5
        Name = "MS Sans Serif"; Size = 22 => 0 19.5
        Name = "MS Sans Serif"; Size = 24 => 0 24
        Name = "MS Sans Serif"; Size = 26 => 0 24
        Name = "MS Sans Serif"; Size = 28 => 0 27
        Name = "MS Sans Serif"; Size = 30 => 0 30
        Name = "MS Sans Serif"; Size = 36 => 0 36
        Name = "MS Sans Serif"; Size = 48 => 0 48
        Name = "MS Sans Serif"; Size = 72 => 0 72
        Name = "MS Sans Serif"; Size = 100 => 0 96
        Name = "MS Sans Serif"; Size = 200 => 0 192
        Name = "MS Sans Serif"; Size = 1000 => 0 999.75
        Name = "MS Sans Serif"; Size = 0 => 380 8.25
        Name = "MS Sans Serif"; Size = -8 => 380 8.25
        Name = "MS Sans Serif"; Size = 0.5 => 0 8.25
        Name = "MS Sans Serif"; Size = 8.4 => 0 8.25
        Name = "MS Sans Serif"; Size = "24" => 0 24
        Name = "MS Sans Serif"; Size = "a" => 13 8.25
        Name = "MS Sans Serif"; Size = 2160 => 0 2160
        Name = "MS Sans Serif"; Size = 3000 => 0 3000
        Name = "Courier New"; Size = 1 => 0 1.5
        Name = "Courier New"; Size = 2 => 0 2.25
        Name = "Courier New"; Size = 6 => 0 6
        Name = "Courier New"; Size = 7 => 0 6.75
        Name = "Courier New"; Size = 8 => 0 8.25
        Name = "Courier New"; Size = 8.25 => 0 8.25
        Name = "Courier New"; Size = 9 => 0 9
        Name = "Courier New"; Size = 9.75 => 0 9.75
        Name = "Courier New"; Size = 10 => 0 9.75
        Name = "Courier New"; Size = 11 => 0 11.25
        Name = "Courier New"; Size = 12 => 0 12
        Name = "Courier New"; Size = 13 => 0 12.75
        Name = "Courier New"; Size = 14 => 0 14.25
        Name = "Courier New"; Size = 14.25 => 0 14.25
        Name = "Courier New"; Size = 16 => 0 15.75
        Name = "Courier New"; Size = 18 => 0 18
        Name = "Courier New"; Size = 20 => 0 20.25
        Name = "Courier New"; Size = 22 => 0 21.75
        Name = "Courier New"; Size = 24 => 0 24
        Name = "Courier New"; Size = 26 => 0 26.25
        Name = "Courier New"; Size = 28 => 0 27.75
        Name = "Courier New"; Size = 30 => 0 30
        Name = "Courier New"; Size = 36 => 0 36
        Name = "Courier New"; Size = 48 => 0 48
        Name = "Courier New"; Size = 72 => 0 72
        Name = "Courier New"; Size = 100 => 0 99.75
        Name = "Courier New"; Size = 200 => 0 200.25
        Name = "Courier New"; Size = 1000 => 0 999.75
        Name = "Courier New"; Size = 0 => 380 8.25
        Name = "Courier New"; Size = -8 => 380 8.25
        Name = "Courier New"; Size = 0.5 => 0 1.5
        Name = "Courier New"; Size = 8.4 => 0 8.25
        Name = "Courier New"; Size = "24" => 0 24
        Name = "Courier New"; Size = "a" => 13 8.25
        Name = "Courier New"; Size = 2160 => 0 2160
        Name = "Courier New"; Size = 3000 => 0 3000
        Name = "Tahoma"; Size = 1 => 0 1.5
        Name = "Tahoma"; Size = 2 => 0 2.25
        Name = "Tahoma"; Size = 6 => 0 6
        Name = "Tahoma"; Size = 7 => 0 6.75
        Name = "Tahoma"; Size = 8 => 0 8.25
        Name = "Tahoma"; Size = 8.25 => 0 8.25
        Name = "Tahoma"; Size = 9 => 0 9
        Name = "Tahoma"; Size = 9.75 => 0 9.75
        Name = "Tahoma"; Size = 10 => 0 9.75
        Name = "Tahoma"; Size = 11 => 0 11.25
        Name = "Tahoma"; Size = 12 => 0 12
        Name = "Tahoma"; Size = 13 => 0 12.75
        Name = "Tahoma"; Size = 14 => 0 14.25
        Name = "Tahoma"; Size = 14.25 => 0 14.25
        Name = "Tahoma"; Size = 16 => 0 15.75
        Name = "Tahoma"; Size = 18 => 0 18
        Name = "Tahoma"; Size = 20 => 0 20.25
        Name = "Tahoma"; Size = 22 => 0 21.75
        Name = "Tahoma"; Size = 24 => 0 24
        Name = "Tahoma"; Size = 26 => 0 26.25
        Name = "Tahoma"; Size = 28 => 0 27.75
        Name = "Tahoma"; Size = 30 => 0 30
        Name = "Tahoma"; Size = 36 => 0 36
        Name = "Tahoma"; Size = 48 => 0 48
        Name = "Tahoma"; Size = 72 => 0 72
        Name = "Tahoma"; Size = 100 => 0 99.75
        Name = "Tahoma"; Size = 200 => 0 200.25
        Name = "Tahoma"; Size = 1000 => 0 999.75
        Name = "Tahoma"; Size = 0 => 380 8.25
        Name = "Tahoma"; Size = -8 => 380 8.25
        Name = "Tahoma"; Size = 0.5 => 0 1.5
        Name = "Tahoma"; Size = 8.4 => 0 8.25
        Name = "Tahoma"; Size = "24" => 0 24
        Name = "Tahoma"; Size = "a" => 13 8.25
        Name = "Tahoma"; Size = 2160 => 0 2160
        Name = "Tahoma"; Size = 3000 => 0 3000
        """;

    [Fact]
    public Task Names_and_the_sizes_and_weights_that_come_with_them() =>
        Check(Names, "f.Name & \" | \" & f.Size & \" | \" & f.Charset & \" | \" & f.Weight & \" \" & f.Bold");

    [Fact]
    public Task Sizes_by_the_font() => Check(Sizes, "Err.Number & \" \" & f.Size");

    // The size that was asked for stays, whatever the last font made of it.
    [Fact]
    public Task One_name_after_another() => Check(NameAfterName, "f.Name & \" | \" & f.Size & \" | \" & f.Charset & \" | \" & f.Weight & \" \" & f.Bold");

    // Not measured, but Name takes a String, and none of these is a font's name. True, 5 and 5.5 were measured.
    [Fact]
    public Task A_number_or_a_date_is_a_name_that_isnt_there() => Check("""
        Name = CByte(5) => MS Sans Serif 8.25
        Name = CLng(5) => MS Sans Serif 8.25
        Name = CSng(5) => MS Sans Serif 8.25
        Name = CCur(5) => MS Sans Serif 8.25
        Name = CDec(1) => MS Sans Serif 8.25
        Name = #1/2/1900# => MS Sans Serif 8.25
        Name = "True" => MS Sans Serif 8.25
        Name = "aRiAl" => Arial 8.25
        """, "f.Name & \" \" & f.Size");

    private async Task Check(string table, string read)
    {
        var wrong = new List<string>();
        foreach (var row in table.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var (assignments, expected) = (row.Split(" => ")[0].Trim(), row.Split(" => ")[1].Trim());
            debug.Clear();
            await Run("Dim f As StdFont\nSet f = New StdFont\nOn Error Resume Next\n"
                + string.Concat(assignments.Split("; ").SelectMany(part => part.Split(": ")).Select(one => "f." + one + "\n")) + "Debug.Print " + read);
            var answer = debug.Single().Value?.ToString() ?? "";
            if (answer != expected && !answer.StartsWith(expected + " |", StringComparison.Ordinal))
                wrong.Add($"{assignments}: {answer}, and in VB6 {expected}");
        }

        wrong.Should().BeEmpty();
    }
}
