using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using HexIDE.IDE;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code, #1094 groups 1–3.
public class DTPickerRuntimeTests
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight = 3015
           ClientWidth = 4560
           Begin MSComCtl2.DTPicker Picker1
              Left = 120
              Top = 120
              Width = 1500
              Height = 750
              TabIndex = 0
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private static async Task<string[]> Run(string code)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var printed = await ContainerRuntimeHarness.Run(ctx, env, "On Error Resume Next\r\n" + code);
        return printed.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? "").ToArray();
    }



    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Format_preserves_Date_and_time(int format)
    {
        (await Run($"Picker1.Value = #2/3/2001 4:05:06 AM#\r\nPicker1.Format = {format}\r\nDebug.Print TypeName(Picker1.Value), Picker1.Year, Picker1.Month, Picker1.Day, Picker1.Hour, Picker1.Minute, Picker1.Second, TypeName(Picker1.Day)"))
            .Should().Equal("Date", "2001", "2", "3", "4", "5", "6", "Integer");
    }

    // Without a date the picker's default member is Null, and it's treated as any object with such a default is: 94 in the functions and conditions where a
    // plain Null gives Null or counts as False (VB6 SP6, native and p-code, 2026-12-26: 45 forms, and more in NullDefaultMemberTests).
    [AvaloniaTheory]
    [InlineData("Picker1", "Picker1")]
    [InlineData("Dim o As Object\nSet o = Picker1", "o")]
    [InlineData("Dim v As Variant\nSet v = Picker1", "v")]
    [InlineData("", "Picker1.Value")]
    public async Task Where_a_value_is_wanted_without_a_date(string declared, string x)
    {
        var plain = x == "Picker1.Value";
        string[] raising = ["Year(x)", "Month(x)", "Day(x)", "Weekday(x)", "Hour(x)", "Str(x)", "Hex(x)", "String(2, x)", "IIf(x, 1, 2)", "Switch(x, 1, True, 2)"];
        string[] giving = ["x + 1", "x = 1", "Not x", "Trim(x)", "Left(x, 1)", "Len(x)", "Int(x)", "DateAdd(\"d\", 1, x)", "DateDiff(\"d\", x, #1/1/2000#)"];
        string[] refusing = ["CStr(x)", "CDate(x)", "CDbl(x)", "DateValue(x)"];
        string[] conditions = ["If x Then", "If False Then\nElseIf x Then", "Do While x\nExit Do\nLoop\nIf False Then", "Do\nn = n + 1: If n > 1 Then Exit Do\nLoop While x\nIf False Then"];
        string At(string code) => System.Text.RegularExpressions.Regex.Replace(code, @"\bx\b", x);

        var printed = await Run((x == "Picker1" ? "" : declared) + "\nDim r As Variant, n As Long\nPicker1.CheckBox = True\nPicker1.Value = Null\nOn Error Resume Next\n"
            + string.Concat(raising.Concat(giving).Concat(refusing).Select(e => $"r = 0: Err.Clear: r = {At(e)}\nDebug.Print Err.Number & IIf(IsNull(r), \" Null\", \"\")\n"))
            + string.Concat(conditions.Select(c => $"Err.Clear: n = 0\n{At(c)}\nEnd If\nDebug.Print Err.Number & \"\"\n")));

        printed.Should().Equal([.. raising.Select(e => plain ? e.StartsWith("IIf") || e.StartsWith("Switch") ? "0" : "0 Null" : "94"), .. giving.Select(_ => "0 Null"), .. refusing.Select(_ => "94"),
            .. conditions.Select(_ => plain ? "0" : "94")]);
    }

    [AvaloniaFact]
    public async Task Null_and_hidden_date()
    {
        (await Run("""
            Picker1.Value = #2/3/2001 4:05:06 AM#
            Picker1.CheckBox = True
            Picker1.Value = Null
            Debug.Print IsNull(Picker1.Value), IsNull(Picker1.Year), IsNull(Picker1.DayOfWeek)
            Picker1.CheckBox = False
            Debug.Print Picker1.Day, Picker1.Hour
            Picker1.Value = Null
            Debug.Print Err.Number
            """)).Should().Equal("True", "True", "True", "3", "4", "35787");
    }

    [AvaloniaTheory]
    [InlineData("Month = 2", "380")]
    [InlineData("Day = 0", "380")]
    [InlineData("Hour = 24", "380")]
    [InlineData("Minute = 60", "380")]
    [InlineData("DayOfWeek = 8", "380")]
    [InlineData("Value = #1/1/1500#", "35773")]
    [InlineData("Value = \"x\"", "380")]
    [InlineData("hWnd = 1", "383")]
    public async Task Measured_errors(string assignment, string error)
    {
        (await Run($"Picker1.Value = #1/31/2001#\r\nPicker1.{assignment}\r\nDebug.Print Err.Number")).Should().Equal(error);
    }

    [AvaloniaFact]
    public async Task Range_pull_preserves_time_and_boundary_assignment_is_ignored()
    {
        (await Run("""
            Picker1.Value = #2/3/2001 1:02:03 PM#
            Picker1.MaxDate = #2/2/2001#
            Debug.Print Picker1.Day, Picker1.Hour, Picker1.Minute, Picker1.Second
            Picker1.Value = #2/2/2001 2:00:00 PM#
            Debug.Print Err.Number, Picker1.Hour
            Picker1.MinDate = #2/3/2001#
            Debug.Print Err.Number
            """)).Should().Equal("2", "13", "2", "3", "0", "13", "35775");
    }

    [AvaloniaFact]
    public async Task Parts_round_and_move_within_week()
    {
        (await Run("""
            Picker1.Value = #2/3/2001 4:05:06 AM#
            Picker1.Day = 2.5
            Debug.Print Picker1.Day
            Picker1.DayOfWeek = 1
            Debug.Print Picker1.Day, Picker1.DayOfWeek
            Picker1.CustomFormat = "dd MMM yyyy"
            Debug.Print Picker1.Format, Picker1.CustomFormat, Picker1.UpDown
            """)).Should().Equal("2", "28", "1", "1", "dd MMM yyyy", "False");
    }

    [AvaloniaFact]
    public async Task Defaults_and_time_only_Date()
    {
        (await Run("""
            Debug.Print Picker1.Format, Picker1.CheckBox, Picker1.UpDown
            Debug.Print Year(Picker1.MinDate), Month(Picker1.MinDate), Day(Picker1.MinDate)
            Debug.Print Year(Picker1.MaxDate), Month(Picker1.MaxDate), Day(Picker1.MaxDate)
            Picker1.Value = #10:20:30 AM#
            Debug.Print Err.Number
            Picker1.MinDate = #1/1/100#
            Picker1.Value = #10:20:30 AM#
            Debug.Print Picker1.Year, Picker1.Month, Picker1.Day, Picker1.Hour
            """)).Should().Equal("1", "False", "False", "1601", "1", "1", "9999", "12", "31", "0", "1899", "12", "30", "10");
    }

    [AvaloniaFact]
    public async Task String_and_Boolean_dates()
    {
        (await Run("""
            Picker1.Value = "13/1/2001"
            Debug.Print Picker1.Year, Picker1.Month, Picker1.Day
            Picker1.Value = True
            Debug.Print Picker1.Year, Picker1.Month, Picker1.Day
            """)).Should().Equal("2001", "1", "13", "1899", "12", "29");
    }

    [AvaloniaFact]
    public async Task Code_assignments_do_not_raise_Change()
    {
        var (_, recorder, ctx, env) = ContainerRuntimeHarness.Recorded(Form);
        try
        {
            recorder.Calls.Clear();
            await ContainerRuntimeHarness.Run(ctx, env, """
                Picker1.Value = #2/3/2001#
                Picker1.Day = 4
                Picker1.MaxDate = #2/2/2001#
                Picker1.CheckBox = True
                Picker1.Value = Null
                """);
            recorder.Calls.Should().BeEmpty();
        }
        finally
        {
            (Avalonia.Controls.TopLevel.GetTopLevel(recorder) as Avalonia.Controls.Window)?.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("CalendarBackColor", 255)]
    [InlineData("CalendarForeColor", 65280)]
    [InlineData("CalendarTitleBackColor", 16711680)]
    [InlineData("CalendarTitleForeColor", 65535)]
    [InlineData("CalendarTrailingForeColor", 8421504)]
    public async Task Assigned_calendar_colours_read_as_Long(string member, int colour)
    {
        (await Run($"Picker1.{member} = {colour}\r\nDebug.Print Picker1.{member}, TypeName(Picker1.{member})"))
            .Should().Equal(colour.ToString(CultureInfo.InvariantCulture), "Long");
    }

    // docs/vb6-fidelity-oracle/in-box-controls-the-dtpicker.md, object model (native and p-code).
    [AvaloniaTheory]
    [InlineData("CalendarBackColor", -2147483643L)]
    [InlineData("CalendarForeColor", -2147483630L)]
    [InlineData("CalendarTitleBackColor", -2147483633L)]
    [InlineData("CalendarTitleForeColor", -2147483630L)]
    [InlineData("CalendarTrailingForeColor", -2147483631L)]
    public async Task Calendar_defaults_are_system_colour_Longs(string member, long colour)
    {
        (await Run($"Debug.Print Picker1.{member}, TypeName(Picker1.{member})"))
            .Should().Equal(colour.ToString(CultureInfo.InvariantCulture), "Long");
    }

    [AvaloniaFact]
    public async Task Measured_pointer_and_drop_mode_values()
    {
        (await Run("""
            Debug.Print Picker1.MousePointer, Picker1.OLEDropMode
            Picker1.MousePointer = 11
            Picker1.OLEDropMode = 1
            Debug.Print Picker1.MousePointer, Picker1.OLEDropMode
            Picker1.MousePointer = 99
            Debug.Print Picker1.MousePointer
            Picker1.MousePointer = 100
            Debug.Print Err.Number, Picker1.MousePointer
            """)).Should().Equal("0", "0", "11", "1", "99", "380", "99");
    }

    [AvaloniaFact]
    public async Task Default_member_reads_and_writes_Value()
    {
        (await Run("""
            Picker1 = #2/3/2001#
            Dim v As Variant
            v = Picker1
            Debug.Print TypeName(v), Day(v)
            Debug.Print VarType(Picker1)
            """)).Should().Equal("Date", "3", "7");
    }

    [AvaloniaFact]
    public async Task Numeric_dates_preserve_fractional_time()
    {
        (await Run("""
            Picker1.Value = 37000
            Debug.Print Picker1.Year, Picker1.Month, Picker1.Day
            Picker1.Value = 37000.75
            Debug.Print Picker1.Hour
            """)).Should().Equal("2001", "4", "19", "18");
    }

    [AvaloniaFact]
    public async Task Measured_part_conversions_and_range_error()
    {
        (await Run("""
            Picker1.Value = #1/31/2001#
            Picker1.Day = "7"
            Debug.Print Picker1.Day
            Picker1.Year = "x"
            Debug.Print Err.Number
            Err.Clear
            Picker1.Year = Null
            Debug.Print Err.Number
            Err.Clear
            Picker1.Year = 1500
            Debug.Print Err.Number
            """)).Should().Equal("7", "380", "380", "380");
    }

    [AvaloniaFact]
    public async Task Enabled_and_TabStop_default_to_True()
    {
        (await Run("Debug.Print Picker1.Enabled, Picker1.TabStop")).Should().Equal("True", "True");
    }

    [AvaloniaTheory]
    [InlineData("MaxDate = #1/1/1500#", "35774", "A value was specified for the MaxDate property that is lower than the current value of MinDate.")]
    [InlineData("MinDate = #12/31/9999 1:00 PM#", "35775", "A value was specified for the MinDate property that is higher than the current value of MaxDate.")]
    public async Task Range_errors_have_measured_descriptions(string assignment, string number, string description)
    {
        (await Run($"Picker1.{assignment}\r\nDebug.Print Err.Number, Err.Description"))
            .Should().Equal(number, description);
    }

    [AvaloniaFact]
    public async Task Format_is_Long()
    {
        (await Run("Debug.Print TypeName(Picker1.Format)")).Should().Equal("Long");
    }

    [AvaloniaFact]
    public void Minimal_carried_picker_runs_but_cannot_hold_controls()
    {
        HexIDE.Runtime.Serialization.FormDeserializer.RunsWhenCarried("MSComCtl2.DTPicker", false, false).Should().BeTrue();
        HexIDE.Runtime.Serialization.FormDeserializer.RunsWhenCarried("MSComCtl2.DTPicker", true, false).Should().BeFalse();

        var (_, canvas, _, _) = ContainerRuntimeHarness.Spawn(Form);
        var picker = canvas.Children.OfType<VBDTPicker>().Should().ContainSingle().Which;
        Canvas.GetLeft(picker).Should().Be(8);
        Canvas.GetTop(picker).Should().Be(8);
        picker.Width.Should().Be(100);
        picker.Height.Should().Be(50);
        KeyboardNavigation.GetTabIndex(picker).Should().Be(0);
    }

    // #6824: exercise the saved block through the runtime loader, before any VB code runs.
    [AvaloniaFact]
    public async Task Saved_custom_format_reads_back()
    {
        var form = WithProperties("CustomFormat = \"dd/MM\"");
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(form);
        var printed = await ContainerRuntimeHarness.Run(context, environment, "Debug.Print Picker1.CustomFormat");
        printed.Should().Equal(new Vb6Value("dd/MM"));
    }

    [AvaloniaFact]
    public async Task A_saved_calendar_system_colour_reads_as_a_decimal_Long()
    {
        // The DTPicker oracle's group 1 Window default and group 3 decimal Long encoding.
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(WithProperties("CalendarBackColor = -2147483643"));
        var printed = await ContainerRuntimeHarness.Run(context, environment, "Debug.Print Picker1.CalendarBackColor");
        printed.Should().Equal(new Vb6Value(-2147483643L));
    }

    [AvaloniaFact]
    public async Task Without_CurrentDate_the_picker_takes_the_load_moment()
    {
        var before = DateTime.Now.AddSeconds(-1);
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(Form);
        var printed = await ContainerRuntimeHarness.Run(context, environment, "Debug.Print Picker1.Value");
        printed.Single().Value.Should().BeOfType<VbDate>().Which.Instant.Should()
            .BeOnOrAfter(before).And.BeOnOrBefore(DateTime.Now.AddSeconds(1));
    }

    // The form opens. Only a program that reads the text, which HexIDE can't, is told so (#9011).
    [AvaloniaFact]
    public async Task A_Tag_in_the_companion_file_is_refused_where_it_is_read()
    {
        var form = Form.Replace("Left = 120", "Tag = $\"Form1.frx\":0000", StringComparison.Ordinal);
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(form, FrxDeserializer.Read([6, 0, 0, 0, .. "ab\r\ncd"u8], form));
        var read = () => ContainerRuntimeHarness.Run(context, environment, "Debug.Print Picker1.Tag");
        await read.Should().ThrowAsync<NotImplementedException>().WithMessage("*Picker1*Tag*");
    }

    [AvaloniaTheory]
    [InlineData("Left", "120")]
    [InlineData("TabIndex", "0")]
    public void Malformed_saved_number_refuses_by_name(string property, string savedValue)
    {
        var form = Form.Replace($"{property} = {savedValue}", $"{property} = \"x\"", StringComparison.Ordinal);
        var load = () => ContainerRuntimeHarness.Spawn(form);

        load.Should().Throw<NotImplementedException>().Which.Message.Should()
            .Be($"Loading Picker1's {property} requires a numeric value (DTPicker).");
    }

    // Low word and the saved Date serial are independent of order (#1094, latest measurements).
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(20447233)]
    [InlineData(110100481)]
    [InlineData(119603201)]
    public async Task Saved_format_low_word_and_current_date_ignore_the_range(int format)
    {
        var form = WithProperties($"MinDate = 47848\nCurrentDate = 40000.25\nFormat = {format}");
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(form);
        var printed = await ContainerRuntimeHarness.Run(context, environment,
            "Debug.Print Picker1.Format, CDbl(Picker1.Value), CDbl(Picker1.MinDate)");
        printed.Should().Equal(new Vb6Value(1L), new Vb6Value(40000.25), new Vb6Value(47848d));
    }

    [AvaloniaTheory]
    [InlineData("Debug.Print Picker1.MouseIcon")]
    [InlineData("Debug.Print Picker1.hWnd")]
    [InlineData("Picker1.Value = CByte(42)")]
    [InlineData("Picker1.CheckBox = 1")]
    [InlineData("Picker1.CustomFormat = 1")]
    public async Task Unimplemented_members_refuse(string code)
    {
        var act = () => Run(code);
        await act.Should().ThrowAsync<NotImplementedException>().WithMessage("*DTPicker*not implemented*");
    }

    // The saved blocks and their runtime reads are in the DTPicker oracle, group 3.
    [AvaloniaTheory]
    [InlineData("dtpicker", "36494,36494,40000.25,36494,37000,36494,36494")]
    [InlineData("dtpicker-added", "36494,46322.4454861111,46322")]
    public async Task Every_picker_in_each_VB6_save_reads_its_saved_value(string directory, string serials)
    {
        var source = Vb6TextFile.ReadAllText(Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "pending", directory, "Form1.frm"));
        var (_, canvas, context, environment) = ContainerRuntimeHarness.Spawn(source);
        var dates = serials.Split(',').Select(text => double.Parse(text, CultureInfo.InvariantCulture)).ToArray();
        canvas.Children.OfType<VBDTPicker>().Should().HaveCount(dates.Length);
        var printed = await ContainerRuntimeHarness.Run(context, environment,
            string.Join("\n", dates.Select((_, i) => $"Debug.Print CDbl(DTPicker{i + 1}.Value)")));
        printed.Select(value => (double)value.Value!).Should().Equal(dates);
        if (directory == "dtpicker")
        {
            var properties = await ContainerRuntimeHarness.Run(context, environment, """
                Debug.Print DTPicker4.Enabled, DTPicker4.CheckBox, DTPicker4.UpDown
                Debug.Print CLng(DTPicker4.MousePointer), CLng(DTPicker4.OLEDropMode)
                Debug.Print DTPicker4.CalendarBackColor, DTPicker4.CalendarForeColor, DTPicker4.CalendarTitleBackColor
                Debug.Print DTPicker4.CalendarTitleForeColor, DTPicker4.CalendarTrailingForeColor
                Debug.Print DTPicker3.CustomFormat, CDbl(DTPicker3.MaxDate)
                Debug.Print DTPicker7.Font.Name, CDbl(DTPicker7.Font.Size), DTPicker7.Font.Bold, DTPicker7.Font.Italic
                """);
            properties.Should().Equal(new Vb6Value(false), new Vb6Value(true), new Vb6Value(true), new Vb6Value(11L),
                new Vb6Value(1L), new Vb6Value(255L), new Vb6Value(65280L), new Vb6Value(16711680L),
                new Vb6Value(65535L), new Vb6Value(8421504L), new Vb6Value("dd MMM yyyy"),
                new Vb6Value(47848d), new Vb6Value("Arial"), new Vb6Value(12d), new Vb6Value(true), new Vb6Value(true));
        }
    }

    [AvaloniaFact]
    public async Task Default_font_is_the_pickers_own_MS_Sans_Serif()
    {
        (await Run("""
            Dim f As Object
            Set f = Picker1.Font
            Debug.Print f Is Picker1.Font, f.Name, CDbl(f.Size)
            """)).Should().Equal("True", "MS Sans Serif", "8.25");
    }

    // MouseIcon is an OCX-owned companion citation (the 27 December form-line-order oracle).
    [AvaloniaFact]
    public async Task Saved_mouse_icon_reads_the_cited_picture_and_preserves_the_record()
    {
        var file = File.ReadAllBytes(Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "input", "imagelist", "pictures", "i16.ico"));
        byte[] record = [
            .. BitConverter.GetBytes(file.Length + 8), .. BitConverter.GetBytes(PanelPicture.PersistenceTag),
            .. BitConverter.GetBytes(file.Length), .. file,
        ];
        var source = WithProperties("MousePointer = 99\nMouseIcon = \"Form1.frx\":0000");
        var records = FrxDeserializer.Read(record, source);
        var (_, canvas, context, environment) = ContainerRuntimeHarness.Spawn(source, records);
        var printed = await ContainerRuntimeHarness.Run(context, environment, "Debug.Print TypeName(Picker1.MouseIcon)");
        printed.Should().Equal(new Vb6Value("Picture"));
        var picker = canvas.Children.OfType<VBDTPicker>().Single();
        picker.TryGetProperty("MouseIcon", out var picture).Should().BeTrue();
        picture.Value.Should().BeOfType<PanelPicture>().Which.FileBytes.Should().NotBeEmpty();
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "Probe"),
            source, Substitute.For<IDeserializeErrorSink>(), records)!;
        var (saved, companion) = new FormSerializer().Serialize(form, "Form1.frm");
        saved.ReplaceLineEndings("\n").Should().Contain("MousePointer = 99\nMouseIcon = \"Form1.frx\":0000");
        companion.Should().Equal(record);
    }

    [AvaloniaFact]
    public void Saved_format_line_keeps_its_high_word_and_spelling()
    {
        var source = WithProperties("      fOrMaT   = 119603201  ' kept\n      CurrentDate = 40000.25");
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "Probe"),
            source, Substitute.For<IDeserializeErrorSink>())!;
        var (saved, _) = new FormSerializer().Serialize(form, "Form1.frm");
        saved.ReplaceLineEndings("\n").Should().Contain("      fOrMaT   = 119603201  ' kept\n      CurrentDate = 40000.25");
    }

    [AvaloniaFact]
    public void Qualified_default_and_late_bound_Value_use_the_same_property()
    {
        var source = Form + "\n" + """
            Private Sub Form_Load()
                Picker1 = #2/3/2001#
                Debug.Print Me.Picker1.Value
                Debug.Print CallByName(Picker1, "Value", VbGet)
            End Sub
            """;
        var project = new ProjectDefinition(VBProjectType.EXE, "Probe");
        var form = new FormDeserializer().Deserialize(project, source, Substitute.For<IDeserializeErrorSink>())!;
        project.AddForm(form);
        using var run = new UserControlKeyTests.Run(form);
        run.Faults.Should().BeEmpty();
        run.CompileErrors.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
        var date = new Vb6Value(VbDate.FromDateTime(new DateTime(2001, 2, 3)));
        run.Lib.Printed.Should().Equal(date, date);
    }

    [AvaloniaFact]
    public async Task Empty_string_without_a_check_box_raises_the_Null_value_error()
    {
        (await Run("""
            Picker1.Value = ""
            Debug.Print Err.Number, Err.Description
            """)).Should().Equal("35787", "Can't set Value to NULL when CheckBox property = FALSE.");
    }

    [AvaloniaFact]
    public async Task The_saved_array_element_is_addressable_and_Load_can_add_an_element()
    {
        FormDeserializer.RunsWhenCarried("MSComCtl2.DTPicker", false, true).Should().BeTrue();
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(WithProperties("Index = 0\nCurrentDate = 40000.25"));
        var printed = await ContainerRuntimeHarness.Run(context, environment, """
            Debug.Print CDbl(Picker1(0).Value)
            Load Picker1(1)
            Debug.Print Picker1.Count, TypeName(Picker1(1))
            """);
        printed.Select(value => value.Value).Should().Equal(40000.25, 2, "DTPicker");
    }

    // the-members-every-control-has.md, "In a form's file, and on a new element" (#9011).
    [AvaloniaFact]
    public async Task Load_copies_the_live_pickers_own_properties()
    {
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(WithProperties("Index = 0\nCurrentDate = 40000.25"));
        var printed = await ContainerRuntimeHarness.Run(context, environment, """
            Picker1(0).Value = 37000.75
            Picker1(0).Format = 3
            Picker1(0).CustomFormat = "dd MMM yyyy"
            Picker1(0).CalendarBackColor = vbRed
            Load Picker1(1)
            Debug.Print CDbl(Picker1(1).Value), Picker1(1).Format, Picker1(1).CustomFormat, Picker1(1).CalendarBackColor
            """);
        printed.Should().Equal(new Vb6Value(37000.75), new Vb6Value(3L), new Vb6Value("dd MMM yyyy"), new Vb6Value(255L));
    }

    // Group 3's CurrentDate row, and the library controls on SSTab pages in oracle PR #7529.
    [AvaloniaTheory]
    [InlineData("VB.Frame", "")]
    [InlineData("VB.PictureBox", "")]
    [InlineData("TabDlg.SSTab", "Tabs = 2\nTab(0).ControlCount = 1\nTab(0).Control(0) = \"Picker1\"")]
    public async Task A_saved_picker_uses_its_container(string type, string properties)
    {
        var source = $$"""
            VERSION 5.00
            Begin VB.Form Form1
               Begin {{type}} Holder
                  Width = 3000
                  Height = 2000
                  {{properties}}
                  Begin MSComCtl2.DTPicker Picker1
                     Left = 120
                     Top = 500
                     Width = 1500
                     Height = 375
                     CurrentDate = 40000.25
                  End
               End
            End
            Attribute VB_Name = "Form1"
            """;
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(source);
        var printed = await ContainerRuntimeHarness.Run(context, environment,
            "Debug.Print Picker1.Container Is Holder, CDbl(Picker1.Value)");
        printed.Should().Equal(new Vb6Value(true), new Vb6Value(40000.25));
        if (type == "TabDlg.SSTab")
        {
            var moved = await ContainerRuntimeHarness.Run(context, environment, """
                Holder.Tab = 1
                Debug.Print Picker1.Left, Picker1.TabStop
                Holder.Tab = 0
                Debug.Print Picker1.Left, Picker1.TabStop
                """);
            moved.Should().Equal(new Vb6Value(-74880f), new Vb6Value(true),
                new Vb6Value(120f), new Vb6Value(true));
        }
    }

    private static string WithProperties(string properties) =>
        Form.Replace("Left = 120", "Left = 120\n" + properties, StringComparison.Ordinal);
}
