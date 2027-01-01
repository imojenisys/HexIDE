using System.Text;
using Avalonia.Input;
using Avalonia.Input.Platform;
using HexIDE.IDE;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

public class ClipboardTests : BaseVBTestFixture
{
    private sealed class MemoryClipboard : ITextClipboard
    {
        public string? Text;
        public string? Rtf;
        public PanelPicture? Picture;
        public bool OtherFormats;
        public Task<string?> GetRtf() => Task.FromResult(Rtf);
        public Task SetRtf(string text) { Rtf = text; return Task.CompletedTask; }
        public Task<bool> HasOtherFormats() => Task.FromResult(OtherFormats);
        public Task<bool> HasBitmap() => Task.FromResult(Picture is not null);
        public Task<PanelPicture?> GetPicture(int format) => Task.FromResult(format is 0 or 2 or 8 ? Picture?.Copy() : null);
        public Task SetPicture(PanelPicture picture) { Picture = picture; return Task.CompletedTask; }
        public TaskCompletionSource? Gate;
        public Task Clear() { Text = Rtf = null; Picture = null; OtherFormats = false; return Task.CompletedTask; }
        public async Task<string?> GetText() { if (Gate is { } gate) await gate.Task; return Text; }
        public Task SetText(string text) { Text = text; return Task.CompletedTask; }
    }

    private sealed class Host(List<Vb6Value> output, ITextClipboard clipboard) : IBasicStandardLibrary
    {
        public ITextClipboard Clipboard => clipboard;
        public void DebugPrint(Vb6Value value) => output.Add(value);
        public Task<MessageBoxResult> MsgBox(string t, string? c, MessageBoxButtons b, MessageBoxIcon i) => throw new NotSupportedException();
        public Task<string?> InputBox(string p, string? t, string d) => throw new NotSupportedException();
    }

    private readonly MemoryClipboard clipboard = new();
    private BasicInterpreter Interpreter(string code, ITextClipboard? hostClipboard = null) =>
        new(new Host(debug, hostClipboard ?? clipboard), context, rootEnv, code);

    private static ITextClipboard HostClipboard(IAsyncDataTransfer? transfer)
    {
        var host = Substitute.For<IClipboard>();
        host.TryGetDataAsync().Returns(Task.FromResult(transfer));
        return new AvaloniaTextClipboard(() => host);
    }

    // The qualified Clipboard spellings are reasoned in https://github.com/hexide-io/HexIDE/issues/8944. Both reach the existing clipboard.
    [Theory]
    [InlineData("VB.Clipboard.Clear")]
    [InlineData("Call VB.Global.Clipboard.Clear")]
    public async Task Qualified_Clipboard_statements_use_the_programs_clipboard(string statement)
    {
        clipboard.Text = "old";
        await Interpreter("Dim Clipboard As String\n" + statement).Execute();

        clipboard.Text.Should().BeNull();
    }

    [Fact]
    public async Task Text_round_trip_distinguishes_empty_text_from_no_text()
    {
        await Interpreter("""
            Option Explicit
            Debug.Print TypeName(Clipboard)
            Call Clipboard.Clear
            Debug.Print Clipboard.GetFormat(vbCFText)
            Debug.Print Clipboard.GetText
            With Clipboard
                Call Clipboard.SetText("hello")
                Debug.Print .GetText(vbCFText)
                Debug.Print .GetFormat(vbCFText)
            End With
            Clipboard.SetText ""
            Debug.Print Clipboard.GetFormat(vbCFText)
            Debug.Print Clipboard.GetText()
            Clipboard.Clear
            Debug.Print Clipboard.GetFormat(vbCFText)
            """).Execute();
        AssertDebugLog([new("Clipboard"), new(false), new(""), new("hello"), new(true), new(true), new(""), new(false)]);
    }

    [Theory]
    [InlineData("42", "42")]
    [InlineData("True", "True")]
    [InlineData("Empty", "")]
    // VB6 probe constructs these with ChrW; its source files cannot encode the literal in ANSI.
    [InlineData("\"ĀΩЖ€中\"", "AO?€?")]
    [InlineData("\"a\" & Chr$(0) & \"b\"", "a")]
    public async Task Text_is_coerced_and_truncated(string expression, string expected)
    {
        await Interpreter($"Clipboard.SetText {expression}\nDebug.Print Clipboard.GetText\n").Execute();
        clipboard.Text.Should().Be(expected);
        AssertDebugLog([new(expected)]);
    }

