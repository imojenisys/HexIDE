using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions.Execution;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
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

    [AvaloniaTheory]
    [InlineData("VB.CommandButton", false)]
    [InlineData("VB.PictureBox", true)]
    public async Task Unhostable_carried_controls_are_all_refused_before_placement_or_Initialize(string type, bool detached)
    {
        var controls = UserControlKeyTests.Block("VB.TextBox", "Text1", 0)
            + Container(type, UpDown + "\n" + UpDown.Replace("UpDown1", "UpDown2"));
        var form = ReadForm(controls, """
            Private Sub Form_Initialize()
                Debug.Print "initialized"
            End Sub
            """);
        if (detached)
        {
            var holder = form.Components.Single(component => component.GetPropertyOrDefault(VBProperties.NameProperty) == "Holder");
            holder.SetContainer(new ComponentInstance(FrameComponentClass.Instance, "Detached"));
        }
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
            refusal.Message.ReplaceLineEndings().Should().Be($"""
                HexIDE cannot create UpDown1, inside Holder ({type}).
                HexIDE cannot create UpDown2, inside Holder ({type}).
                """.ReplaceLineEndings());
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
