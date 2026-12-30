using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #790, 2026-12-30: vb6.exe SP6, native and p-code. The library-control rows in the issue and the
// t_dfl probe cover the spelling of each Let, the values, and the types of the results.
public class LibraryControlDefaultMemberTests
{
    private static readonly (string Name, string? Property, string Given, string Type, string Sum)[] Controls =
    [
        ("ProgressBar", "Value", "20", "Single", "21!"),
        ("Slider", "Value", "4", "Long", "5&"),
        ("UpDown", "Value", "3", "Long", "4&"),
        ("FlatScrollBar", "Value", "3", "Integer", "4"),
        ("MSFlexGrid", "Text", "\"abc\"", "String", ""),
        ("MonthView", "Value", "#1/2/2003#", "Date", "#1/3/2003#"),
        ("DTPicker", "Value", "#1/2/2003#", "Date", "#1/3/2003#"),
        ("RichTextBox", "Text", "\"abc\"", "String", ""),
        ("MaskEdBox", "Text", "\"abc\"", "String", ""),
        ("SSTab", "Tab", "3", "Integer", "1"),
        ("StatusBar", null, "\"abc\"", "", ""),
        ("Toolbar", null, "5", "", ""),
        ("TabStrip", null, "1", "", ""),
        ("ListView", null, "1", "", ""),
        ("TreeView", null, "1", "", ""),
    ];

    private static readonly string[] Writes =
    [
        "F.Ctl = v",
        "Dim o As Object: Set o = F: o.Ctl = v",
        "With F: .Ctl = v: End With",
        "F.PutBare",
        "F.PutMe",
        "Dim x As Object: Set x = F.Ctl: x = v",
        "Dim x As CONTROL_CLASS: Set x = F.Ctl: x = v",
        "Dim x As Control: Set x = F.Ctl: x = v",
        "Dim a(2) As Object: Set a(1) = F.Ctl: a(1) = v",
        "Dim x As Object: For Each x In F.Controls: If x Is F.Ctl Then x = v\nNext",
        "F!Ctl = v",
    ];

    public static TheoryData<string, string> WriteRows => new(
        from control in Controls
        from write in Writes
        select (control.Name, write));

    [AvaloniaTheory]
    [MemberData(nameof(WriteRows))]
    public async Task Writes_through_each_reference(string name, string write)
    {
        var (_, property, given, _, _) = Controls.Single(control => control.Name == name);
        var error = property is null ? 438L : 0L;
        var check = property is null ? "" : $"Debug.Print F.Ctl.{property} = {(name == "SSTab" ? "0" : given)}";
        var values = await Run(name, $"Dim v: v = {given}\n{write.Replace("CONTROL_CLASS", name)}\nDebug.Print Err.Number\n{check}", given);

        if (property is null)
            values.Should().Equal(error);
        else
            values.Should().Equal(error, true);
    }

    private static readonly string[] Reads = ["F.Ctl", "F.Ctl & \"\"", "Len(F.Ctl)", "F.Ctl + 1", "F.ReadBare()"];

    public static TheoryData<string, string> ReadRows => new(
        from control in Controls
        from read in Reads
        // Len of these early-bound defaults fails at VB6 compile time. The interpreter doesn't bind the call.
        where read != "Len(F.Ctl)" || control.Type is "" or "String" || control.Name == "DTPicker"
        select (control.Name, read));

    [AvaloniaTheory]
    [MemberData(nameof(ReadRows))]
    public async Task Reads_where_a_value_is_wanted(string name, string read)
    {
        var (_, property, given, type, sum) = Controls.Single(control => control.Name == name);
        var init = property is null || name == "SSTab" ? "" : $"F.Ctl.{property} = {given}";
        var expected = name switch { "SSTab" => "0", "RichTextBox" => "F.Ctl.TextRTF", _ => given };
        var (answer, answerType) = read switch
        {
            "F.Ctl & \"\"" => ($"CStr({expected})", "String"),
            "Len(F.Ctl)" => (name switch { "RichTextBox" => "114", "DTPicker" => "10", _ => "3" }, "Long"),
            "F.Ctl + 1" => (sum, type),
            _ => (expected, type),
        };
        var error = property is null ? 438L : answer == "" ? 13L : 0L;
        var check = error > 0 ? "" : $"Debug.Print r = {answer}, TypeName(r)";
        var values = await Run(name, $"Dim r\n{init}\nErr.Clear\nr = {read}\nDebug.Print Err.Number\n{check}");

        if (error > 0)
            values.Should().Equal(error);
        else
            values.Should().Equal(0L, true, answerType);
    }

    public static TheoryData<string> CoercionRows => new(Controls.Select(control => control.Name));

    [AvaloniaTheory]
    [MemberData(nameof(CoercionRows))]
    public async Task Coerces_numeric_text_Null_and_Empty(string name)
    {
        var (_, property, given, _, _) = Controls.Single(control => control.Name == name);
        var (text, empty) = name switch
        {
            "MonthView" => ("#1/6/1900#", "#12/30/1899#"),
            "DTPicker" => (given, given),
            "SSTab" => ("0", "0"),
            _ when property == "Text" => ("\"7\"", "\"\""),
            _ => ("7", "0"),
        };
        var setup = property is null || name == "SSTab" ? "" : $"F.Ctl.{property} = {given}";
        string Check(string expected) => property is null ? "" : $"Debug.Print F.Ctl.{property} = {expected}";
        var values = await Run(name, $"""
            {setup}
            Err.Clear
            F.Ctl = "7"
            Debug.Print Err.Number
            {Check(text)}
            Err.Clear
            F.Ctl = Null
            Debug.Print Err.Number
            {Check(text)}
            Err.Clear
            F.Ctl = Empty
            Debug.Print Err.Number
            {Check(empty)}
            """);

        if (property is null)
            values.Should().Equal(438L, 438L, 438L);
        else if (name == "DTPicker")
            values.Should().Equal(380L, true, 35787L, true, 35787L, true);
        else
            values.Should().Equal(0L, true, 94L, true, 0L, true);
    }