    [Theory]
    [InlineData("0", 460)]
    [InlineData("2", 460)]
    [InlineData("13", 460)]
    [InlineData("1.5", 460)]
    [InlineData("32768", 6)]
    [InlineData("\"bad\"", 13)]
    [InlineData("Null", 13)]
    [InlineData("Empty", 460)]
    public async Task Invalid_text_formats_raise_measured_errors_and_preserve_text(string format, int error)
    {
        clipboard.Text = "old";
        await Interpreter($"On Error Resume Next\nClipboard.SetText \"new\", {format}\nDebug.Print Err.Number\nErr.Clear\nDebug.Print Clipboard.GetText({format})\nDebug.Print Err.Number\n").Execute();
        clipboard.Text.Should().Be("old");
        AssertDebugLog([new((long)error), new((long)error)]);
    }

    [Theory]
    [InlineData("1.4")]
    [InlineData("\"1\"")]
    public async Task Format_uses_integer_coercion(string format)
    {
        await Interpreter($"Clipboard.SetText \"new\", {format}\nDebug.Print Clipboard.GetText({format})\nDebug.Print Clipboard.GetFormat({format})\n").Execute();
        AssertDebugLog([new("new"), new(true)]);
    }

    [Theory]
    [InlineData("Clipboard.SetText Null", 94)]
    [InlineData("Clipboard.SetText Null, vbCFRTF", 94)]
    [InlineData("Debug.Print Clipboard.GetFormat(Null)", 94)]
    [InlineData("Debug.Print Clipboard.GetFormat(32768)", 6)]
    [InlineData("Debug.Print Clipboard.GetFormat(\"bad\")", 13)]
    [InlineData("Clipboard.Clear 1", 450)]
    [InlineData("Clipboard.SetText", 450)]
    [InlineData("Clipboard.GetFormat", 450)]
    public async Task Invalid_arguments_are_trappable(string statement, int error)
    {
        await Interpreter($"On Error Resume Next\n{statement}\nDebug.Print Err.Number\n").Execute();
        AssertDebugLog([new((long)error)]);
        clipboard.Text.Should().BeNull();
        clipboard.Rtf.Should().BeNull();
    }

    [Theory]
    [InlineData("Clipboard.GetData()")]
    [InlineData("Clipboard.GetData(2)")]
    [InlineData("Clipboard.GetData(Format:=2)")] // VB6 took the name (named-arguments.md, #7584).
    [InlineData("Clipboard.GetData(0)")]
    [InlineData("Clipboard.GetData(\"2\")")]
    [InlineData("Clipboard.GetData(2.4)")]
    [InlineData("Clipboard.GetData(vbCFDIB)")]
    [InlineData("Clipboard.GetData(vbCFPalette)")]
    [InlineData("Clipboard.GetData(vbCFMetafile)")]
    [InlineData("Clipboard.GetData(vbCFEMetafile)")]
    public async Task GetData_on_an_empty_clipboard_returns_an_empty_picture(string expression)
    {
        // text-clipboard.md, Picture data, and #9348 section 1.
        await Interpreter($"""
            Dim p As Object
            Set p = {expression}
            Debug.Print TypeName(p), p.Handle, p.Type, p.Width, p.Height, p Is Nothing
            """).Execute();
        debug.Select(v => v.Value).Should().Equal("Picture", 0L, (short)0, 0L, 0L, false);
    }

    [Theory]
    [InlineData("Clipboard.GetData(2)")]
    [InlineData("Clipboard.GetData(Format:=2)")]
    public async Task GetData_returns_an_empty_picture_when_the_format_is_absent(string expression)
    {
        // #4682, 31 December: a format that isn't there gives a Type 0 picture.
        clipboard.OtherFormats = true;
        await Interpreter($"Dim p As Picture\nSet p = {expression}\nDebug.Print p.Type, p.Handle").Execute();
        AssertDebugLog([new((short)0), new(0L)]);
    }

