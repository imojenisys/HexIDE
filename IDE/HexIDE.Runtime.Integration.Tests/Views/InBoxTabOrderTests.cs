using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code, https://github.com/hexide-io/HexIDE/issues/7880.
public class InBoxTabOrderTests
{
    private const string TreeView = "MSComctlLib.TreeView";
    private const string Toolbar = "MSComctlLib.Toolbar";
    private const string TabStrip = "MSComctlLib.TabStrip";
    private const string FormHeader = "VERSION 5.00\nBegin VB.Form Form1\nClientWidth = 6000\nClientHeight = 4800\n";
    private const string FormFooter = "End\nAttribute VB_Name = \"Form1\"\n";

    private static string Block(string type, string name, int tab, string extra = "") =>
        UserControlKeyTests.Block(type, name, tab, extra: type == TabStrip
            ? extra + "\n_ExtentX = 2117\n_ExtentY = 662\n_Version = 393216"
            : extra);

    private static string MixedBlocks(string firstType) =>
        Block(firstType, "First", 0)
        + Block("VB.TextBox", "Text1", 1)
        + Block(Toolbar, "Bar1", 2)
        + Block("VB.TextBox", "Text2", 3)
        + Block("VB.TextBox", "Text3", 4, "Index = 0")
        + Block("VB.CommandButton", "Command1", 5);

    private static readonly string[] Statements =
    [
        "Text2.TabIndex = Text2.TabIndex",
        "Text2.TabIndex = 1",
        "Load Text3(1)",
        "Text3(1).TabIndex = Text3(1).TabIndex",
        "Command1.TabIndex = 0",
        "Command1.TabIndex = 99",
        "Bar1.TabIndex = 0",
        "Unload Text3(1)",
    ];

    [AvaloniaTheory]
    [InlineData(0, "0 1 2 3 4 5")]
    [InlineData(1, "0 1 2 3 4 5")]
    [InlineData(2, "0 2 3 1 4 5")]
    [InlineData(3, "0 2 3 1 4 5 6")]
    [InlineData(4, "0 2 3 1 4 5 6")]
    [InlineData(5, "1 3 4 2 5 0 6")]
    [InlineData(6, "0 2 3 1 4 6 5")]
    [InlineData(7, "1 3 0 2 4 6 5")]
    [InlineData(8, "1 3 0 2 4 5")]
    public Task TreeView_form_keeps_one_tab_order(int step, string expected) =>
        CheckOrder(TreeView, step, expected);

    // #7880 infers the first three rows for these controls from the TreeView probe and the saved TabIndex lines.
    [AvaloniaTheory]
    [InlineData("MSComctlLib.ListView", 0, "0 1 2 3 4 5")]
    [InlineData("MSComctlLib.ListView", 1, "0 1 2 3 4 5")]
    [InlineData("MSComctlLib.ListView", 2, "0 2 3 1 4 5")]
    [InlineData(TabStrip, 0, "0 1 2 3 4 5")]
    [InlineData(TabStrip, 1, "0 1 2 3 4 5")]
    [InlineData(TabStrip, 2, "0 2 3 1 4 5")]
    [InlineData("RichTextLib.RichTextBox", 0, "0 1 2 3 4 5")]
    [InlineData("RichTextLib.RichTextBox", 1, "0 1 2 3 4 5")]
    [InlineData("RichTextLib.RichTextBox", 2, "0 2 3 1 4 5")]
    [InlineData("MSFlexGridLib.MSFlexGrid", 0, "0 1 2 3 4 5")]
    [InlineData("MSFlexGridLib.MSFlexGrid", 1, "0 1 2 3 4 5")]
    [InlineData("MSFlexGridLib.MSFlexGrid", 2, "0 2 3 1 4 5")]
    public Task Other_in_box_controls_take_their_place_in_tab_order(string firstType, int step, string expected) =>
        CheckOrder(firstType, step, expected);