    [AvaloniaTheory]
    [InlineData("ProgressBar", "150")]
    [InlineData("UpDown", "11")]
    public async Task The_named_property_checks_its_range(string name, string given) =>
        (await Run(name, $"F.Ctl.Value = 3: F!Ctl = {given}\nDebug.Print Err.Number, F.Ctl.Value = 3"))
        .Should().Equal(380L, true);

    [AvaloniaTheory]
    [InlineData("ProgressBar", 20f)]
    [InlineData("Slider", 4L)]
    public async Task Debug_Print_reads_the_value(string name, object given)
    {
        var values = await Run(name, $"F.Ctl.Value = {given}\nDebug.Print F.Ctl\nDebug.Print F.Ctl & \"%\"");
        values.Should().Equal(given, $"{given}%");
    }

    [AvaloniaTheory]
    [InlineData("Slider")]
    [InlineData("UpDown")]
    [InlineData("FlatScrollBar")]
    public async Task A_default_write_raises_the_named_property_event_once(string name)
    {
        var values = await Run(name, "F.Ctl.Value = 3\nF!Ctl = 4", formCode: """
            Private Sub Ctl_Change()
            Debug.Print Ctl.Value = 3, Ctl.Value = 4
            End Sub
            """);
        values.Should().Equal(true, false, false, true);
    }

    [AvaloniaFact]
    public async Task SSTab_rejects_text_that_is_not_a_number() =>
        (await Run("SSTab", "F!Ctl = \"Tab 1\"\nDebug.Print Err.Number, F.Ctl.Tab"))
        .Should().Equal(13L, (short)0);

    // Whatever the object is, a Variant takes the value and lets go of it (measured, #1493).
    [AvaloniaTheory]
    [MemberData(nameof(CoercionRows))]
    public async Task A_Variant_that_holds_one_takes_the_value(string name) =>
        (await Run(name, "Dim v As Variant: Set v = F.Ctl\nv = 5\nDebug.Print Err.Number, IsObject(v), v"))
        .Should().Equal(0L, false, (short)5);

    [AvaloniaFact]
    public async Task Set_Is_and_a_ByRef_Variant_keep_the_reference() =>
        (await Run("ProgressBar", """
            Dim x As Object: Set x = F.Ctl
            Debug.Print x Is F.Ctl
            Take F.Ctl
            """, moduleCode: """
            Private Sub Take(ByRef v As Variant)
            Debug.Print IsObject(v), TypeName(v)
            End Sub
            """)).Should().Equal(true, true, "ProgressBar");

    [AvaloniaFact]
    public async Task The_default_checks_whether_the_grid_was_removed()
    {
        // #1556 and MembersOfEveryControlTests pin the named access error. A library control cannot be added by Controls.Add here.
        var (_, canvas, context, environment) = ContainerRuntimeHarness.Spawn(Form("MSFlexGrid", "0", ""));
        VBProps.SetRemoved(ContainerRuntimeHarness.Child(canvas, "Ctl"), true);
        var values = await ContainerRuntimeHarness.Run(context, environment, """
            Dim x As Object, v As Variant
            Set x = Ctl
            On Error Resume Next
            v = x
            Debug.Print Err.Number
            Err.Clear
            x = "abc"
            Debug.Print Err.Number
            """);
        values.ConvertAll(value => value.Value).Should().Equal(735L, 735L);
    }

    private static async Task<List<object?>> Run(string name, string code, string given = "0", string formCode = "", string moduleCode = "")
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        var values = await ContainerRuntimeHarness.RunSubMain(Form(name, given, formCode), $$"""
            Sub Main()
            Dim F As Form1
            Set F = New Form1
            On Error Resume Next
            {{code}}
            Unload F
            End Sub
            {{moduleCode}}
            """.ReplaceLineEndings("\r\n"));
        return values.ConvertAll(v => v.Value);
    }

    private static string Form(string name, string given, string formCode)
    {
        var (library, _, reference) = LibraryTypeNameTests.Controls.Single(row => row.Data.Item2 == name).Data;
        return $$"""
            VERSION 5.00
            Object = {{reference}}
            Begin VB.Form Form1
               ClientHeight = 3015
               ClientWidth = 4560
               Begin {{library}}.{{name}} Ctl
                  Height = 375
                  Left = 240
                  Top = 240
                  Width = 2655
               End
            End
            Attribute VB_Name = "Form1"
            Public Sub PutBare()
            Ctl = {{given}}
            End Sub
            Public Sub PutMe()
            Me.Ctl = {{given}}
            End Sub
            Public Function ReadBare() As Variant
            ReadBare = Ctl
            End Function
            {{formCode}}
            """.ReplaceLineEndings("\r\n");
    }
}
