using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// An option group is one Tab stop (#1583). Each case replays the Tab and Shift+Tab steps of vb6.exe's probes on the
/// probe's own form and code, and every line is the one vb6.exe logged, native and p-code agreeing, on the oracle guest's
/// console (the oracle's "Tab and the arrow keys among option buttons"). Option1 to Option3 are on the form, Option2
/// selected; Option4 and Option5 are in Frame1, with none selected; TextBoxes stand between. Each GotFocus and Click logs
/// itself with every option's Value, a digit for one selected.
/// </summary>
public class OptionTabStopTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    internal const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           Caption         =   "TabProbe"
           ClientHeight    =   4200
           ClientLeft      =   60
           ClientTop       =   345
           ClientWidth     =   4800
           ScaleHeight     =   4200
           ScaleWidth      =   4800
           Begin VB.TextBox Text3
              Height          =   315
              Left            =   2640
              TabIndex        =   8
              Text            =   "Text3"
              Top             =   2760
              Width           =   1215
           End
           Begin VB.Frame Frame1
              Caption         =   "Frame1"
              Height          =   1215
              Left            =   2640
              TabIndex        =   5
              Top             =   1320
              Width           =   1815
              Begin VB.OptionButton Option5
                 Caption         =   "Option5"
                 Height          =   255
                 Left            =   120
                 TabIndex        =   7
                 Top             =   720
                 Width           =   1215
              End
              Begin VB.OptionButton Option4
                 Caption         =   "Option4"
                 Height          =   255
                 Left            =   120
                 TabIndex        =   6
                 Top             =   360
                 Width           =   1215
              End
           End
           Begin VB.TextBox Text2
              Height          =   315
              Left            =   2640
              TabIndex        =   4
              Text            =   "Text2"
              Top             =   720
              Width           =   1215
           End
           Begin VB.OptionButton Option3
              Caption         =   "Option3"
              Height          =   255
              Left            =   240
              TabIndex        =   3
              Top             =   1680
              Width           =   1215
           End
           Begin VB.OptionButton Option2
              Caption         =   "Option2"
              Height          =   255
              Left            =   240
              TabIndex        =   2
              Top             =   1320
              Value           =   -1  'True
              Width           =   1215
           End
           Begin VB.OptionButton Option1
              Caption         =   "Option1"
              Height          =   255
              Left            =   240
              TabIndex        =   1
              Top             =   960
              Width           =   1215
           End
           Begin VB.TextBox Text1
              Height          =   315
              Left            =   240
              TabIndex        =   0
              Text            =   "Text1"
              Top             =   240
              Width           =   1215
           End
        End
        Attribute VB_Name = "Form1"
        Private Function Values() As String
            Values = IIf(Option1.Value, "1", "-") & IIf(Option2.Value, "2", "-") & IIf(Option3.Value, "3", "-") & " " _
                & IIf(Option4.Value, "4", "-") & IIf(Option5.Value, "5", "-")
        End Function
        Private Sub Option1_GotFocus(): Debug.Print "  Option1_GotFocus " & Values: End Sub
        Private Sub Option2_GotFocus(): Debug.Print "  Option2_GotFocus " & Values: End Sub
        Private Sub Option3_GotFocus(): Debug.Print "  Option3_GotFocus " & Values: End Sub
        Private Sub Option4_GotFocus(): Debug.Print "  Option4_GotFocus " & Values: End Sub
        Private Sub Option5_GotFocus(): Debug.Print "  Option5_GotFocus " & Values: End Sub
        Private Sub Option1_Click(): Debug.Print "  Option1_Click " & Values: End Sub
        Private Sub Option2_Click(): Debug.Print "  Option2_Click " & Values: End Sub
        Private Sub Option3_Click(): Debug.Print "  Option3_Click " & Values: End Sub
        Private Sub Option4_Click(): Debug.Print "  Option4_Click " & Values: End Sub
        Private Sub Option5_Click(): Debug.Print "  Option5_Click " & Values: End Sub
        Private Sub Text1_GotFocus(): Debug.Print "  Text1_GotFocus": End Sub
        Private Sub Text2_GotFocus(): Debug.Print "  Text2_GotFocus": End Sub
        Private Sub Text3_GotFocus(): Debug.Print "  Text3_GotFocus": End Sub
        Public Sub Focus_Text1(): Text1.SetFocus: End Sub
        Public Sub Focus_Text3(): Text3.SetFocus: End Sub
        Public Sub Focus_Option3(): Option3.SetFocus: End Sub
        Public Sub Focus_Option5(): Option5.SetFocus: End Sub
        Public Sub Focus_Option1(): Option1.SetFocus: End Sub
        Public Sub Focus_Option2(): Option2.SetFocus: End Sub

        """;

    internal sealed class Run : IDisposable
    {
        public required CancellationTokenSource Cancel { get; init; }
        public required List<string> Printed { get; init; }
        public required List<Exception> Errors { get; init; }
        public required Window Window { get; init; }
        public required Action Detach { get; init; }

        public void SetFocus(string name)
        {
            ((VBFormRuntime)Window).ExecuteSub("Focus_" + name);
            Pump();
        }

        public void Tab(bool shift = false)
        {
            Window.KeyPressQwerty(PhysicalKey.Tab, shift ? RawInputModifiers.Shift : RawInputModifiers.None);
            Pump();
        }

        public void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            Window.KeyPressQwerty(key, modifiers);
            Pump();
        }

        public void Call(string sub)
        {
            ((VBFormRuntime)Window).ExecuteSub(sub);
            Pump();
        }

        public void Dispose()
        {
            Cancel.Cancel();
            Pump();
            Window.Close();
            Detach();
        }
    }

    internal static Run Start(string source = Form, HexIDE.Runtime.Debugging.IDebugGate? debugger = null, string? second = null)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new NullSink())!;
        project.AddForm(form);
        if (second is not null)
            project.AddForm(new FormDeserializer().Deserialize(project, second.ReplaceLineEndings("\r\n"), new NullSink())!);
        var printed = new List<string>();
        var errors = new List<Exception>();
        Action<string> print = printed.Add;
        void OnFaulted(VBWindowContext _, Exception e) => errors.Add(e);
        void OnRunTimeError(VBWindowContext _, VBRunTimeException e) => errors.Add(e);
        VBDebugConsole.Output += print;
        VBWindowContext.Faulted += OnFaulted;
        VBWindowContext.RunTimeError += OnRunTimeError;
        var cancel = new CancellationTokenSource();
        _ = VBLoader.RunForm(form, cancel.Token, out var window, debugger);
        Pump();
        return new Run
        {
            Cancel = cancel, Printed = printed, Errors = errors, Window = window,
            Detach = () =>
            {
                VBDebugConsole.Output -= print;
                VBWindowContext.Faulted -= OnFaulted;
                VBWindowContext.RunTimeError -= OnRunTimeError;
            },
        };
    }

    internal static void Pump()
    {
        for (var i = 0; i < 20; i++)
            Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Each step, and the lines vb6.exe logged after it.</summary>
    internal static void Replay(Run run, params (Action Step, string[] Logged)[] steps)
    {
        foreach (var (step, logged) in steps)
        {
            run.Printed.Clear();
            step();
            run.Errors.Should().BeEmpty();
            run.Printed.Should().Equal(logged);
        }
    }

    // The first probe's steps 1 to 15: a group with a selected option is one stop, at that option, and Tab selects
    // nothing there; a group with none takes the first option Tab reaches, and selects it, raising Click after GotFocus.
    [AvaloniaFact]
    public void Tab_and_Shift_Tab_stop_once_in_each_group_as_vb6_exe_s_do()
    {
        using var run = Start();
        run.SetFocus("Text1");

        Replay(run,
            (() => run.Tab(), ["  Option2_GotFocus -2- --"]),
            (() => run.Tab(), ["  Text2_GotFocus"]),
            (() => run.Tab(), ["  Option4_GotFocus -2- 4-", "  Option4_Click -2- 4-"]),
            (() => run.Tab(), ["  Text3_GotFocus"]),
            (() => run.Tab(), ["  Text1_GotFocus"]),
            (() => run.Tab(), ["  Option2_GotFocus -2- 4-"]),
            (() => run.Tab(), ["  Text2_GotFocus"]),
            (() => run.Tab(shift: true), ["  Option2_GotFocus -2- 4-"]),
            (() => run.Tab(shift: true), ["  Text1_GotFocus"]),
            (() => run.Tab(shift: true), ["  Text3_GotFocus"]),
            (() => run.Tab(shift: true), ["  Option4_GotFocus -2- 4-"]),
            (() => run.Tab(shift: true), ["  Text2_GotFocus"]),
            (() => run.Tab(shift: true), ["  Option2_GotFocus -2- 4-"]),
            (() => run.Tab(shift: true), ["  Text1_GotFocus"]));
    }

    // The second probe's steps 1 to 4: Shift+Tab into a group with none selected takes its last option, and selects it.
    [AvaloniaFact]
    public void Shift_Tab_into_a_group_with_none_selected_takes_its_last_option()
    {
        using var run = Start();
        run.SetFocus("Text3");

        Replay(run,
            (() => run.Tab(shift: true), ["  Option5_GotFocus -2- -5", "  Option5_Click -2- -5"]),
            (() => run.Tab(shift: true), ["  Text2_GotFocus"]),
            (() => run.Tab(shift: true), ["  Option2_GotFocus -2- -5"]));
    }

    // #8226, real keys on VB6 SP6, 2026-12-25 and 2026-12-26, native and p-code. Start a fresh form for each
    // direction: the first Tab onto an unselected option changes which options the next key can reach.
    [AvaloniaTheory]
    [InlineData("", false, "True True True", "A", true)]
    [InlineData("", true, "True True True", "C", true)]
    [InlineData("A.Value = False", false, "False True True", "B", true)]
    [InlineData("A.Value = False", true, "False True True", "C", true)]
    [InlineData("B.Value = True", false, "False True False", "B", false)]
    [InlineData("B.Value = True", true, "False True False", "B", false)]
    [InlineData("B.Value = True: A.TabStop = True", false, "True True False", "A", true)]
    [InlineData("B.Value = True: A.TabStop = True", true, "True True False", "B", false)]
    [InlineData("B.Value = True: C.TabStop = True", false, "False True True", "B", false)]
    [InlineData("B.Value = True: C.TabStop = True", true, "False True True", "C", true)]
    [InlineData("B.Value = True: B.TabStop = False", false, "False False False", "After", false)]
    [InlineData("B.Value = True: B.TabStop = False", true, "False False False", "Before", false)]
    [InlineData("B.Value = True: B.Value = False", false, "False False False", "After", false)]
    [InlineData("B.Value = True: B.Value = False", true, "False False False", "Before", false)]
    [InlineData("B.Value = True: B.Value = False: C.Value = True", false, "False False True", "C", false)]
    [InlineData("B.Value = True: B.Value = False: C.Value = True", true, "False False True", "C", false)]
    public void Tab_and_Shift_Tab_use_each_options_own_TabStop(string setup, bool shift, string stops, string target, bool selects)
    {
        using var run = Start(FrameProbe(setup));
        run.Call("Arrange");
        run.SetFocus(shift ? "After" : "Before");

        Replay(run,
            (() => run.Call("PrintStops"), [stops]),
            (() => run.Tab(shift), selects ? [$"{target} GotFocus", $"{target} Click True"] : [$"{target} GotFocus"]));
    }

    // #8226, 2026-12-25: a click on B or Down from A selects B and sets just B's stop. Clearing B then skips the group.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selecting_by_pointer_or_arrow_sets_the_stops_that_code_can_read(bool arrow)
    {
        using var run = Start(FrameProbe("B.Value = False"));
        if (arrow)
        {
            run.SetFocus("A");
            run.Press(PhysicalKey.ArrowDown);
        }
        else
        {
            var point = OptionNamed(run, "B").TranslatePoint(new Point(8, 8), run.Window)!.Value;
            run.Window.MouseDown(point, MouseButton.Left);
            Pump();
            run.Window.MouseUp(point, MouseButton.Left);
            Pump();
        }

        Replay(run, (() => run.Call("PrintStops"), ["False True False"]));
        run.Call("Arrange");
        run.SetFocus("Before");
        Replay(run, (() => run.Call("PrintStops"), ["False False False"]), (() => run.Tab(), ["After GotFocus"]));
    }

    // #8226's rule applies to each option in the container, including a saved control array on the form.
    [AvaloniaFact]
    public void A_control_array_element_with_its_stop_restored_is_selected_by_Tab()
    {
        var options = UserControlKeyTests.Block("VB.OptionButton", "Choice", 1, extra: "Index = 0")
            + UserControlKeyTests.Block("VB.OptionButton", "Choice", 2, extra: "Index = 1");
        using var run = Start(ProbeForm(options, 3, """
            Public Sub Arrange()
                Choice(1).Value = True
                Choice(0).TabStop = True
            End Sub
            Private Sub Choice_Click(Index As Integer)
                Debug.Print Index & " Click " & Choice(Index).Value
            End Sub
            """));
        run.Call("Arrange");
        run.SetFocus("Before");

        Replay(run, (() => run.Tab(), ["0 Click True"]));
    }

    // The report in #8226 starts between two placed UserControls, in the last child of the first one.
    [AvaloniaTheory]
    [InlineData(false, "Opt1")]
    [InlineData(true, "Inner")]
    public async Task Tab_between_UserControls_passes_an_option_whose_Value_was_cleared(bool clear, string target)
    {
        var blocks = UserControlKeyTests.Block("P.Dial", "c1", 0)
            + UserControlKeyTests.Block("VB.OptionButton", "Opt1", 1)
            + UserControlKeyTests.Block("P.Dial", "e1", 2);
        using var run = new UserControlKeyTests.Run(UserControlKeyTests.Block("VB.TextBox", "Inner", 0),
            blocks: blocks, activate: true);
        if (clear)
            await run.Code("Opt1.Value = False");
        await run.Code("c1.SetFocus");
        Pump();
        var before = run.Window.FocusManager!.GetFocusedElement();
        before.Should().BeOfType<VBTextBox>();

        run.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        Pump();

        var after = run.Window.FocusManager.GetFocusedElement();
        after.Should().NotBeSameAs(before);
        VBProps.GetName((Control)after!).Should().Be(target);
        run.Named(clear ? "e1" : "Opt1").IsKeyboardFocusWithin.Should().BeTrue();
        run.Faults.Should().BeEmpty();
        run.CompileErrors.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task Tab_passes_a_cleared_option_inside_a_UserControl()
    {
        var children = UserControlKeyTests.Block("VB.TextBox", "Inner", 0)
            + UserControlKeyTests.Block("VB.OptionButton", "Opt1", 1);
        using var run = new UserControlKeyTests.Run(children, controlCode: """
            Public Sub ClearOption()
                Opt1.Value = False
            End Sub
            """, activate: true);
        await run.Code("uc1.ClearOption\nuc1.SetFocus");
        Pump();
        VBProps.GetName((Control)run.Window.FocusManager!.GetFocusedElement()!).Should().Be("Inner");

        run.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        Pump();

        run.Window.FocusManager.GetFocusedElement().Should().BeSameAs(run.Named("Command1"));
        run.Faults.Should().BeEmpty();
        run.CompileErrors.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
    }

    private static string FrameProbe(string setup)
    {
        var options = string.Concat(new[] { "A", "B", "C" }.Select((name, i) =>
            UserControlKeyTests.Block("VB.OptionButton", name, i + 2, extra: "Caption = \"" + name + "\"")));
        return ProbeForm(UserControlKeyTests.Block("VB.Frame", "Frame1", 1, options, "Height = 3000"), 5, $$"""
            Public Sub Arrange()
                {{setup}}
            End Sub
            Public Sub PrintStops()
                Debug.Print A.TabStop & " " & B.TabStop & " " & C.TabStop
            End Sub
            Public Sub Focus_A(): A.SetFocus: End Sub
            Private Sub A_GotFocus(): Debug.Print "A GotFocus": End Sub
            Private Sub B_GotFocus(): Debug.Print "B GotFocus": End Sub
            Private Sub C_GotFocus(): Debug.Print "C GotFocus": End Sub
            Private Sub A_Click(): Debug.Print "A Click " & A.Value: End Sub
            Private Sub B_Click(): Debug.Print "B Click " & B.Value: End Sub
            Private Sub C_Click(): Debug.Print "C Click " & C.Value: End Sub
            """);
    }

    internal static string ProbeForm(string options, int after, string code) => $$"""
        VERSION 5.00
        Begin VB.Form Form1
           ClientWidth = 5400
           ClientHeight = 4800
        {{UserControlKeyTests.Block("VB.TextBox", "Before", 0)}}
        {{options}}
        {{UserControlKeyTests.Block("VB.TextBox", "After", after)}}
        End
        Attribute VB_Name = "Form1"
        Public Sub Focus_Before(): Before.SetFocus: End Sub
        Public Sub Focus_After(): After.SetFocus: End Sub
        Private Sub Before_GotFocus(): Debug.Print "Before GotFocus": End Sub
        Private Sub After_GotFocus(): Debug.Print "After GotFocus": End Sub
        {{code}}
        """;

    // An option's own TabStop False still keeps the Tab key off it, as it did before the group rule. Not measured with an
    // option group in vb6.exe: this pins that the rule adds to TabStop and does not replace it.
    [AvaloniaFact]
    public void An_option_s_own_TabStop_False_still_keeps_Tab_off_it()
    {
        using var run = Start();
        var option4 = OptionNamed(run, "Option4");
        KeyboardNavigation.SetIsTabStop(option4, false);
        Pump();
        run.SetFocus("Text1");

        Replay(run,
            (() => run.Tab(), ["  Option2_GotFocus -2- --"]),
            (() => run.Tab(), ["  Text2_GotFocus"]),
            (() => run.Tab(), ["  Option5_GotFocus -2- -5", "  Option5_Click -2- -5"]));
        KeyboardNavigation.GetIsTabStop(option4).Should().BeFalse("its group has a selected option now, and it is not that one");
    }

    private static VBOptionButton OptionNamed(Run run, string name) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(run.Window).OfType<VBOptionButton>()
            .Single(o => VBProps.GetName(o) == name);

    // The second probe's steps 7 and 10: SetFocus selects an option, but raises no Click on one selected already. Its
    // focus was at Text1 before step 7.
    [AvaloniaFact]
    public void SetFocus_on_the_selected_option_raises_no_Click()
    {
        using var run = Start();
        run.SetFocus("Text3");
        run.Tab(shift: true);
        run.SetFocus("Text1");

        Replay(run,
            (() => run.SetFocus("Option5"), ["  Option5_GotFocus -2- -5"]),
            (() => run.SetFocus("Option3"), ["  Option3_GotFocus --3 -5", "  Option3_Click --3 -5"]));
    }
}
