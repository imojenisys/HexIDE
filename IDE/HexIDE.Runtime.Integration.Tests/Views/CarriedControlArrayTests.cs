using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class CarriedControlArrayTests
{
    private const string MonthView = "MSComCtl2.MonthView";
    private const string UpDown = "MSComCtl2.UpDown";
    private const string Animation = "MSComCtl2.Animation";
    private const string FlatScrollBar = "MSComCtl2.FlatScrollBar";
    private const string DTPicker = "MSComCtl2.DTPicker";
    private const string Toolbar = "MSComctlLib.Toolbar";

    private static string Form(string controls) => $$"""
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight = 3015
           ClientWidth = 4560
        {{controls}}
        End
        Attribute VB_Name = "Form1"
        """;

    private static string Element(string type, int index, int top = 0, string extra = "", int align = 1) => $"""
           Begin {type} Test1
              Index = {index}
              Top = {top}
              Left = 120
              Width = 1500
              Height = 420{(type == Toolbar ? $"\n      Align = {align}" : "")}{(extra.Length != 0 ? $"\n      {extra}" : "")}
           End
        """;

    // VB6 SP6 native, 2026-12-26, https://github.com/hexide-io/HexIDE/issues/9032.
    [AvaloniaTheory]
    [InlineData(MonthView)]
    [InlineData(UpDown)]
    [InlineData(Animation)]
    [InlineData(FlatScrollBar)]
    [InlineData(DTPicker)]
    [InlineData(Toolbar)]
    public async Task A_saved_singleton_can_open_and_load_an_element(string type)
    {
        var printed = await ContainerRuntimeHarness.RunSubMain(Form(Element(type, 0)), """
            Sub Main()
                Load Form1
                Load Form1.Test1(1)
                Debug.Print CInt(Form1.Test1.Count), CInt(Form1.Test1(1).Index)
                Unload Form1
            End Sub
            """);
        printed.Should().Equal(new Vb6Value(2), new Vb6Value(1));
    }

    // #9032 and the-members-every-control-has.md, "In a form's file, and on a new element".
    // Toolbar in a Frame: in-box-controls-the-toolbar.md, #8371 and #7859.
    // The MonthView Font assignment uses the measured StdFont reference path (#9381).
    [AvaloniaTheory]
    [InlineData(MonthView, "Test1(0).Value = #1/2/2000#\nDim f As StdFont\nSet f = New StdFont\nSet Test1(0).Font = f\nf.Italic = True\nTest1(0).CausesValidation = False",
        "Test1(1).Value = #1/2/2000# And Test1(1).Font.Italic And Not Test1(1).CausesValidation", -1)]
    [InlineData(UpDown, "Test1(0).Max = 14: Test1(0).Value = 12", "Test1(1).Value + Test1(1).Max", 26)]
    [InlineData(Animation, "Test1(0).AutoPlay = True", "Test1(1).AutoPlay", -1)]
    [InlineData(FlatScrollBar, "Test1(0).Max = 99: Test1(0).Value = 12", "Test1(1).Value + Test1(1).Max", 111)]
    [InlineData(DTPicker, "Test1(0).CalendarBackColor = vbRed", "Test1(1).CalendarBackColor", 255)]
    [InlineData(Toolbar, "Test1(0).Wrappable = False: Test1(0).Buttons.Add", "Test1(1).Buttons.Count", 1)]
    public async Task Sparse_elements_in_different_containers_copy_the_live_template_and_unload(
        string type, string change, string read, int expected)
    {
        var source = Form($"""
           Begin VB.Frame Holder
              Width = 2100
              Height = 2700
        {Indent(Element(type, 0))}
           End
        {Element(type, 2, 840)}
        """);
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(source);
        var printed = await ContainerRuntimeHarness.Run(context, environment, $$"""
            Debug.Print CInt(Test1.Count), CInt(Test1.LBound), CInt(Test1.UBound)
            {{change}}
            Test1(0).Tag = "changed"
            Test1(0).ToolTipText = "tip"
            Test1(0).Enabled = False
            Load Test1(1)
            Debug.Print Test1(1).Container Is Holder
            Debug.Print CInt({{read}}), Test1(1).Tag, Test1(1).ToolTipText, Test1(1).Enabled, Test1(1).Visible
            Dim c As Object
            For Each c In Test1
                Debug.Print CInt(c.Index)
            Next
            Unload Test1(1)
            On Error Resume Next
            Unload Test1(2)
            Debug.Print CInt(Err.Number), CInt(Test1.Count)
            """);
        printed.Should().Equal(
            new Vb6Value(2), new Vb6Value(0), new Vb6Value(2),
            new Vb6Value(true),
            new Vb6Value(expected), new Vb6Value("changed"), new Vb6Value("tip"), new Vb6Value(false), new Vb6Value(false),
            new Vb6Value(0), new Vb6Value(1), new Vb6Value(2),
            new Vb6Value(362), new Vb6Value(2));
    }

    // Each control uses its ordinary pointer route. The shared handler receives the loaded element's Index.
    [AvaloniaTheory]
    [InlineData(MonthView, "MouseDown", MouseButton.Right)]
    [InlineData(UpDown, "Change", MouseButton.Left)]
    [InlineData(Animation, "MouseDown", MouseButton.Left)]
    [InlineData(FlatScrollBar, "Change", MouseButton.Left)]
    [InlineData(DTPicker, "MouseDown", MouseButton.Left)]
    [InlineData(Toolbar, "MouseDown", MouseButton.Left)]
    public async Task Input_on_a_loaded_element_passes_its_index(string type, string eventName, MouseButton button)
    {
        var (canvas, recorder, context, environment) = ContainerRuntimeHarness.Recorded(Form(Element(type, 0, align: 0)));
        var window = (Window)TopLevel.GetTopLevel(recorder)!;
        try
        {
            await ContainerRuntimeHarness.Run(context, environment, """
                Load Test1(1)
                Test1(0).Visible = False
                Test1(1).Visible = True
                """);
            window.UpdateLayout();
            var loaded = canvas.Children.Single(control => VBProps.GetIndex(control) == 1);
            var point = loaded.TranslatePoint(new Point(type == FlatScrollBar ? 94 : 5, 5), window)!.Value;
            recorder.Calls.Clear();
            window.MouseDown(point, button);
            window.MouseUp(point, button);
            recorder.Calls.Should().ContainSingle(call => call.Name == $"Test1_{eventName}")
                .Which.Args![0].Should().Be(new Vb6Value(1));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(MonthView)]
    [InlineData(UpDown)]
    [InlineData(Animation)]
    [InlineData(FlatScrollBar)]
    [InlineData(DTPicker)]
    [InlineData(Toolbar)]
    public void The_designer_writes_the_sparse_array_blocks_verbatim(string type)
    {
        const string extents = "\n      _ExtentX = 2646\n      _ExtentY = 741\n      _Version = 393216"; // A save adds it (#9248).
        var first = Element(type, 0, extra: "tAg   =   \"first\"" + extents);
        var last = Indent(Element(type, 2, 840, "tAg   =   \"last\"" + extents));
        var source = Form($"""
        {first}
           Begin VB.Frame Holder
              Width = 2100
              Height = 2700
        {last}
           End
        """).ReplaceLineEndings("\r\n");
        var project = new ProjectDefinition(VBProjectType.EXE, "Probe");
        var form = new FormDeserializer().Deserialize(project, source, Substitute.For<IDeserializeErrorSink>())!;
        static string[] Blocks(FormDefinition form) => form.Components.SelectMany(component => component.PreservedChildSubtrees)
            .Select(block => block.Text.ReplaceLineEndings("\n")).ToArray();
        var blocks = Blocks(form);
        blocks.Should().HaveCount(2);
        var (saved, _) = new FormSerializer().Serialize(form, "Form1.frm");
        var reread = new FormDeserializer().Deserialize(project, saved, Substitute.For<IDeserializeErrorSink>())!;
        Blocks(reread).Should().Equal(blocks);
    }

    [AvaloniaFact]
    public async Task Loading_an_updown_with_a_buddy_refuses_before_adding_an_element()
    {
        var source = Form(Element(UpDown, 0, extra: """BuddyControl = "Buddy" """) + "\n" + """
           Begin VB.TextBox Buddy
           End
        """);
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(source);
        var load = () => ContainerRuntimeHarness.Run(context, environment, "Load Test1(1)\n");
        await load.Should().ThrowAsync<NotImplementedException>().WithMessage("*UpDown*BuddyControl*#9426*");
        var printed = await ContainerRuntimeHarness.Run(context, environment, "Debug.Print CInt(Test1.Count)\n");
        printed.Should().Equal(new Vb6Value(1));
    }

    [AvaloniaTheory]
    // VB6 SP6, native and p-code, 2027-01-01 (#9426).
    [InlineData(UpDown, "x.Acceleration = 7: x.Min = 1: x.Max = 50: x.Increment = 3: x.Wrap = True: x.Value = 9",
        "x.Acceleration & \" \" & x.Min & \" \" & x.Max & \" \" & x.Increment & \" \" & x.Value & \" \" & x.Wrap", "7 1 50 3 9 True")]
    [InlineData(MonthView, "x.MultiSelect = True: x.MaxSelCount = 20: x.Value = #3/10/2003#: x.SelStart = #3/10/2003#: x.SelEnd = #3/17/2003#",
        "x.MultiSelect & \" \" & x.MaxSelCount & \" \" & Day(x.Value) & \" \" & Day(x.SelStart) & \" \" & Day(x.SelEnd)", "True 20 10 10 17")]
    [InlineData(MonthView, "x.MultiSelect = True: x.MaxSelCount = 20: x.Value = #3/10/2003#: x.SelStart = #3/10/2003#: x.SelEnd = #3/17/2003#: x.MultiSelect = False",
        "x.MultiSelect & \" \" & x.MaxSelCount & \" \" & Day(x.Value) & \" \" & Day(x.SelStart) & \" \" & Day(x.SelEnd)", "False 20 10 10 10")]
    public async Task A_new_element_has_these_settings_of_the_first(string type, string setup, string read, string expected)
    {
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(Form(Element(type, 0)));

        var printed = await ContainerRuntimeHarness.Run(context, environment, $"""
            {setup.Replace("x.", "Test1(0).")}
            Load Test1(1)
            Debug.Print {read.Replace("x.", "Test1(0).")}
            Debug.Print {read.Replace("x.", "Test1(1).")}
            """);

        printed.Should().Equal(new Vb6Value(expected), new Vb6Value(expected));
    }

    private static string Indent(string block) =>
        "   " + block.ReplaceLineEndings("\n").Replace("\n", "\n   ", StringComparison.Ordinal);
}
