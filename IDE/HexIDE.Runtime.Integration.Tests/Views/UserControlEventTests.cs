using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #6556, measured on VB6 SP6 native and p-code in https://github.com/hexide-io/HexIDE/pull/6559.
public partial class UserControlKeyTests
{
    private const string UserControlEventCode = """
        Public Event Changed(ByVal n As Long)
        Public Sub FireNow(ByVal n As Long)
            Debug.Print "before" & n
            RaiseEvent Changed(n)
            Debug.Print "after" & n
        End Sub

        """;

    private const string LoadingUserControlEvents = """
        Private Sub UserControl_Initialize()
            FireNow 101
        End Sub
        Private Sub UserControl_ReadProperties(PropBag As PropertyBag)
            FireNow 103
        End Sub
        Private Sub UserControl_Resize()
            FireNow 105
        End Sub
        """;

    private const string SingleUserControlHandler = """
        Private Sub uc1_Changed(ByVal n As Long)
            Debug.Print "uc1_Changed " & n
        End Sub

        """;

    private const string UserControlArrayHandler = """
        Private Sub uca_Changed(Index As Integer, ByVal n As Long)
            Debug.Print "uca_Changed " & Index & " " & n
        End Sub

        """;

    [AvaloniaFact]
    public void Raises_in_Initialize_ReadProperties_and_Resize_during_form_load_are_lost()
    {
        using var run = new Run("", formCode: SingleUserControlHandler, controlCode: UserControlEventCode + LoadingUserControlEvents);

        run.Lib.Printed.Select(v => v.Value).Should().Equal("before101", "after101", "before103", "after103", "before105", "after105");
    }

    [AvaloniaFact]
    public void Raises_in_Show_reach_the_forms_handlers_before_Activate()
    {
        using var run = new Run("", activate: true,
            blocks: Block("P.Dial", "uc1", 1) + Block("P.Dial", "uc2", 2)
                + ArrayBlock.Replace("uc1", "uca") + Block("P.Dial", "uca", 4, extra: "Index = 1"),
            formCode: SingleUserControlHandler + UserControlArrayHandler + """
                Private Sub uc2_Changed(ByVal n As Long)
                    Debug.Print "uc2_Changed " & n
                End Sub
                Private Sub Form_Load()
                    Debug.Print "load"
                End Sub
                Private Sub Form_Activate()
                    Debug.Print "activate"
                End Sub
                """,
            controlCode: UserControlEventCode + """
                Private Sub UserControl_Show()
                    FireNow 104
                End Sub
                """);

        run.Lib.Printed.Select(v => v.Value).Should().Equal("load",
            "before104", "uc1_Changed 104", "after104",
            "before104", "uc2_Changed 104", "after104",
            "before104", "uca_Changed 0 104", "after104",
            "before104", "uca_Changed 1 104", "after104", "activate");
    }

    [AvaloniaFact]
    public void A_placed_UserControls_event_runs_the_form_handler_synchronously()
    {
        using var run = new Run("", formCode: SingleUserControlHandler, controlCode: UserControlEventCode);

        ((VBUserControl)run.Named("uc1")).ExecuteSub("FireNow", [new Vb6Value(11)]);

        run.Lib.Printed.Select(v => v.Value).Should().Equal("before11", "uc1_Changed 11", "after11");
    }

    [AvaloniaFact]
    public async Task StepInto_a_UserControls_raise_to_its_form_keeps_the_existing_stops()
    {
        // #8471: the oracle's "Not measured" list includes events a UserControl raises to its form.
        using var run = new Run("", formCode: SingleUserControlHandler + """
            Private Sub Form_Click()
                uc1.FireNow 11
            End Sub
            """, controlCode: UserControlEventCode);
        var form = run.Context.FormInstance!.ClassDef;
        var control = ((VBUserControl)run.Named("uc1")).Context!.FormInstance!.ClassDef;
        var click = form.PrePass.Procedures["Form_Click"].Declaration!.Start.Line;
        var handler = form.PrePass.Procedures["uc1_Changed"].Declaration!.Start.Line;
        var fire = control.PrePass.Procedures["FireNow"].Declaration!.Start.Line;
        var dbg = new DebugController { TimeSliceMs = null };
        run.Context.Interpreter!.DebugController = dbg;
        var stops = new List<(string Module, int Line)>();
        dbg.SetBreakpoints(control.Name, [fire + 2]);
        dbg.Stopped += info => { stops.Add((info.Module, info.Line)); dbg.StepInto(); };

        await run.Context.ControlEvent("Form_Click").WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        stops.Should().Equal((control.Name, fire + 2), (form.Name, handler + 1), (form.Name, handler + 2),
            (control.Name, fire + 3), (control.Name, fire + 4), (form.Name, click + 2));
        run.Lib.Printed.Select(v => v.Value).Should().Equal("before11", "uc1_Changed 11", "after11");
    }

