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

    // VB6 SP6, native and p-code alike (#9426): the box's Left and Width, then the Left of each UpDown. Without a buddy the box stands at 1200,
    // 1500 wide, and the first UpDown at 4000. A box whose buddy came with the form doesn't go back to its place, only to its width.
    [AvaloniaTheory]
    [InlineData(false, 0, "1455 1245 1200 1200", "1200 1245 1200 2446", "1455 1245 1200 1199", "1455 1245 1200", "1455 1500 4000")]
    [InlineData(false, 1, "1200 1245 2445 2445", "1455 1245 2445 1199", "1200 1245 2445 2446", "1200 1245 2445", "1200 1500 4000")]
    [InlineData(true, 0, "1455 1245 1199 1199", "1200 1245 1199 2446", "1455 1245 1199 1199", "1455 1245 1199", "1200 1500 4000")]
    [InlineData(true, 1, "1200 1245 2446 2446", "1455 1245 2446 1199", "1200 1245 2446 2446", "1200 1245 2446", "1200 1500 4000")]
    public async Task Two_UpDowns_can_share_a_box(bool byCode, int alignment, string loaded, string otherSide, string back, string unloaded, string noBuddy)
    {
        var box = byCode ? (Left: 1200, Width: 1500) : (Left: alignment == 0 ? 1455 : 1200, Width: 1245);
        var saved = byCode ? "" : $"""
            Alignment = {alignment}
            AutoBuddy = 0
            BuddyControl = "Box"
            OrigLeft = 4000
            OrigTop = 200
            OrigRight = 4255
            OrigBottom = 485
            SyncBuddy = -1
            BuddyProperty = 0
            """;
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn($"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 4000
               ClientWidth = 7000
               Begin VB.TextBox Box
                  Height = 285
                  Left = {box.Left}
                  Text = "5"
                  Top = 200
                  Width = {box.Width}
               End
               Begin MSComCtl2.UpDown U
                  Height = 285
                  Index = 0
                  Left = {(byCode ? 4000 : alignment == 0 ? 1200 : 2445)}
                  Top = 200
                  Width = 255
                  _ExtentX = 450
                  _ExtentY = 503
                  _Version = 393216
                  {saved}
               End
            End
            Attribute VB_Name = "Form1"
            """);
        const string one = "Debug.Print Box.Left & \" \" & Box.Width & \" \" & U(0).Left\n", two = "Debug.Print Box.Left & \" \" & Box.Width & \" \" & U(0).Left & \" \" & U(1).Left\n";

        var printed = await ContainerRuntimeHarness.Run(context, environment,
            (byCode ? $"U(0).Alignment = {alignment}: U(0).BuddyControl = Box: U(0).BuddyProperty = \"Text\": U(0).SyncBuddy = True\n" : "")
            + "Load U(1)\n" + two
            + "Debug.Print Box.Text & \" \" & U(1).Visible & \" \" & U(1).SyncBuddy & \" \" & U(1).Top & \" \" & U(1).Height\n"
            + "U(1).Alignment = 1 - U(0).Alignment\n" + two
            + "U(1).Alignment = U(0).Alignment\n" + two
            + "Box.Text = \"5\": U(1).Value = 7: Debug.Print Box.Text\nU(0).Value = 4: Debug.Print Box.Text\n"
            + "Unload U(1)\n" + one
            + "Set U(0).BuddyControl = Nothing\n" + one);

        // VB6 puts an UpDown on the left one twip further out, or not, by a rounding of its own.
        printed.Select(value => (string)value.Value!).Should().Equal([loaded, "5 False True 200 285", otherSide, back, "7", "4", unloaded, noBuddy],
            (ours, vb6) => ours.Split(' ').Zip(vb6.Split(' ')).All(pair => pair.First == pair.Second
                || int.TryParse(pair.First, out var one) && int.TryParse(pair.Second, out var other) && one is 1200 or 2445 && Math.Abs(one - other) == 1));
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