    private static async Task CheckOrder(string firstType, int step, string expected)
    {
        var (_, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(FormHeader + MixedBlocks(firstType) + FormFooter);
        if (step != 0)
            await ContainerRuntimeHarness.Run(ctx, env, string.Join("\r\n", Statements.Take(step)) + "\r\n");

        var controls = new[] { "First", "Text1", "Bar1", "Text2", "Text3", "Command1" }
            .Select(name => ContainerRuntimeHarness.Child(canvas, name));
        var order = controls.Select(KeyboardNavigation.GetTabIndex).ToList();
        var loaded = canvas.Children.SingleOrDefault(c => VBProps.GetName(c) == "Text3" && VBProps.GetIndex(c) == 1);
        if (loaded is not null)
            order.Add(KeyboardNavigation.GetTabIndex(loaded));
        string.Join(" ", order).Should().Be(expected);
    }

    // The two places exercise #7880's shared order. See corpus/inbox-controls/{saved,pending} for the saved
    // fields and docs/vb6-fidelity-oracle/the-ole-container-the-data-control-and-two-controls-with-one-name.md for OLE.
    [AvaloniaTheory]
    [InlineData(Toolbar)]
    [InlineData(TreeView)]
    [InlineData("MSComctlLib.ListView")]
    [InlineData(TabStrip)]
    [InlineData("MSComctlLib.ProgressBar")]
    [InlineData("MSComctlLib.StatusBar")]
    [InlineData("MSComctlLib.Slider")]
    [InlineData("MSComCtl2.UpDown")]
    [InlineData("MSComCtl2.FlatScrollBar")]
    [InlineData("RichTextLib.RichTextBox")]
    [InlineData("MSMask.MaskEdBox")]
    [InlineData("MSFlexGridLib.MSFlexGrid")]
    [InlineData("MSComCtl2.MonthView")]
    [InlineData("MSComCtl2.DTPicker")]
    [InlineData("MSComCtl2.Animation")]
    [InlineData("TabDlg.SSTab")]
    [InlineData("VB.OLE")]
    public async Task Saved_TabIndex_is_readable_and_moves_through_an_Object_reference(string type)
    {
        var source = FormHeader + Block("VB.TextBox", "Text1", 0) + Block(type, "Subject", 1) + FormFooter;
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source);
        await CheckTabIndex(ctx, env);
    }

    [AvaloniaFact]
    public async Task ImageCombo_model_loads_and_exposes_its_TabIndex()
    {
        // The saved-property loader exists, but F5 still refuses ImageCombo pending drawing and input (#1092).
        var (_, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(FormHeader + Block("VB.TextBox", "Text1", 0) + FormFooter);
        var (saved, _) = new VbFrmFormatDeserializer().Deserialize(Block("MSComctlLib.ImageCombo", "Subject", 1));
        var combo = new VBImageCombo(new EventPump(), () => Task.CompletedTask);
        combo.Load(saved);
        FormControls.TryOf(ContainerRuntimeHarness.Child(canvas, "Text1"), out var form).Should().BeTrue();
        form!.Loaded(combo);
        ctx.AllocNamedControl(env, "Subject", new Vb6Value((Control)combo));

        await CheckTabIndex(ctx, env);
    }

    private static async Task CheckTabIndex(ModuleExecutionContext ctx, ExecutionEnvironment env)
    {
        var printed = await ContainerRuntimeHarness.Run(ctx, env, """
            Dim member As Object
            Set member = Subject
            Debug.Print Subject.TabIndex, member.TabIndex
            member.TabIndex = 0
            Debug.Print Subject.TabIndex, Text1.TabIndex
            Subject.TabIndex = 1
            Debug.Print member.TabIndex, Text1.TabIndex
            """);

        printed.Select(v => v.Value).Should().Equal(1, 1, 0, 1, 1, 0);
    }

    [AvaloniaFact]
    public void Tab_follows_the_saved_form_order()
    {
        var (canvas, window, _, _) = ContainerRuntimeHarness.Laid(FormHeader + MixedBlocks(TreeView) + FormFooter);
        try
        {
            ContainerRuntimeHarness.Child(canvas, "Text1").Focus().Should().BeTrue();
            foreach (var name in new[] { "Text2", "Text3", "Command1", "First", "Text1" })
            {
                window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
                window.FocusManager!.GetFocusedElement().Should().Be(ContainerRuntimeHarness.Child(canvas, name));
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_form_with_a_UserControl_keeps_its_initial_focus_and_Tab_stops()
    {
        using var run = new UserControlKeyTests.Run("", blocks: Block("VB.TextBox", "Text1", 0)
            + Block("P.Dial", "uc1", 1) + Block(TreeView, "First", 2)
            + Block("VB.CommandButton", "Command1", 3), activate: true);
        run.Named("Text1").IsFocused.Should().BeTrue();
        foreach (var name in new[] { "uc1", "Command1", "Text1" })
        {
            run.Key(Key.Tab);
            run.Named(name).IsFocused.Should().BeTrue($"Tab should focus {name}");
        }
    }
}