    [AvaloniaFact]
    public async Task StepInto_a_class_raise_reaches_its_UserControl_listeners_declaration()
    {
        // #8471's class RaiseEvent path, with the handler in a placed UserControl.
        var form = Run.BuildForm("", """
            Private Sub Form_Click()
                uc1.FireFromClass
            End Sub
            """, """
            Private WithEvents c As Source
            Public Sub FireFromClass()
                Set c = New Source
                c.Fire
            End Sub
            Private Sub c_Hit(ByVal n As Long)
                Debug.Print n
            End Sub
            """, "", false, null, "", null, "Dial", null, "VB.Form");
        var source = new ModuleDefinition(form.Owner, "Source", ModuleKind.ClassModule);
        source.UpdateCode("Public Event Hit(ByVal n As Long)\nPublic Sub Fire()\nRaiseEvent Hit(5)\nEnd Sub\n");
        form.Owner.AddModule(source);
        using var run = new Run(form);
        var control = ((VBUserControl)run.Named("uc1")).Context!.FormInstance!.ClassDef;
        var handler = control.PrePass.Procedures["c_Hit"].Declaration!.Start.Line;
        var call = control.PrePass.Procedures["FireFromClass"].Declaration!.Start.Line;
        var formModule = run.Context.FormInstance!.ClassDef;
        var click = formModule.PrePass.Procedures["Form_Click"].Declaration!.Start.Line;
        var interpreter = run.Context.Interpreter!;
        interpreter.Modules.TryGet("Source", out var sourceModule).Should().BeTrue();
        var fire = sourceModule.PrePass.Procedures["Fire"].Declaration!.Start.Line;
        var dbg = new DebugController { TimeSliceMs = null };
        interpreter.DebugController = dbg;
        var stops = new List<(string Module, int Line)>();
        dbg.SetBreakpoints(sourceModule.Name, [fire + 1]);
        dbg.Stopped += info => { stops.Add((info.Module, info.Line)); dbg.StepInto(); };

        await run.Context.ControlEvent("Form_Click").WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        run.Lib.Printed.Select(v => v.Value).Should().Equal(5L);
        stops.Should().Equal((sourceModule.Name, fire + 1), (control.Name, handler), (control.Name, handler + 1),
            (control.Name, handler + 2), (sourceModule.Name, fire + 2), (control.Name, call + 3), (formModule.Name, click + 2));
    }

    [AvaloniaFact]
    public void A_placed_UserControl_array_element_passes_its_index_first()
    {
        using var run = new Run("", blocks: ArrayBlock.Replace("uc1", "uca") + Block("P.Dial", "uca", 2, extra: "Index = 1"),
            formCode: UserControlArrayHandler, controlCode: UserControlEventCode);
        var element = run.Context.FormInstance!.Controls!.All.OfType<VBUserControl>().Single(c => VBProps.GetIndex(c) == 1);

        element.ExecuteSub("FireNow", [new Vb6Value(12)]);

        run.Lib.Printed.Select(v => v.Value).Should().Equal("before12", "uca_Changed 1 12", "after12");
    }

    [AvaloniaFact]
    public async Task Raises_in_Initialize_ReadProperties_and_Resize_during_array_Load_are_lost()
    {
        using var run = new Run("", blocks: ArrayBlock.Replace("uc1", "uca"), formCode: UserControlArrayHandler,
            controlCode: UserControlEventCode + LoadingUserControlEvents);
        run.Lib.Printed.Clear();

        await run.Code("Load uca(2)");

        // #4337 also measured Resize before ReadProperties. This test pins delivery, independently of that order.
        run.Lib.Printed.Select(v => v.Value).Should().BeEquivalentTo(["before101", "after101", "before103", "after103", "before105", "after105"]);
    }

    [AvaloniaFact]
    public async Task A_loaded_UserControl_array_element_delivers_its_event_after_Load_returns()
    {
        using var run = new Run("", blocks: ArrayBlock.Replace("uc1", "uca"), formCode: UserControlArrayHandler,
            controlCode: UserControlEventCode);
        await run.Code("Load uca(1)");
        var element = run.Context.FormInstance!.Controls!.All.OfType<VBUserControl>().Single(c => VBProps.GetIndex(c) == 1);

        element.ExecuteSub("FireNow", [new Vb6Value(22)]);

        run.Lib.Printed.Select(v => v.Value).Should().Equal("before22", "uca_Changed 1 22", "after22");
    }
}