    // #4682, 31 December, and text-clipboard.md for the early-bound Variant and literal String.
    [Theory]
    [InlineData("Clipboard.SetData Nothing", 91)]
    [InlineData("Clipboard.SetData Format:=vbCFBitmap, Picture:=Nothing", 91)]
    [InlineData("Dim v As Variant: v = \"text\": Clipboard.SetData v", 424)]
    [InlineData("Dim c As Object: Set c = Clipboard: c.SetData \"text\"", 13)]
    [InlineData("Dim c As Object: Set c = Clipboard: Call c.SetData(5)", 13)]
    [InlineData("Debug.Print Clipboard.GetData(vbCFText)", 460)]
    [InlineData("Debug.Print Clipboard.GetData(99)", 460)]
    [InlineData("Debug.Print Clipboard.GetData(-1)", 460)]
    [InlineData("Debug.Print Clipboard.GetData(vbCFFiles)", 460)]
    [InlineData("Debug.Print Clipboard.GetData(vbCFLink)", 460)] // 1 January 2027, as the next
    [InlineData("Clipboard.SetData LoadPicture(), vbCFText", 461)]
    [InlineData("Debug.Print Clipboard.GetData(\"a\")", 13)]
    public async Task Picture_argument_errors_are_trappable(string statement, int error)
    {
        await Interpreter($"On Error Resume Next\n{statement}\nDebug.Print Err.Number").Execute();
        AssertDebugLog([new((long)error)]);
    }

    [Fact]
    public async Task A_literal_string_is_an_early_bound_type_mismatch()
    {
        var run = () => Interpreter("Clipboard.SetData \"text\"").Execute();
        await run.Should().ThrowAsync<VBCompileErrorException>().WithMessage("*Type mismatch*");
    }

    // #4682 and text-clipboard.md: the measured bitmap is 96 by 56 pixels, or 2540 by 1482 HiMetric.
    [Theory]
    [InlineData("")]
    [InlineData(", 0")]
    [InlineData(", vbCFBitmap")]
    [InlineData(", vbCFDIB")]
    public async Task SetData_stores_both_bitmap_formats(string format)
    {
        rootEnv.DefineVariable("Source", context.State.Alloc(new Vb6Value(PanelPicture.OfSize("BM"u8.ToArray(), 96, 56))));
        await Interpreter($"""
            Dim p As Picture
            Clipboard.SetData Source{format}
            Debug.Print Clipboard.GetFormat(2), Clipboard.GetFormat(8)
            Set p = Clipboard.GetData(vbCFDIB)
            Debug.Print p.Type, p.Width, p.Height
            """).Execute();
        AssertDebugLog([new(true), new(true), new((short)1), new(2540L), new(1482L)]);
    }

    // #4682, 31 December: empty pictures put no formats on the clipboard.
    [Theory]
    [InlineData("Set p = LoadPicture()")]
    [InlineData("Set p = New StdPicture")]
    [InlineData("Set p = LoadPicture()", ", vbCFBitmap")] // 1 January 2027
    public async Task SetData_of_an_empty_picture_writes_nothing(string setup, string format = "")
    {
        await Interpreter($"""
            Dim p As Picture
            {setup}
            Clipboard.SetData p{format}
            Debug.Print Clipboard.GetFormat(vbCFBitmap)
            """).Execute();
        AssertDebugLog([new(false)]);
        clipboard.Picture.Should().BeNull();
    }

    // #7584, SP6 native and p-code: docs/vb6-fidelity-oracle/named-arguments.md.
    [Theory]
    [InlineData("Clipboard.SetText Format:=vbCFText, Str:=\"hi\"")]
    [InlineData("Call Clipboard.SetText(Format:=vbCFText, Str:=\"hi\")")]
    public async Task SetText_binds_reordered_names(string statement)
    {
        await Interpreter(statement).Execute();
        clipboard.Text.Should().Be("hi");
    }

    [Fact]
    public async Task GetText_binds_Format()
    {
        clipboard.Text = "hi";
        await Interpreter("Debug.Print Clipboard.GetText(Format:=vbCFText)").Execute();
        AssertDebugLog([new("hi")]);
    }

    [Fact]
    public async Task A_named_Format_picks_the_format()
    {
        clipboard.Text = "plain";
        clipboard.Rtf = @"{\rtf1 x}";
        await Interpreter("Debug.Print Clipboard.GetText(Format:=vbCFRTF)\nClipboard.SetText Format:=vbCFRTF, Str:=\"{\\rtf1 y}\"\n").Execute();
        AssertDebugLog([new(@"{\rtf1 x}")]);
        clipboard.Rtf.Should().Be(@"{\rtf1 y}");
    }

