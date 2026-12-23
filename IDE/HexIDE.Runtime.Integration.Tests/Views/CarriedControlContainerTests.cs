using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions.Execution;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class CarriedControlContainerTests
{
    private const string UpDown = """
        Begin MSComCtl2.UpDown UpDown1
            Left = 150
            Top = 450
            Width = 255
            Height = 495
        End
        """;

    private const string UpDownLoadEvents = """
        Private Sub Form_Load()
            UpDown1.Value = 4
            Debug.Print "load"
        End Sub
        Private Sub Form_Activate()
            Debug.Print "activate"
        End Sub
        Private Sub UpDown1_Change()
            Debug.Print "change"
        End Sub
        """;

    private const string FormUpDownChange = """
        Private Sub UpDown1_Change()
            Debug.Print "form"
        End Sub
        """;

    private const string UserControlUpDownChange = """
        Private Sub UpDown1_Change()
            Debug.Print "user control"
        End Sub
        """;

    // #7504 applies the saved container rule to carried controls. See #2064 for Container reads and
    // in-box-controls-the-updown.md for the UpDown's saved geometry.
    [AvaloniaTheory]
    [InlineData("VB.PictureBox", true)]
    [InlineData("VB.Frame", true)]
    [InlineData("VB.PictureBox", false)]
    public async Task A_saved_UpDown_uses_its_own_container(string containerType, bool nested)
    {
        var form = ReadForm(Container(containerType, nested ? UpDown : "") + (nested ? "" : "\n" + UpDown));
        using var cancel = new CancellationTokenSource();
        var run = VBLoader.RunForm(form, cancel.Token, out var window);
        try
        {
            window.SetRenderScaling(1.5);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var canvas = ((DockPanel)window.Content!).Children.OfType<Canvas>().Single();
            var spin = window.GetVisualDescendants().OfType<VBUpDown>().Single();
            var owner = nested ? "Holder" : "Form1";
            var context = window.Context;
            var values = await ContainerRuntimeHarness.Run(context.ExecutionContext, context.InstanceEnv, $"""
                Debug.Print UpDown1.Container Is {owner}, UpDown1.Left, UpDown1.Top
                """);
            using var assertions = new AssertionScope();
            values.Select(value => value.Value).Should().Equal(true, 150f, 450f);

            var host = nested ? ContainerRuntimeHarness.HostOf(canvas, "Holder") : canvas;
            var position = spin.TranslatePoint(default, canvas)!.Value;
            var origin = host.TranslatePoint(default, canvas)!.Value;
            position.Should().Be(origin + new Vector(10, 30));
            var localBounds = new Rect(spin.TranslatePoint(default, host)!.Value, spin.Bounds.Size);
            new Rect(host.Bounds.Size).Contains(localBounds).Should().BeTrue();
            IsDrawn(spin).Should().BeTrue();

            await ContainerRuntimeHarness.Run(context.ExecutionContext, context.InstanceEnv, "Holder.Visible = False");
            Dispatcher.UIThread.RunJobs();
            IsDrawn(spin).Should().Be(!nested);

            var moved = await ContainerRuntimeHarness.Run(context.ExecutionContext, context.InstanceEnv, """
                Holder.Move 900, 450
                Holder.Visible = True
                Debug.Print UpDown1.Left, UpDown1.Top
                """);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            IsDrawn(spin).Should().BeTrue();
            spin.TranslatePoint(default, canvas).Should().Be(nested ? position + new Vector(40, 20) : position);
            moved.Select(value => value.Value).Should().Equal(150f, 450f);
        }
        finally
        {
            cancel.Cancel();
            Dispatcher.UIThread.RunJobs();
            await run;
        }
    }

    // Hidden containers stay attached so their controls can still dispatch events.
    private static bool IsDrawn(Visual visual) =>
        visual.IsEffectivelyVisible && visual.GetSelfAndVisualAncestors().All(ancestor => ancestor.Opacity > 0);

    // #7504 round 2. See #1010 for TextBox Change in Load and #2458 for UpDown Change there.
    [AvaloniaTheory]
    [InlineData("VB.PictureBox", "VB.TextBox", "Text1", "Text = \"x\"")]
    [InlineData("VB.Frame", "VB.TextBox", "Text1", "Text = \"x\"")]
    [InlineData("VB.PictureBox", "MSComCtl2.UpDown", "UpDown1", "Value = 4")]
    [InlineData("VB.Frame", "MSComCtl2.UpDown", "UpDown1", "Value = 4")]
    public void Event_route_reaches_the_form_during_Load(string container, string type, string control, string assignment)
    {
        var child = type == "MSComCtl2.UpDown" ? UpDown : UserControlKeyTests.Block(type, control, 1);
        var form = ReadForm(Container(container, child), $$"""
            Private Sub Form_Load()
                {{control}}.{{assignment}}
                Debug.Print "load"
            End Sub
            Private Sub Form_Activate()
                Debug.Print "activate"
            End Sub
            Private Sub {{control}}_Change()
                Debug.Print "change"
            End Sub
            """);
        using var run = new UserControlKeyTests.Run(form, activate: true);
        run.Faults.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
        run.Lib.Printed.Select(value => value.Value).Should().Equal("change", "load", "activate");
    }

    // #7504 round 2 measures the HexIDE event route for a control declared by the form and hosted by a UserControl.
    [AvaloniaTheory]
    [InlineData("VB.CommandButton", "Command1", "Click", "Value = True")]
    [InlineData("MSComCtl2.UpDown", "UpDown1", "Change", "Value = 4")]
    public async Task Event_route_uses_the_declaring_form_inside_a_UserControl(string type, string control, string eventName, string assignment)
    {
        var child = type == "MSComCtl2.UpDown" ? UpDown : UserControlKeyTests.Block(type, control, 1);
        string Handler(string module) => $"Private Sub {control}_{eventName}()\nDebug.Print \"{module}\"\nEnd Sub\n";
        using var run = RunWithUserControl(child, Handler("form"), Handler("user control"));
        await run.Code($"{control}.{assignment}");
        run.Lib.Printed.Select(value => value.Value).Should().Equal("form");
    }

    // #7504 round 2 and the ControlContainer measurement in usercontrol-containers-drawing-and-events.md.
    [AvaloniaFact]
    public async Task A_carried_UpDown_reads_its_saved_UserControl_as_Container()
    {
        using var run = RunWithUserControl(UpDown);
        await run.Code("Debug.Print UpDown1.Container Is UserControl11");
        run.Lib.Printed.Should().Equal(new Vb6Value(true));
    }

    private static UserControlKeyTests.Run RunWithUserControl(string child, string formCode = "", string controlCode = "") =>
        new("ControlContainer = -1", formCode, controlCode, controlName: "UserControl1",
            blocks: UserControlKeyTests.Block("P.UserControl1", "UserControl11", 0, child));

    // #7504 round 3. Measured in SP6, native and p-code (oracle PR #7598): a TextBox and an UpDown inside a Frame or
    // PictureBox read Visible False in Form_Load and True in Form_Activate. The Animation and DTPicker rows are reasoned.
    [AvaloniaTheory]
    [InlineData("VB.Frame", "VB.TextBox")]
    [InlineData("VB.PictureBox", "VB.TextBox")]
    [InlineData("VB.Frame", "MSComCtl2.UpDown")]
    [InlineData("VB.PictureBox", "MSComCtl2.UpDown")]
    [InlineData("VB.Frame", "MSComCtl2.Animation")]
    [InlineData("VB.Frame", "MSComCtl2.DTPicker")]
    public void A_saved_control_follows_the_forms_visibility_during_startup(string container, string type)
    {
        var form = ReadForm(Container(container, UserControlKeyTests.Block(type, "Child1", 1)), """
            Private Sub Form_Load()
                Debug.Print Child1.Visible
            End Sub
            Private Sub Form_Activate()
                Debug.Print Child1.Visible
            End Sub
            """);
        using var run = new UserControlKeyTests.Run(form, activate: true);
        run.Faults.Should().BeEmpty();
        run.CompileErrors.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
        run.Lib.Printed.Should().Equal(new Vb6Value(false), new Vb6Value(true));
    }

    // #7504 round 3. Changing Container changes the host and preserves the declaration in the form.
    [AvaloniaFact]
    public async Task An_UpDown_moved_into_a_UserControl_still_raises_Change_in_the_form()
    {
        var userControl = UserControlKeyTests.Block("P.UserControl1", "UserControl11", 0);
        using var run = new UserControlKeyTests.Run("ControlContainer = -1", FormUpDownChange, UserControlUpDownChange,
            controlName: "UserControl1", blocks: userControl + UpDown + "\n");
        await run.Code("""
            Set UpDown1.Container = UserControl11
            UpDown1.Value = 4
            Debug.Print UpDown1.Container Is UserControl11
            """);
        run.Lib.Printed.Should().Equal(new Vb6Value("form"), new Vb6Value(true));
    }

    // #7504 round 3 exercises the carried Toolbar's own reader with a nested Frame and a project UserControl.
    [AvaloniaFact]
    public void An_UpDown_inside_a_Toolbars_Frame_raises_Change_in_Form_Load()
    {
        var form = ReadForm(Toolbar(Container("VB.Frame", UpDown)), UpDownLoadEvents);
        using var run = new UserControlKeyTests.Run(form, activate: true);
        run.Faults.Should().BeEmpty();
        run.CompileErrors.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
        run.Lib.Printed.Select(value => value.Value).Should().Equal("change", "load", "activate");
    }

    [AvaloniaFact]
    public async Task An_UpDown_inside_a_Toolbars_UserControl_keeps_its_form_handler_and_UserControl_owner()
    {
        var userControl = UserControlKeyTests.Block("P.UserControl1", "UserControl11", 0, UpDown);
        using var run = new UserControlKeyTests.Run("ControlContainer = -1", FormUpDownChange, UserControlUpDownChange,
            controlName: "UserControl1", blocks: Toolbar(userControl));
        await run.Code("UpDown1.Value = 4");
        using var assertions = new AssertionScope();
        run.Lib.Printed.Should().Equal(new Vb6Value("form"));
        Func<Task> readContainer = () => run.Code("Debug.Print UpDown1.Container Is UserControl11");
        await readContainer.Should().NotThrowAsync();
        run.Lib.Printed.Should().Equal(new Vb6Value("form"), new Vb6Value(true));
    }

    private static string Toolbar(string children) =>
        UserControlKeyTests.Block("MSComctlLib.Toolbar", "Toolbar1", 0, children, extra: "Align = 1");

    private const string UpDownType = "MSComCtl2.UpDown";
    private const string FlatScrollBarType = "MSComCtl2.FlatScrollBar";

    // #7529, VB6 SP6 native, p-code and IDE (oracle PR #7837). The two modelled OCXs already follow the saved lists.
    [AvaloniaTheory]
    [InlineData(UpDownType, 0, "")]
    [InlineData(UpDownType, 1, "")]
    [InlineData("MSComCtl2.DTPicker", 0, "")]
    [InlineData("MSComCtl2.DTPicker", 1, "")]
    [InlineData("MSComCtl2.Animation", 0, "")]
    [InlineData("MSComCtl2.Animation", 1, "")]
    [InlineData("MSComctlLib.ListView", 0, "")]
    [InlineData("MSComctlLib.ListView", 1, "")]
    [InlineData(FlatScrollBarType, 0, "Orientation = 1")]
    [InlineData(FlatScrollBarType, 1, "Orientation = 1")]
    [InlineData(FlatScrollBarType, 0, "Orientation = 0")] // #7529's alternate file spelling.
    [InlineData(FlatScrollBarType, 1, "Orientation = 0")]
    [InlineData("VB.TextBox", 0, "")]
    [InlineData("VB.TextBox", 1, "")]
    public async Task Saved_SSTab_pages_move_their_controls_and_keep_OCX_TabStops(string type, int showing, string extra)
    {
        const string positions = "Debug.Print PageChild0.Left, PageChild1.Left";
        var read = type == FlatScrollBarType ? positions : positions + "\nDebug.Print PageChild0.TabStop, PageChild1.TabStop";
        read += "\nDebug.Print Button0.Left, Button1.Left, Button0.TabStop, Button1.TabStop";
        using var run = new UserControlKeyTests.Run(ReadForm(SSTabPair(type, showing, extra: extra), $"""
            Private Sub Form_Load()
                {read}
            End Sub
            """));
        run.Faults.Should().BeEmpty();
        run.CompileErrors.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();

        void Check(int page)
        {
            float left0 = page == 0 ? 330 : -74670;
            float left1 = page == 1 ? 330 : -74670;
            object[] expected = type == FlatScrollBarType ? [left0, left1]
                : [left0, left1, type != "VB.TextBox" || page == 0, type != "VB.TextBox" || page == 1];
            run.Lib.Printed.Select(value => value.Value)
                .Should().Equal([.. expected, left0, left1, page == 0, page == 1], "page {0} is showing", page);
            run.Lib.Printed.Clear();
        }

        Check(showing);
        foreach (var page in new[] { 1, 0, 1, 0 })
        {
            await run.Code($"Tabs1.Tab = {page}\n{read}");
            Check(page);
        }

        if (type == FlatScrollBarType)
        {
            Func<Task> readTabStop = () => run.Code("Debug.Print PageChild0.TabStop");
            (await readTabStop.Should().ThrowAsync<VBRunTimeException>()).Which.Error.ErrNo
                .Should().Be(438);
        }
    }

    // The OCXs in #7529 keep their extender TabStop while the page is away.
    [AvaloniaTheory]
    [InlineData(UpDownType)]
    [InlineData("MSComCtl2.DTPicker")]
    [InlineData("MSComCtl2.Animation")]
    public async Task TabStop_assigned_on_a_hidden_page_is_kept_when_it_returns(string type)
    {
        using var run = new UserControlKeyTests.Run(ReadForm(SSTabPair(type, 0)));
        await run.Code("""
            Tabs1.Tab = 1
            Debug.Print PageChild0.TabStop
            PageChild0.TabStop = False
            Debug.Print PageChild0.TabStop
            Tabs1.Tab = 0
            Debug.Print PageChild0.Left, PageChild0.TabStop
            Tabs1.Tab = 1
            PageChild0.TabStop = True
            Tabs1.Tab = 0
            Debug.Print PageChild0.TabStop
            """);
        run.Lib.Printed.Select(value => value.Value).Should().Equal(true, false, 330f, false, true);
    }

    // Exercise the real Tab route for #7529, including the form-wide route with a project UserControl.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tab_skips_a_hidden_UpDown_even_when_its_TabStop_is_true(bool withUserControl)
    {
        var blocks = SSTabPair(UpDownType, 0) + UserControlKeyTests.Block("VB.CommandButton", "NextButton", 5);
        using var run = withUserControl
            ? new UserControlKeyTests.Run("CanGetFocus = 0", activate: true,
                blocks: blocks + UserControlKeyTests.Block("P.Dial", "Dial1", 6))
            : new UserControlKeyTests.Run(ReadForm(blocks), activate: true);
        await run.Code("PageChild1.TabStop = True");
        run.Named("PageChild0").Focus().Should().BeTrue();
        run.Key(Key.Tab);
        run.Named("NextButton").IsFocused.Should().BeTrue();
    }

    // #7529 exercises the same saved page lookup through each kind of host.
    [AvaloniaTheory]
    [InlineData("VB.Frame")]
    [InlineData("VB.PictureBox")]
    [InlineData("TabDlg.SSTab")]
    [InlineData("MSComctlLib.Toolbar")]
    public async Task An_UpDown_follows_the_pages_of_a_nested_SSTab(string host)
    {
        var inner = SSTabPair(UpDownType, 0);
        var blocks = host switch
        {
            "TabDlg.SSTab" => SSTab("OuterTab", "Tab(0).Control(0) = \"Tabs1\"\nTab(0).ControlCount = 1", inner),
            "MSComctlLib.Toolbar" => Toolbar(inner),
            _ => Container(host, inner),
        };
        using var run = new UserControlKeyTests.Run(ReadForm(blocks));
        await run.Code("""
            Debug.Print PageChild1.Left
            Tabs1.Tab = 1
            Debug.Print PageChild1.Left, PageChild0.Left
            """);
        run.Lib.Printed.Select(value => value.Value).Should().Equal(-74670f, 330f, -74670f);
    }

    [AvaloniaFact]
    public void An_UpDown_follows_its_SSTab_page_on_an_MDI_child()
    {
        var run = MDIChildRuntimeTests.Run("""
            Form1.Show
            Debug.Print Form1.PageChild1.Left
            Form1.Tabs1.Tab = 1
            Debug.Print Form1.PageChild1.Left
            Debug.Print Form1.PageChild0.Left
            """, designerLines: SSTabPair(UpDownType, 0), errorSink: Substitute.For<IDeserializeErrorSink>());
        run.Errors.Should().BeEmpty();
        run.Log.Select(line => line.Trim()).Should().ContainInOrder("-74670", "330", "-74670");
    }

    // #7529 and the SSTab oracle's loading row D. This checks the existing load step for a file without flags.
    [AvaloniaTheory]
    [InlineData(UpDownType)]
    [InlineData("VB.TextBox")]
    public async Task Missing_ControlEnabled_lines_leave_tab_zero_including_carried_children(string type)
    {
        using var run = new UserControlKeyTests.Run(ReadForm(SSTabPair(type, 1, includeFlags: false)));
        await run.Code("""
            Debug.Print PageChild0.Left, PageChild1.Left, Button0.Left, Button1.Left
            Tabs1.Tab = 0
            Debug.Print PageChild0.Left, PageChild1.Left, Button0.Left, Button1.Left
            """);
        run.Lib.Printed.Select(value => value.Value).Should()
            .Equal(-74670f, -74670f, -74670f, -74670f, 330f, 330f, 330f, 330f);
    }

    // #7529 and the SSTab oracle's loading row G. Without a saved list, the initially off-page control stays there.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_unlisted_UpDown_stays_off_page(bool includeFlags)
    {
        using var run = new UserControlKeyTests.Run(ReadForm(SSTabPair(UpDownType, 0,
            includeFlags: includeFlags, includeLists: false)));
        foreach (var page in new[] { 1, 0, 1, 0 })
            await run.Code($"Tabs1.Tab = {page}\nDebug.Print PageChild1.Left, PageChild1.TabStop");
        run.Lib.Printed.Select(value => value.Value).Should()
            .Equal(-74670f, true, -74670f, true, -74670f, true, -74670f, true);
    }

    // The UpDown in #7529 keeps its Visible and Enabled values off-page (oracle PR #7837).
    [AvaloniaFact]
    public async Task A_hidden_UpDown_stays_Visible_and_Enabled()
    {
        using var run = new UserControlKeyTests.Run(ReadForm(SSTabPair(UpDownType, 0)));
        await run.Code("""
            Debug.Print PageChild1.Visible, PageChild1.Enabled
            Tabs1.Tab = 1
            Debug.Print PageChild0.Visible, PageChild0.Enabled
            """);
        run.Lib.Printed.Select(value => value.Value).Should().Equal(true, true, true, true);
    }

    private static string SSTabPair(string type, int showing, string extra = "", bool includeFlags = true, bool includeLists = true)
    {
        string Metadata(int page) =>
            (includeFlags ? $"Tab({page}).ControlEnabled = {(page == showing ? -1 : 0)}\n" : "")
            + (includeLists && page < 2 ? $"""
                Tab({page}).Control(0) = "Button{page}"
                Tab({page}).Control(1) = "PageChild{page}"
                Tab({page}).ControlCount = 2
                """ + "\n" : "");
        string Child(string controlType, string name, int tabIndex, int left, string properties = "") => $"""
            Begin {controlType} {name}
                Left = {left}
                Top = {tabIndex * 600}
                Width = 1200
                Height = 375
                TabIndex = {tabIndex}
                {properties}
            End
            """ + "\n";
        string Children(int page)
        {
            var left = page == showing || !includeFlags && includeLists ? 330 : -74670;
            return Child("VB.CommandButton", $"Button{page}", page * 2 + 1, left)
                + Child(type, $"PageChild{page}", page * 2 + 2, left, extra);
        }
        return SSTab("Tabs1", $"Tab = {showing}\n{Metadata(0)}{Metadata(1)}{Metadata(2)}",
            Children(0) + Children(1));
    }

    private static string SSTab(string name, string metadata, string children) => $"""
        Begin TabDlg.SSTab {name}
            Left = 120
            Top = 0
            Width = 2700
            Height = 2850
            TabIndex = 0
        {metadata}
        {children}
        End
        """ + "\n";

    [AvaloniaTheory]
    [InlineData("VB.CommandButton")]
    [InlineData("VB.Menu")]
    public void A_carried_control_without_a_child_host_refuses_with_its_saved_container(string containerType) =>
        Refusal(Container(containerType, UpDown))
            .Should().Be($"HexIDE cannot create UpDown1, inside Holder ({containerType}).");

    [AvaloniaTheory]
    [InlineData("MSWinsockLib.Winsock", 6394)]
    [InlineData("InetCtlsObjects.Inet", 6395)]
    public void An_uncreatable_network_control_names_its_issue(string type, int issue) =>
        Refusal($"""
            Begin {type} Network1
                Left = 150
                Top = 450
            End
            """)
            .Should().Be($"HexIDE cannot create Network1 ({type}), which isn't implemented yet (#{issue}).");

    [AvaloniaTheory]
    [InlineData("MSWinsockLib.Winsock", "Winsock1", 6394)]
    [InlineData("InetCtlsObjects.Inet", "Inet1", 6395)]
    public void An_uncreatable_network_control_names_its_saved_Frame(string type, string name, int issue) =>
        Refusal(Container("VB.Frame", $"""
            Begin {type} {name}
                Left = 150
                Top = 450
            End
            """))
            .Should().Be($"HexIDE cannot create {name}, inside Holder (VB.Frame), which isn't implemented yet (#{issue}).");

    // The saved container is named as its file spells it, VB5's ComctlLib included (#824).
    [AvaloniaTheory]
    [InlineData("MSComctlLib.ProgressBar")]
    [InlineData("ComctlLib.ProgressBar")]
    public void A_refusal_names_its_saved_containers_library_as_saved(string type) =>
        Refusal($"""
            Begin {type} Holder
                Left = 300
                Top = 150
                Width = 3000
                Height = 300
                Begin MSWinsockLib.Winsock Winsock1
                    Left = 150
                    Top = 450
                End
            End
            """)
            .Should().Be($"HexIDE cannot create Winsock1, inside Holder ({type}), which isn't implemented yet (#6394).");

    [AvaloniaTheory]
    [InlineData("VB.CommandButton", false)]
    [InlineData("VB.PictureBox", true)]
    public async Task Unhostable_carried_controls_are_all_refused_before_placement_or_Initialize(string type, bool detached)
    {
        var controls = UserControlKeyTests.Block("VB.TextBox", "Text1", 0)
            + Container(type, UpDown + "\n" + UpDown.Replace("UpDown1", "UpDown2"));
        var form = ReadForm(controls, InitializeMarker);
        if (detached)
        {
            var holder = form.Components.Single(component => component.GetPropertyOrDefault(VBProperties.NameProperty) == "Holder");
            holder.SetContainer(new ComponentInstance(FrameComponentClass.Instance, "Detached"));
        }
        await AssertRefusedBeforePlacement(form, $"""
            HexIDE cannot create UpDown1, inside Holder ({type}).
            HexIDE cannot create UpDown2, inside Holder ({type}).
            """);
    }

    // #7504 round 3: even within an uncreatable subtree, the refusal names the immediate saved parent.
    [AvaloniaFact]
    public async Task A_refusal_names_each_controls_immediate_saved_parent()
    {
        var form = ReadForm(UserControlKeyTests.Block("VB.TextBox", "Text1", 0) + Container("VB.Frame", """
            Begin Missing.Grid Grid1
                Begin VB.Frame Inner
                    BeginProperty Font
                        Name = "Arial"
                    EndProperty
                    Begin MSWinsockLib.Winsock Winsock1
                        Left = 150
                    End
                End
            End
            """), InitializeMarker);
        await AssertRefusedBeforePlacement(form, """
            HexIDE cannot create Grid1, inside Holder (VB.Frame).
            HexIDE cannot create Inner, inside Grid1 (Missing.Grid).
            HexIDE cannot create Winsock1, inside Inner (VB.Frame), which isn't implemented yet (#6394).
            """);
    }

    private const string InitializeMarker = """
        Private Sub Form_Initialize()
            Debug.Print "initialized"
        End Sub
        """;

    private static async Task AssertRefusedBeforePlacement(FormDefinition form, string message)
    {
        var library = new UserControlKeyTests.Library();
        var window = new UserControlKeyTests.RunWindow();
        var context = new VBWindowContext(library) { Window = window };
        window.Context = context;
        try
        {
            Func<Task> start = async () =>
            {
                VBLoader.PrepareForm(form, context, window.SetContent, null);
                await context.StartAsync();
            };
            var refusal = (await start.Should().ThrowExactlyAsync<NotImplementedException>()).Which;
            using var assertions = new AssertionScope();
            refusal.Message.ReplaceLineEndings().Should().Be(message.ReplaceLineEndings());
            context.InstanceEnv.TryGetOwnVariableLocation("Holder", out _).Should().BeFalse();
            context.InstanceEnv.TryGetOwnVariableLocation("Text1", out _).Should().BeFalse();
            window.Content.Should().BeNull();
            library.Printed.Should().BeEmpty();
        }
        finally
        {
            context.Program?.Abandon();
            window.Close();
        }
    }

    private static string Refusal(string controls)
    {
        var form = ReadForm(controls);
        using var cancel = new CancellationTokenSource();
        Action load = () => _ = VBLoader.RunForm(form, cancel.Token, out _);
        try
        {
            var error = Record.Exception(load);
            return error.Should().BeOfType<NotImplementedException>("loading the form should refuse with the control name, but it reported {0}",
                error?.Message).Which.Message;
        }
        finally
        {
            cancel.Cancel();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static string Container(string type, string children) => $"""
        Begin {type} Holder
            Caption = "Holder"
            Left = 300
            Top = 150
            Width = 3000
            Height = 1500
        {children}
        End
        """;

    private static FormDefinition ReadForm(string controls, string code = "")
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var source = $"""
            VERSION 5.00
            Begin VB.Form Form1
                ClientWidth = 4560
                ClientHeight = 3015
            {controls}
            End
            Attribute VB_Name = "Form1"
            {code}
            """;
        var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"),
            Substitute.For<IDeserializeErrorSink>())!;
        project.AddForm(form);
        return form;
    }
}
