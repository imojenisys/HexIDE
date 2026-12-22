using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using HexIDE.IDE;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

using HexIDE.Integration.Tests.Views;

namespace HexIDE.Runtime.Integration.Tests.Views;

// vb6.exe SP6, native and p-code: oracle "What a Timer has at run time" (#801).
public class TimerMemberTests
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           Begin VB.Timer Timer1
              Enabled = 0
              Interval = 1000
              Tag = "t1"
           End
           Begin VB.Timer Timer2
              Index = 0
              Interval = 250
           End
           Begin VB.HScrollBar HScroll1
              Max = 100
           End
           Begin VB.VScrollBar VScroll1
              Max = 100
           End
        End
        Attribute VB_Name = "Form1"
        """;

    [AvaloniaTheory]
    [InlineData("Width")]
    [InlineData("Height")]
    [InlineData("Visible")]
    [InlineData("MousePointer")]
    [InlineData("RightToLeft")]
    [InlineData("Font")]
    [InlineData("BackColor")]
    [InlineData("Container")]
    [InlineData("hWnd")]
    public async Task Absent_reads_raise_trappable_438_by_every_route(string member)
    {
        foreach (var target in new[] { "Timer1", "Timer2(0)", "o" })
        {
            var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
            var result = await ContainerRuntimeHarness.Run(ctx, env,
                $"Dim o As Object\nSet o = Timer1\nOn Error Resume Next\nDim v\n"
                + (member is "Font" or "Container" ? "Set " : "")
                + $"v = {target}.{member}\nDebug.Print Err.Number\n");
            result.Single().Value?.ToString().Should().Be("438");
        }
    }

    // Keep the existing missing-member compile error for TabIndex (#1974, #801 review).
    [AvaloniaTheory]
    [InlineData("Timer1")]
    [InlineData("Timer2(0)")]
    public async Task TabIndex_is_refused_even_with_an_error_handler(string target)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var act = () => ContainerRuntimeHarness.Run(ctx, env,
            $"On Error Resume Next\nDebug.Print {target}.TabIndex\n");

        await act.Should().ThrowAsync<HexIDE.Runtime.Interpreter.VBMethodOrDataMemberNotFoundException>();
    }

    [AvaloniaTheory]
    [InlineData("Width = 100", "438")]
    [InlineData("Height = 100", "438")]
    [InlineData("Visible = False", "438")]
    [InlineData("Move 10, 20", "438")]
    [InlineData("Left = 50", "382")]
    [InlineData("Top = 70", "382")]
    public async Task Refused_writes_raise_measured_errors(string statement, string expected)
    {
        foreach (var target in new[] { "Timer1", "Timer2(0)", "o" })
        {
            var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
            var result = await ContainerRuntimeHarness.Run(ctx, env,
                $"Dim o As Object\nSet o = Timer1\nOn Error Resume Next\n{target}.{statement}\nDebug.Print Err.Number\n");
            result.Single().Value?.ToString().Should().Be(expected);
        }
    }

    [AvaloniaFact]
    public async Task Interval_reads_as_Long_and_multiplies_without_Integer_overflow()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var result = await ContainerRuntimeHarness.Run(ctx, env,
            "Dim o As Object\nSet o = Timer1\nDebug.Print TypeName(Timer1.Interval)\nDebug.Print TypeName(o.Interval)\nDebug.Print TypeName(Timer2(0).Interval)\nDebug.Print Timer1.Interval * 40\n");
        result.Select(v => v.Value?.ToString()).Should().Equal("Long", "Long", "Long", "40000");
    }

    [AvaloniaTheory]
    [InlineData("Timer1", "False", "t1", "Timer1", "343")]
    [InlineData("Timer2(0)", "True", "", "Timer2", "0")]
    [InlineData("o", "False", "t1", "Timer1", "343")]
    public async Task Existing_members_keep_the_measured_values(string target, string enabled, string tag, string name, string indexError)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var result = await ContainerRuntimeHarness.Run(ctx, env,
            $"Dim o As Object\nSet o = Timer1\nOn Error Resume Next\nDebug.Print {target}.Enabled\nDebug.Print {target}.Tag\nDebug.Print {target}.Name\nDim v\nv = {target}.Index\nDebug.Print Err.Number\n");
        result.Select(v => v.Value?.ToString()).Should().Equal(enabled, tag, name, indexError);
    }

    [AvaloniaTheory]
    [InlineData("Left")]
    [InlineData("Top")]
    public async Task Designer_positions_still_refuse_reads(string member)
    {
        foreach (var target in new[] { "Timer1", "Timer2(0)", "o" })
        {
            var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
            var result = await ContainerRuntimeHarness.Run(ctx, env,
                $"Dim o As Object\nSet o = Timer1\nOn Error Resume Next\nDim v\nv = {target}.{member}\nDebug.Print Err.Number\nDebug.Print Err.Description\n");
            result.Select(v => v.Value?.ToString()).Should().Equal("393", $"'{member}' property cannot be read at run time");
        }
    }

    // vb6.exe SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/7568, oracle PR #7682.
    [AvaloniaTheory]
    [InlineData("BackColor")]
    [InlineData("ForeColor")]
    public void Scroll_bar_colours_raise_438_in_the_shared_binding_table(string name)
    {
        var bar = new VBScrollBar();
        var property = name == "BackColor" ? HexIDE.Runtime.Components.VBProperties.BackColorProperty
            : HexIDE.Runtime.Components.VBProperties.ForeColorProperty;
        Action read = () => AvaloniaInteroperability.TryGet(bar, property, out _);
        Action write = () => AvaloniaInteroperability.TrySet(bar, property, new Vb6Value(255));
        read.Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(438);
        write.Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(438);
    }

    [AvaloniaTheory]
    [InlineData("Refresh")]
    [InlineData("ZOrder")]
    [InlineData("SetFocus")]
    [InlineData("Drag")]
    [InlineData("ShowWhatsThis")]
    [InlineData("OLEDrag")]
    public async Task Timer_methods_raise_trappable_438(string method)
    {
        foreach (var target in new[] { "Timer1", "o" })
        {
            var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
            var result = await ContainerRuntimeHarness.Run(ctx, env, $"""
                Dim o As Object
                Set o = Timer1
                On Error Resume Next
                {target}.{method}
                Debug.Print Err.Number
                """);
            result.Single().Value.Should().Be(438);
        }
    }

    [AvaloniaFact]
    public async Task CallByName_cannot_call_Timer_Refresh()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var result = await ContainerRuntimeHarness.Run(ctx, env, """
            Dim o As Object
            Set o = Timer1
            On Error Resume Next
            CallByName o, "Refresh", VbMethod
            Debug.Print Err.Number
            """);
        result.Single().Value.Should().Be(438);
    }

    [AvaloniaFact]
    public async Task CallByName_cannot_read_an_absent_Timer_property()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var result = await ContainerRuntimeHarness.Run(ctx, env, """
            Dim o As Object, v As Variant
            Set o = Timer1
            On Error Resume Next
            v = CallByName(o, "Width", VbGet)
            Debug.Print Err.Number
            """);
        result.Single().Value.Should().Be(438);
    }

    [AvaloniaTheory]
    [InlineData("Object")]
    [InlineData("Count")]
    [InlineData("Item")]
    [InlineData("DataBindings")]
    [InlineData("WhatsThisHelpID")]
    [InlineData("HelpContextID")]
    [InlineData("Appearance")]
    public async Task Other_Timer_members_raise_trappable_438(string member)
    {
        foreach (var target in new[] { "Timer1", "o" })
        {
            var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
            var result = await ContainerRuntimeHarness.Run(ctx, env, $"""
                Dim o As Object, v As Variant
                Set o = Timer1
                On Error Resume Next
                v = {target}.{member}
                Debug.Print Err.Number
                """);
            result.Single().Value.Should().Be(438);
        }
    }

    [AvaloniaTheory]
    [InlineData("Set o.Parent = Form2", "383")]
    [InlineData("Set o.Parent = Nothing", "383")]
    [InlineData("Set Form1.Timer1.Parent = Form2", "383")]
    [InlineData("o.Parent = Form2", "13")]
    public async Task Timer_Parent_assignments_raise_and_keep_the_owning_form(string assignment, string error)
    {
        var printed = await RunFromMain($"""
            Dim o As Object, p As Object
            Set o = Form1.Timer1
            On Error Resume Next
            {assignment}
            Debug.Print CStr(Err.Number)
            On Error GoTo 0
            Set p = o.Parent
            Debug.Print p Is Form1
            """);
        printed.Should().Equal("load", error, "True");
    }

    [AvaloniaFact]
    public async Task Reading_Timer_Parent_from_Sub_Main_loads_the_default_form()
    {
        var printed = await RunFromMain("""
            Dim p As Object
            Debug.Print "before"
            Set p = Form1.Timer1.Parent
            Debug.Print p Is Form1
            """);
        printed.Should().Equal("before", "load", "True");
    }

    [AvaloniaTheory]
    [InlineData("BackColor", false)]
    [InlineData("ForeColor", false)]
    [InlineData("BackColor", true)]
    [InlineData("ForeColor", true)]
    public async Task Scroll_bar_colours_raise_trappable_438_by_each_route(string name, bool callByName)
    {
        foreach (var bar in new[] { "HScroll1", "VScroll1" })
        foreach (var access in callByName
            ? new[] { $"v = CallByName(o, \"{name}\", VbGet)", $"CallByName o, \"{name}\", VbLet, vbRed" }
            : new[] { $"v = {bar}.{name}", $"{bar}.{name} = vbRed", $"v = o.{name}", $"o.{name} = vbRed" })
        {
            var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
            var result = await ContainerRuntimeHarness.Run(ctx, env, $"""
                Dim o As Object, v As Variant
                Set o = {bar}
                On Error Resume Next
                {access}
                Debug.Print Err.Number
                """);
            result.Single().Value.Should().Be(438, access);
        }
    }

    // The Container row in docs/vb6-fidelity-oracle/what-a-timer-has-at-run-time.md (#801).
    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("ControlContainer = -1")]
    public void Set_cannot_move_a_Timer_into_a_UserControl(string settings)
    {
        using var run = new UserControlKeyTests.Run(settings,
            blocks: UserControlKeyTests.Block("P.Dial", "uc1", 1)
                + "Begin VB.Timer Timer1\nEnabled = 0\nEnd\n",
            formCode: """
                Private Sub Probe()
                  Dim o As Object, p As Object
                  Set o = Timer1
                  On Error Resume Next
                  Set o.Container = uc1
                  Debug.Print Err.Number
                  On Error GoTo 0
                  Set p = o.Parent
                  Debug.Print p Is Me
                End Sub
                """);
        var timer = run.Named("Timer1");
        var owner = timer.Parent;
        owner.Should().NotBeNull();

        run.Context.ExecuteSub("Probe");

        run.Lib.Printed.Select(v => v.Value).Should().Equal(438L, true);
        timer.Parent.Should().BeSameAs(owner);
    }

    // The Timer row in docs/vb6-fidelity-oracle/a-control-where-a-value-is-wanted-is-its-default-member.md (#790).
    [AvaloniaFact]
    public async Task CallByName_reads_the_Timers_Boolean_default()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var printed = await ContainerRuntimeHarness.Run(ctx, env, """
            Timer1.Enabled = True
            Debug.Print CallByName(Timer1, "_Default", VbGet)
            Debug.Print TypeName(CallByName(Timer1, "_Default", VbGet))
            Timer1.Enabled = False
            Debug.Print CallByName(Timer1, "_Default", VbGet)
            """);
        printed.Select(v => v.Value).Should().Equal(true, "Boolean", false);
    }

    // The Parent Let row in docs/vb6-fidelity-oracle/what-a-timer-has-at-run-time.md (#7568).
    [AvaloniaTheory]
    [InlineData("Form1.Controls(\"Timer1\")")]
    [InlineData("timers(0)")]
    public async Task Late_bound_Parent_Let_raises_13_and_keeps_the_form(string target)
    {
        var printed = await RunFromMain($"""
            Dim timers(0) As Object, p As Object
            Set timers(0) = Form1.Timer1
            On Error Resume Next
            {target}.Parent = Form2
            Debug.Print CStr(Err.Number)
            On Error GoTo 0
            Set p = {target}.Parent
            Debug.Print p Is Form1
            """);
        printed.Should().Equal("load", "13", "True");
    }

    [AvaloniaTheory]
    [InlineData("Timer1")]
    [InlineData("Form1.Timer1")]
    [InlineData("Form1.Timer2(0)")]
    public async Task Early_bound_Parent_Let_of_a_form_refuses_pending_measurement(string target)
    {
        var act = () => RunFromMain("Form1.Probe", $"""
            Public Sub Probe()
              {target}.Parent = Form2
            End Sub
            """);
        await act.Should().ThrowAsync<NotImplementedException>().WithMessage("*#7704*");
    }

    // A removed control's property reads and writes are 735 (docs/vb6-fidelity-oracle/controls-add-and-controls-remove.md).
    [AvaloniaTheory]
    [InlineData("Timer", "Parent")]
    [InlineData("HScrollBar", "BackColor")]
    public async Task Removed_controls_refuse_Set_with_735(string control, string member)
    {
        var printed = await RunFromMain($"""
            Dim o As Object
            Set o = Form1.Controls.Add("VB.{control}", "AddedControl")
            Form1.Controls.Remove "AddedControl"
            On Error Resume Next
            Set o.{member} = Nothing
            Debug.Print CStr(Err.Number)
            """);
        printed.Should().Equal("load", "735");
    }

    // The TabIndex and ToolTipText rows in docs/vb6-fidelity-oracle/what-a-timer-has-at-run-time.md (#801).
    [AvaloniaTheory]
    [InlineData("Variant", "TabIndex")]
    [InlineData("Variant", "ToolTipText")]
    [InlineData("Control", "TabIndex")]
    [InlineData("Control", "ToolTipText")]
    public async Task Late_bound_extender_reads_raise_trappable_438(string declaration, string member)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var printed = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim o As {declaration}, v As Variant
            Set o = Timer1
            On Error Resume Next
            v = o.{member}
            Debug.Print Err.Number
            """);
        printed.Single().Value.Should().Be(438);
    }

    // The colour rows in docs/vb6-fidelity-oracle/what-a-timer-has-at-run-time.md (#7568).
    [AvaloniaTheory]
    [InlineData("HScroll1", "v = HScroll1.BackColor()")]
    [InlineData("VScroll1", "v = VScroll1.ForeColor()")]
    [InlineData("HScroll1", "Set HScroll1.BackColor = Nothing")]
    [InlineData("VScroll1", "Set VScroll1.BackColor = Nothing")]
    [InlineData("HScroll1", "Set o.ForeColor = Nothing")]
    [InlineData("VScroll1", "Set o.ForeColor = Nothing")]
    public async Task Scroll_bar_colours_refuse_parenthesized_reads_and_Set(string bar, string access)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var printed = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim o As Object, v As Variant
            Set o = {bar}
            On Error Resume Next
            {access}
            Debug.Print Err.Number
            """);
        printed.Single().Value.Should().Be(438);
    }

    // Listed as hidden in docs/vb6-fidelity-oracle/a-controls-name-and-index-at-run-time.md. Calls are unmeasured (#7704).
    [AvaloniaTheory]
    [InlineData("o.AddItem \"x\"")]
    [InlineData("o.RemoveItem 0")]
    [InlineData("o.Clear")]
    [InlineData("CallByName o, \"AddItem\", VbMethod, \"x\"")]
    [InlineData("CallByName o, \"RemoveItem\", VbMethod, 0")]
    [InlineData("CallByName o, \"Clear\", VbMethod")]
    [InlineData("v = o.Clear()")]
    public async Task Hidden_Timer_methods_refuse_pending_measurement(string call)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var act = () => ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim o As Object, v As Variant
            Set o = Timer1
            On Error Resume Next
            {call}
            """);
        await act.Should().ThrowAsync<NotImplementedException>().WithMessage("*#7704*");
    }

    [AvaloniaFact]
    public async Task A_Timer_without_a_runtime_form_refuses_Parent()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var act = () => ContainerRuntimeHarness.Run(ctx, env, "Dim p As Object\nSet p = Timer1.Parent");
        await act.Should().ThrowAsync<NotImplementedException>().WithMessage("*#7704*");
    }

    [AvaloniaTheory]
    [InlineData("Enabled")]
    [InlineData("Index")]
    [InlineData("Interval")]
    [InlineData("Name")]
    [InlineData("Tag")]
    public async Task Set_on_a_scalar_Timer_property_refuses_pending_measurement(string member)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var act = () => ContainerRuntimeHarness.Run(ctx, env, $"Set Timer1.{member} = Nothing");
        await act.Should().ThrowAsync<NotImplementedException>().WithMessage("*#7704*");
    }

    private static async Task<List<string>> RunFromMain(string body, string formCode = "")
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        var form = Form + "\nPrivate Sub Form_Load()\nDebug.Print \"load\"\nEnd Sub\n" + formCode;
        project.AddForm(new FormDeserializer().Deserialize(project, form.ReplaceLineEndings("\r\n"),
            Substitute.For<IDeserializeErrorSink>())!);
        project.AddForm(new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form2
               Caption = "Form2"
            End
            Attribute VB_Name = "Form2"
            """.ReplaceLineEndings("\r\n"), Substitute.For<IDeserializeErrorSink>())!);
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode($"Public Sub Main()\n{body}\nUnload Form1\nEnd Sub\n".ReplaceLineEndings("\r\n"));
        project.AddModule(module);

        var printed = new List<string>();
        VBDebugConsole.Output += printed.Add;
        try
        {
            await VBLoader.RunMadeProgram(project, TestContext.Current.CancellationToken, out _,
                debugController: null, commandLine: null, waitForForms: false);
        }
        finally
        {
            VBDebugConsole.Output -= printed.Add;
        }
        return printed;
    }

    [AvaloniaFact]
    public void Absent_properties_do_not_resolve_in_the_shared_binding_table()
    {
        var (_, canvas, _, _) = ContainerRuntimeHarness.Spawn(Form);
        var timer = (VBTimer)ContainerRuntimeHarness.Child(canvas, "Timer1");
        foreach (var name in new[] { "Width", "Height", "Visible", "Font", "BackColor", "ForeColor", "MousePointer", "RightToLeft" })
            foreach (var property in HexIDE.Runtime.Components.VBProperties.PropertiesByName[name])
                AvaloniaInteroperability.TryGet(timer, property, out _).Should().BeFalse(name);
    }
}