    [Theory]
    [InlineData("Clipboard.SetData Format:=F(2), Picture:=MakePicture()", new[] { "1", "2", "91" })]
    [InlineData("Dim p As Picture: Set p = Clipboard.GetData(Format:=F(2)): Debug.Print CStr(p.Type)", new[] { "2", "0", "0" })]
    public async Task Picture_methods_evaluate_their_names_in_parameter_order(string statement, string[] trace)
    {
        await Interpreter($"""
            On Error Resume Next
            {statement}
            Debug.Print CStr(Err.Number)
            Function F(ByVal v As Variant) As Variant
                Debug.Print CStr(v)
                F = v
            End Function
            Function MakePicture() As Picture
                Debug.Print "1"
                Set MakePicture = Nothing
            End Function
            """).Execute();
        debug.Select(v => (string)v.Value!).Should().Equal(trace);
    }

    [Fact]
    public async Task A_blank_Str_leaves_the_clipboard_alone()
    {
        clipboard.Text = "kept";
        var run = () => Interpreter("Clipboard.SetText , Format:=vbCFText").Execute();
        await run.Should().ThrowAsync<VBCompileErrorException>().WithMessage("*Argument not optional*");
        clipboard.Text.Should().Be("kept");
    }

    [Fact]
    public async Task GetFormat_binds_Format()
    {
        clipboard.Text = "hi";
        await Interpreter("Debug.Print Clipboard.GetFormat(Format:=1)").Execute();
        AssertDebugLog([new(true)]);
    }

    // #4955, corrected supervisor measurements R0-R12; text-clipboard.md records KeepFormats.
    public static IEnumerable<object[]> FormatRows()
    {
        (int row, string setup, string? text, string? rtf)[] rows =
        [
            (0, "", null, null),
            (1, "Clipboard.SetText \"hello\"", "hello", null),
            (2, "Clipboard.SetText \"\"", "", null),
            (3, "Clipboard.SetText \"{\\rtf1 x}\", vbCFRTF", null, "{\\rtf1 x}"),
            (4, "Clipboard.SetText \"\", vbCFRTF", null, ""),
            (5, "Clipboard.SetText \"hello\"\nClipboard.SetText \"{\\rtf1 x}\", vbCFRTF", "hello", "{\\rtf1 x}"),
            (6, "Clipboard.SetText \"{\\rtf1 a}\", vbCFRTF\nClipboard.SetText \"{\\rtf1 b}\", vbCFRTF", null, "{\\rtf1 b}"),
            (7, "Clipboard.SetText \"t1\"\nClipboard.SetText \"{\\rtf1 a}\", vbCFRTF\nClipboard.SetText \"t2\"\nClipboard.SetText \"{\\rtf1 b}\", vbCFRTF", "t2", "{\\rtf1 b}"),
            (9, "Clipboard.SetText \"hello\"\nClipboard.SetText \"x\", vbCFLink", "hello", null),
            (10, "Clipboard.SetText 42, vbCFRTF", null, "42"),
            (11, "Clipboard.SetText Null, vbCFRTF", null, null),
            (12, "Clipboard.SetText \"{\\rtf1 a}\", vbCFRTF\nClipboard.Clear", null, null)
        ];
        foreach (var row in rows)
        {
            foreach (var format in new[] { 0, 1, 2, 3, 7, 8, 9, 13, 14, 15, 16, 17, -1, 32767, -16639, -16640 })
                yield return [row.row, row.setup, format.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    new Vb6Value(format is 1 or 7 or 13 or 16 ? row.text != null : format == -16639 && row.rtf != null)];
            yield return [row.row, row.setup, "text", new Vb6Value(row.text ?? "")];
            yield return [row.row, row.setup, "rtf", new Vb6Value(row.rtf ?? "")];
            yield return [row.row, row.setup, "link", new Vb6Value("")];
        }
    }

    [Theory]
    [MemberData(nameof(FormatRows))]
    public async Task Measured_format_rows(int row, string setup, string query, Vb6Value expected)
    {
        var expression = query switch
        {
            "text" => "Clipboard.GetText",
            "rtf" => "Clipboard.GetText(vbCFRTF)",
            "link" => "Clipboard.GetText(vbCFLink)",
            _ => $"Clipboard.GetFormat({query})"
        };
        await Interpreter($"On Error Resume Next\nClipboard.Clear\n{setup}\nErr.Clear\nDebug.Print {expression}\n").Execute();
        debug.Should().Equal([expected], $"measured row R{row}");
    }

    [Fact]
    public async Task Rtf_uses_measured_best_fit_and_nul_cut()
    {
        await Interpreter("""
            Clipboard.SetText ChrW$(937) & ChrW$(256) & "a" & Chr$(0) & "b", vbCFRTF
            Debug.Print Clipboard.GetText(vbCFRTF)
            """).Execute();
        AssertDebugLog([new("OAa")]);
    }

    [Fact]
    public async Task Plain_text_keeps_rtf()
    {
        await Interpreter("""
            Clipboard.SetText "{\rtf1 old}", vbCFRTF
            Clipboard.SetText "new"
            Debug.Print CStr(Clipboard.GetFormat(vbCFRTF)) & ":" & Clipboard.GetText(vbCFRTF) & ":" & Clipboard.GetText
            """).Execute();
        AssertDebugLog([new("True:{\\rtf1 old}:new")]);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("")]
    public async Task Link_raises_294_without_changing_text(string value)
    {
        await Interpreter($"""
            On Error Resume Next
            Clipboard.SetText "hello"
            Clipboard.SetText "{value}", vbCFLink
            Debug.Print Err.Number
            Debug.Print Err.Description
            Debug.Print Error$(294)
            Err.Clear
            Debug.Print Error$(294)
            Debug.Print Clipboard.GetText
            """).Execute();
        AssertDebugLog([new(294L), new("Invalid DDE Link format"), new("Invalid DDE Link format"),
            new("Application-defined or object-defined error"), new("hello")]);
    }

    [Fact]
    public async Task Raised_460_has_measured_capitalization()
    {
        await Interpreter("""
            On Error Resume Next
            Clipboard.SetText "x", 2
            Debug.Print Err.Description
            """).Execute();
        AssertDebugLog([new("Invalid Clipboard format")]);
    }

    [Theory]
    [InlineData("Clipboard.GetFormat(2)", false)]
    [InlineData("Clipboard.GetText(vbCFLink)", "")]
    public async Task An_unrelated_external_format_does_not_block_queries(string expression, object expected)
    {
        // The HTML-only reproduction in #5075 and the private-format row of text-clipboard.md.
        var data = ClipboardFormatRows.Transfer(DataFormat.CreateBytesPlatformFormat("HTML Format"), [1]);
        await Interpreter($"On Error Resume Next\nDebug.Print {expression}\n", HostClipboard(data)).Execute();
        debug.Select(value => value.Value).Should().Equal(expected);
    }

    [Theory]
    [MemberData(nameof(ClipboardFormatRows.ExternalFormats), MemberType = typeof(ClipboardFormatRows))]
    [MemberData(nameof(ClipboardFormatRows.PlatformFormats), MemberType = typeof(ClipboardFormatRows))]
    public async Task External_format_queries_read_only_the_format_list(string row, string[] names, int[] present)
    {
        var data = Substitute.For<IAsyncDataTransfer>();
        data.Formats.Returns(names.Select(ClipboardFormatRows.HostFormat).ToArray());
        await Interpreter(ClipboardFormatRows.ReadFormats, HostClipboard(names.Length == 0 ? null : data)).Execute();
        debug.Select(value => (bool)value.Value!).Should().Equal(ClipboardFormatRows.Expected(present), row);
        _ = data.DidNotReceive().Items;
    }

    [Fact]
    public async Task Text_and_rtf_format_queries_do_not_read_payloads()
    {
        // Both formats are present in the rtf row of text-clipboard.md (#5075).
        DataFormat[] formats = [DataFormat.Text, AvaloniaTextClipboard.RtfFormat];
        var item = Substitute.For<IAsyncDataTransferItem>();
        item.Formats.Returns(formats);
        item.TryGetRawAsync(DataFormat.Text).Returns(Task.FromResult<object?>(""));
        item.TryGetRawAsync(AvaloniaTextClipboard.RtfFormat).Returns(Task.FromResult<object?>(new byte[] { 0 }));
        var data = Substitute.For<IAsyncDataTransfer>();
        data.Formats.Returns(formats);
        data.Items.Returns(new[] { item });
        await Interpreter("Debug.Print Clipboard.GetFormat(1), Clipboard.GetFormat(vbCFRTF)", HostClipboard(data)).Execute();
        AssertDebugLog([new(true), new(true)]);
        _ = item.DidNotReceive().TryGetRawAsync(Arg.Any<DataFormat>());
    }

    [Theory]
    [MemberData(nameof(ClipboardFormatRows.Links), MemberType = typeof(ClipboardFormatRows))]
    public async Task External_links_read_as_text(string row, string name, string payload, string expected)
    {
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(Vb6TextEncoding.Ansi.CodePage)!;
        var data = ClipboardFormatRows.Transfer(DataFormat.CreateBytesPlatformFormat(name), encoding.GetBytes(payload));
        await Interpreter("Debug.Print Clipboard.GetText(vbCFLink)", HostClipboard(data)).Execute();
        debug.Select(value => value.Value).Should().Equal([expected], row);
    }

    [Fact]
    public async Task A_variant_alias_reaches_the_same_clipboard()
    {
        await Interpreter("Dim c\nSet c = Clipboard\nc.SetText \"alias\"\nDebug.Print c.GetText\nDebug.Print Clipboard.GetText\n").Execute();
        AssertDebugLog([new("alias"), new("alias")]);
    }

    [Fact]
    public async Task Declared_names_shadow_the_global_and_its_spelling_is_case_insensitive()
    {
        await Interpreter("""
            Sub LocalName()
                Dim Clipboard As String
                Clipboard = "local"
                Debug.Print Clipboard
            End Sub
            LocalName
            cLiPbOaRd.SeTtExT "global"
            Debug.Print cLiPbOaRd.GeTtExT
            """).Execute();
        AssertDebugLog([new("local"), new("global")]);
    }

    [Fact]
    public async Task A_user_function_can_supply_the_object_for_a_member_read()
    {
        await RunClasses("""
            Function Clipboard() As Box
                Set Clipboard = New Box
            End Function
            Debug.Print Clipboard.GetText
            """, ("Box", "Public Function GetText() As String\nGetText = \"shadow\"\nEnd Function\n"));
        AssertDebugLog([new("shadow")]);
    }

    [Fact]
    public async Task A_clipboard_wait_queues_other_events_until_the_handler_finishes()
    {
        clipboard.Text = "ready";
        clipboard.Gate = new TaskCompletionSource();
        var pump = new EventPump();
        var vb = Interpreter("Sub ReadIt()\nDebug.Print Clipboard.GetText\nDebug.Print \"after\"\nEnd Sub\n");
        vb.Events = pump;
        await vb.Execute();
        var done = new TaskCompletionSource();
        pump.Raise("ReadIt", () => vb.ExecuteSub("ReadIt"));
        pump.Raise("Other", () => { debug.Add(new("other")); done.SetResult(); return Task.CompletedTask; });
        debug.Should().BeEmpty();
        clipboard.Gate.SetResult();
        await done.Task;
        AssertDebugLog([new("ready"), new("after"), new("other")]);
    }

    [Fact]
    public async Task An_external_clipboard_change_is_read_fresh()
    {
        var vb = Interpreter("Sub ReadIt()\nDebug.Print Clipboard.GetText\nEnd Sub\n");
        await vb.Execute();
        clipboard.Text = "external";
        await vb.ExecuteSub("ReadIt");
        clipboard.Text = "changed";
        await vb.ExecuteSub("ReadIt");
        AssertDebugLog([new("external"), new("changed")]);
    }

    [Fact]
    public async Task Awaiting_the_host_does_not_run_the_next_statement_early()
    {
        clipboard.Text = "ready";
        clipboard.Gate = new TaskCompletionSource();
        var run = Interpreter("Debug.Print Clipboard.GetText\nDebug.Print \"after\"\n").Execute();
        run.IsCompleted.Should().BeFalse();
        debug.Should().BeEmpty();
        clipboard.Gate.SetResult();
        await run;
        AssertDebugLog([new("ready"), new("after")]);
    }
}
