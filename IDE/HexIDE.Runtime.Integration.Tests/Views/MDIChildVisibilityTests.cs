using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Avalonia.Threading;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code. See #7744 and docs/vb6-fidelity-oracle/an-mdi-form-and-its-child-at-run-time.md.
public class MDIChildVisibilityTests
{
    private sealed record Step(string Statement, string During, string After, string State);
    private const string CloseBox = "Close MDIForm1";
    private const string AfterStatement = "after statement";

    private static void Check(Step[] steps, string handler = "", string statement = "", bool onlyWhenHidden = false,
        int children = 2, bool terminates = false)
    {
        var body = handler.Length == 0 ? "" : $"""
            Static ran As Boolean
            If Not ran Then
                {(onlyWhenHidden ? "If Me.Visible Then Exit Sub" : "")}
                ran = True
                Debug.Print "in {handler}, {statement[3..]} starts; Caption " & Me.Caption & " Visible " & Me.Visible
                On Error Resume Next
                {statement}
                Debug.Print "in {handler}, {statement[3..]} returned, err " & CStr(Err.Number)
            End If
            """;
        var main = new List<string> { "Dim active As Form" };
        var expected = new List<string>();
        foreach (var step in steps)
        {
            main.Add($"Debug.Print \"> {step.Statement}\"");
            expected.Add("> " + step.Statement);
            if (step.Statement != CloseBox)
                main.Add(step.Statement);
            main.Add($"Debug.Print \"{AfterStatement}\"");
            expected.AddRange(Events(step.During));
            expected.Add(AfterStatement);
            main.Add("DoEvents");
            main.Add("DoEvents");
            expected.AddRange(Events(step.After));
            if (step.State == "unloaded")
            {
                main.Add("Debug.Print \"Forms.Count \" & CStr(Forms.Count)");
                expected.Add("Forms.Count 0");
                continue;
            }

            var state = step.State.Split(' ');
            main.Add("Set active = MDIForm1.ActiveForm");
            main.Add("""
                If active Is Nothing Then
                    Debug.Print "active none"
                Else
                    Debug.Print "active " & active.Name
                End If
                Set active = Nothing
                """);
            expected.Add("active " + state[0]);
            main.Add("Debug.Print \"Forms.Count \" & CStr(Forms.Count)");
            expected.Add($"Forms.Count {state.Length}");
            foreach (var child in state.Skip(1))
            {
                var form = child[..child.IndexOf('=')];
                main.Add($"Debug.Print \"{form}=\" & {form}.Visible & \"|\" & CStr({form}.WindowState)");
                expected.Add(child);
            }
        }
        if (terminates)
            expected.AddRange(["MDIForm1 Terminate", "Form1 Terminate"]);

        var run = MDIChildRuntimeTests.Run(string.Join(Environment.NewLine, main), logChildFocus: true,
            thirdChild: children >= 3, fourthChild: children >= 4,
            form1Load: handler == "Load" ? body : "",
            form1Resize: handler == "Resize" ? body : "",
            form1Activate: handler == "Activate" ? body : "",
            form1Deactivate: handler == "Deactivate" ? body : "",
            onOutput: (window, line) =>
            {
                if (line == "> " + CloseBox)
                    PostClose(window);
            });

        run.Errors.Should().BeEmpty();
        run.Log.Where(line => !line.EndsWith(" Initialize", StringComparison.Ordinal)).Should().Equal(expected);
    }

    private static string[] Events(string events) =>
        events.Split(" / ", StringSplitOptions.RemoveEmptyEntries);

    // The headless window has no native close button. Deliver the platform's close notification at DoEvents.
    private static void PostClose(Window window)
    {
        var property = typeof(IWindowImpl).GetProperty("Closing",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        property.Should().NotBeNull();
        var closing = property!.GetValue(window.PlatformImpl).Should().BeOfType<Func<WindowCloseReason, bool>>().Which;
        Dispatcher.UIThread.Post(() => closing(WindowCloseReason.WindowClosing), DispatcherPriority.Input);
    }

    [AvaloniaFact]
    public void Hide_in_Load() => Check( // oLH
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / in Load, Hide starts; Caption Form1 Visible False / in Load, Hide returned, err 0 / Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form1.Show", "",
            "", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Load", "Me.Hide");

    [AvaloniaFact]
    public void Visible_False_in_Load() => Check( // oLF
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / in Load, Visible = False starts; Caption Form1 Visible False / in Load, Visible = False returned, err 0 / Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form1.Show", "",
            "", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Load", "Me.Visible = False");

    [AvaloniaFact]
    public void Visible_True_in_Load() => Check( // oLT
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / in Load, Visible = True starts; Caption Form1 Visible False / Form1 Resize / in Load, Visible = True returned, err 0",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form1.Show", "",
            "", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Load", "Me.Visible = True");

    [AvaloniaFact]
    public void Hide_in_first_Resize() => Check( // oRH
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / Form1 Resize / in Resize, Hide starts; Caption Form1 Visible True / in Resize, Hide returned, err 0 / Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus / Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus / Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form1.Show", "",
            "", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Resize", "Me.Hide");

    [AvaloniaFact]
    public void Visible_False_in_first_Resize() => Check( // oRF
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / Form1 Resize / in Resize, Visible = False starts; Caption Form1 Visible True / in Resize, Visible = False returned, err 0 / Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus / Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus / Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form1.Show", "",
            "", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Resize", "Me.Visible = False");

    [AvaloniaFact]
    public void Visible_True_in_first_Resize() => Check( // oRT
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / Form1 Resize / in Resize, Visible = True starts; Caption Form1 Visible True / in Resize, Visible = True returned, err 0",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form1.Show", "",
            "", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Resize", "Me.Visible = True");

    [AvaloniaFact]
    public void Hide_in_Activate() => Check( // oAH
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / in Activate, Hide starts; Caption Form1 Visible True / in Activate, Hide returned, err 0 / Form1 GotFocus / Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=False|0 Form2=True|0"),
        new("Form1.Show", "Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Activate", "Me.Hide");

    [AvaloniaFact]
    public void Visible_False_in_Activate() => Check( // oAF
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / in Activate, Visible = False starts; Caption Form1 Visible True / in Activate, Visible = False returned, err 0 / Form1 GotFocus / Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=False|0 Form2=True|0"),
        new("Form1.Show", "Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Activate", "Me.Visible = False");

    [AvaloniaFact]
    public void Visible_True_in_Activate() => Check( // oAT
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / in Activate, Visible = True starts; Caption Form1 Visible True / in Activate, Visible = True returned, err 0 / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form1.Show", "",
            "", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Activate", "Me.Visible = True");

    [AvaloniaFact]
    public void Hide_in_Deactivate() => Check( // oDH
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / in Deactivate, Hide starts; Caption Form1 Visible True / in Deactivate, Hide returned, err 0 / Form2 Activate / Form2 GotFocus", "Form2 Form1=False|0 Form2=True|0"),
        new("Form1.Show", "Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
    ], "Deactivate", "Me.Hide");

    [AvaloniaFact]
    public void Visible_False_in_Deactivate() => Check( // oDF
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / in Deactivate, Visible = False starts; Caption Form1 Visible True / in Deactivate, Visible = False returned, err 0 / Form2 Activate / Form2 GotFocus", "Form2 Form1=False|0 Form2=True|0"),
        new("Form1.Show", "Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
    ], "Deactivate", "Me.Visible = False");

    [AvaloniaFact]
    public void Visible_True_in_Deactivate_while_shown() => Check( // oDT
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / in Deactivate, Visible = True starts; Caption Form1 Visible True / in Deactivate, Visible = True returned, err 0 / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
        new("Form1.Show", "",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
    ], "Deactivate", "Me.Visible = True");

    [AvaloniaFact]
    public void Visible_True_in_Deactivate_after_Hide() => Check( // oDTh
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form1.Hide", "",
            "Form1 LostFocus / Form1 Deactivate / in Deactivate, Visible = True starts; Caption Form1 Visible False / Form1 Resize / in Deactivate, Visible = True returned, err 0 / Form2 Activate / Form2 GotFocus / Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0"),
        new("Form2.SetFocus", "",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
    ], "Deactivate", "Me.Visible = True", onlyWhenHidden: true);

    [AvaloniaFact]
    public void Hide_activates_a_minimized_child_and_restore_gives_it_focus() => Check( // mn1
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
        new("Form1.WindowState = 1", "Form1 Resize",
            "", "Form2 Form1=True|1 Form2=True|0"),
        new("Form2.Hide", "",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate", "Form1 Form1=True|1 Form2=False|0"),
        new("Form2.Show", "Form2 Resize",
            "Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|1 Form2=True|0"),
        new("Form2.Hide", "",
            "Form2 LostFocus / Form2 Deactivate / Form1 Activate", "Form1 Form1=True|1 Form2=False|0"),
        new("Form1.WindowState = 0", "Form1 Resize",
            "Form1 GotFocus", "Form1 Form1=True|0 Form2=False|0"),
        new("Form1.Hide", "",
            "Form1 LostFocus", "none Form1=False|0 Form2=False|0"),
        new("Form2.Show", "Form2 Resize",
            "Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=False|0 Form2=True|0"),
    ]);

    [AvaloniaFact]
    public void Restore_activates_a_different_minimized_child() => Check( // mn2
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
        new("Form3.Show", "Form3 Load / Form3 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=True|0 Form2=True|0 Form3=True|0"),
        new("Form1.WindowState = 1", "Form1 Resize",
            "", "Form3 Form1=True|1 Form2=True|0 Form3=True|0"),
        new("Form2.WindowState = 1", "Form2 Resize",
            "", "Form3 Form1=True|1 Form2=True|1 Form3=True|0"),
        new("Form3.Hide", "",
            "Form3 LostFocus / Form3 Deactivate / Form1 Activate", "Form1 Form1=True|1 Form2=True|1 Form3=False|0"),
        new("Form2.WindowState = 0", "Form2 Resize",
            "Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|1 Form2=True|0 Form3=False|0"),
        new("Form3.Show", "Form3 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=True|1 Form2=True|0 Form3=True|0"),
    ], children: 3);

    [AvaloniaFact]
    public void Unload_of_the_child_drops_its_waiting_Deactivate() => Check( // ua
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form1.Hide", "",
            "Form1 LostFocus", "none Form1=False|0"),
        new("Unload Form1", "Form1 QueryUnload|1 / Form1 Unload",
            "", "none"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form2 Activate / Form2 GotFocus", "Form2 Form2=True|0"),
    ]);

    [AvaloniaFact]
    public void Unload_of_another_child_preserves_the_waiting_Deactivate() => Check( // ub
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
        new("Form1.Hide", "",
            "", "Form2 Form1=False|0 Form2=True|0"),
        new("Form2.Hide", "",
            "Form2 LostFocus", "none Form1=False|0 Form2=False|0"),
        new("Unload Form1", "Form1 QueryUnload|1 / Form1 Unload",
            "", "none Form2=False|0"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=False|0"),
    ]);

    [AvaloniaFact]
    public void Unloading_the_parent_drops_its_hidden_childs_waiting_Deactivate() => Check( // uc
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form1.Hide", "",
            "Form1 LostFocus", "none Form1=False|0"),
        new("Unload MDIForm1", "MDIForm1 QueryUnload|1 / Form1 QueryUnload|4 / Form1 Unload / MDIForm1 Unload",
            "", "unloaded"),
    ], terminates: true);

    [AvaloniaFact]
    public void Closing_the_parent_drops_its_hidden_childs_waiting_Deactivate() => Check( // ud
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form1.Hide", "",
            "Form1 LostFocus", "none Form1=False|0"),
        new("Close MDIForm1", "",
            "MDIForm1 QueryUnload|0 / Form1 QueryUnload|4 / Form1 Unload / MDIForm1 Unload", "unloaded"),
    ], terminates: true);

    [AvaloniaTheory]
    [InlineData("Unload MDIForm1")]
    [InlineData(CloseBox)]
    public void A_child_shown_after_the_parent_unloads_does_not_dispatch_the_old_Deactivate(string statement)
    {
        var run = MDIChildRuntimeTests.Run($"""
            MDIForm1.Show
            DoEvents
            Form1.Show
            DoEvents
            Form1.Hide
            DoEvents
            {(statement == CloseBox ? $"""Debug.Print "{CloseBox}" """ : statement)}
            DoEvents
            DoEvents
            Form2.Show
            DoEvents
            DoEvents
            """, onOutput: (window, line) =>
            {
                if (line == CloseBox)
                    PostClose(window);
            });

        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder("MDIForm1 Unload", "Form2 Activate");
        run.Log.Should().NotContain("Form1 Deactivate");
    }

    // Measured 2026-12-25, "A child's later Resize, and an unload beside a minimized child".
    [AvaloniaTheory]
    [InlineData("Me.Hide", "", "Form1 Resize / Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 False")]
    [InlineData("Me.Visible = False", "", "Form1 Resize / Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 False")]
    [InlineData("Me.Visible = True", "Form1.Hide", "Form1 Resize / Form1 Resize / Form2 LostFocus / Form2 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 True")]
    public void Another_size_lets_a_child_hide_or_show_itself_for_good(string statement, string before, string events, string end)
    {
        var run = MDIChildRuntimeTests.Run($"""
            Form1.Show
            Form2.Show
            Form1.SetFocus
            DoEvents
            {before}
            DoEvents
            Debug.Print "> the width"
            Form1.Width = 2500
            DoEvents
            DoEvents
            Debug.Print "> the end"
            Debug.Print MDIForm1.ActiveForm.Name & " " & Form1.Visible
            """, logChildFocus: true, form1Resize: $"""
            Static ran As Boolean
            If Me.Width = 2500 And Not ran Then
                ran = True
                {statement}
            End If
            """);

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "> the width").Skip(1).TakeWhile(line => line != "> the end").Should().Equal(Events(events));
        run.Log[^1].Should().Be(end);
    }

    [AvaloniaTheory]
    [InlineData(false, "Form2 QueryUnload|1 / Form2 Unload / Form1 Activate", "Form2")]
    [InlineData(true, "Form3 QueryUnload|1 / Form3 Unload / Form1 Activate", "Form3")]
    public void Unloading_the_last_visible_child_activates_the_one_minimized_first(bool three, string events, string unloaded)
    {
        var run = MDIChildRuntimeTests.Run($"""
            Form1.Show
            Form2.Show
            {(three ? "Form3.Show" : "")}
            DoEvents
            Form1.WindowState = vbMinimized
            {(three ? "Form2.WindowState = vbMinimized" : "")}
            DoEvents
            Debug.Print "> the unload"
            Unload {unloaded}
            DoEvents
            DoEvents
            Debug.Print "> the restore"
            Form1.WindowState = vbNormal
            DoEvents
            DoEvents
            Debug.Print "> the end"
            Debug.Print MDIForm1.ActiveForm.Name
            """, logChildFocus: true, thirdChild: three);

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "> the unload").Skip(1).TakeWhile(line => line != "> the restore").Should().Equal(Events(events));
        run.Log.SkipWhile(line => line != "> the restore").Skip(1).TakeWhile(line => line != "> the end").Should().Equal("Form1 Resize", "Form1 GotFocus");
        run.Log[^1].Should().Be("Form1");
    }

    [AvaloniaTheory]
    [InlineData("Me.Hide", "Hide")]
    [InlineData("Me.Visible = False", "Visible")]
    public void Hiding_from_Resize_on_a_later_Show_still_refuses(string statement, string member)
    {
        var run = MDIChildRuntimeTests.Run("""
            Form1.Show
            DoEvents
            Form1.Hide
            DoEvents
            Form1.Show
            """, form1Resize: $"""
            Static shownOnce As Boolean
            If shownOnce Then {statement}
            shownOnce = True
            """);

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<Running.MDIFormRunRefusal>()
            .Which.Message.Should().Contain($"Form.{member} during Form_Resize (MDI child)").And.Contain("#7744");
    }

    [AvaloniaFact]
    public void Minimized_children_are_chosen_in_minimization_order() => Check( // mo1
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
        new("Form3.Show", "Form3 Load / Form3 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=True|0 Form2=True|0 Form3=True|0"),
        new("Form2.WindowState = 1", "Form2 Resize",
            "", "Form3 Form1=True|0 Form2=True|1 Form3=True|0"),
        new("Form1.WindowState = 1", "Form1 Resize",
            "", "Form3 Form1=True|1 Form2=True|1 Form3=True|0"),
        new("Form3.Hide", "",
            "Form3 LostFocus / Form3 Deactivate / Form2 Activate", "Form2 Form1=True|1 Form2=True|1 Form3=False|0"),
        new("Form3.Show", "Form3 Resize",
            "Form2 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=True|1 Form2=True|1 Form3=True|0"),
    ], children: 3);

    [AvaloniaFact]
    public void Minimization_order_wins_over_activation_order() => Check( // mo2
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
        new("Form3.Show", "Form3 Load / Form3 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=True|0 Form2=True|0 Form3=True|0"),
        new("Form1.SetFocus", "",
            "Form3 LostFocus / Form3 Deactivate / Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0 Form2=True|0 Form3=True|0"),
        new("Form1.WindowState = 1", "Form1 Resize",
            "Form1 LostFocus / Form1 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=True|1 Form2=True|0 Form3=True|0"),
        new("Form2.SetFocus", "",
            "Form3 LostFocus / Form3 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|1 Form2=True|0 Form3=True|0"),
        new("Form2.WindowState = 1", "Form2 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=True|1 Form2=True|1 Form3=True|0"),
        new("Form3.SetFocus", "",
            "", "Form3 Form1=True|1 Form2=True|1 Form3=True|0"),
        new("Form3.Hide", "",
            "Form3 LostFocus / Form3 Deactivate / Form1 Activate", "Form1 Form1=True|1 Form2=True|1 Form3=False|0"),
        new("Form1.Hide", "",
            "Form1 Deactivate / Form2 Activate", "Form2 Form1=False|1 Form2=True|1 Form3=False|0"),
        new("Form2.Hide", "",
            "", "none Form1=False|1 Form2=False|1 Form3=False|0"),
        new("Form3.Show", "Form3 Resize",
            "Form2 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=False|1 Form2=False|1 Form3=True|0"),
    ], children: 3);

    [AvaloniaFact]
    public void Hiding_each_active_minimized_child_uses_minimization_order() => Check( // mo3
    [
        new("MDIForm1.Show", "MDIForm1 Load|False / MDIForm1 Resize",
            "MDIForm1 Activate", "none"),
        new("Form1.Show", "Form1 Load / Form1 Resize",
            "Form1 Activate / Form1 GotFocus", "Form1 Form1=True|0"),
        new("Form2.Show", "Form2 Load / Form2 Resize",
            "Form1 LostFocus / Form1 Deactivate / Form2 Activate / Form2 GotFocus", "Form2 Form1=True|0 Form2=True|0"),
        new("Form3.Show", "Form3 Load / Form3 Resize",
            "Form2 LostFocus / Form2 Deactivate / Form3 Activate / Form3 GotFocus", "Form3 Form1=True|0 Form2=True|0 Form3=True|0"),
        new("Form4.Show", "Form4 Load / Form4 Resize",
            "Form3 LostFocus / Form3 Deactivate / Form4 Activate / Form4 GotFocus", "Form4 Form1=True|0 Form2=True|0 Form3=True|0 Form4=True|0"),
        new("Form3.WindowState = 1", "Form3 Resize",
            "", "Form4 Form1=True|0 Form2=True|0 Form3=True|1 Form4=True|0"),
        new("Form1.WindowState = 1", "Form1 Resize",
            "", "Form4 Form1=True|1 Form2=True|0 Form3=True|1 Form4=True|0"),
        new("Form2.WindowState = 1", "Form2 Resize",
            "", "Form4 Form1=True|1 Form2=True|1 Form3=True|1 Form4=True|0"),
        new("Form4.Hide", "",
            "Form4 LostFocus / Form4 Deactivate / Form3 Activate", "Form3 Form1=True|1 Form2=True|1 Form3=True|1 Form4=False|0"),
        new("Form3.Hide", "",
            "Form3 Deactivate / Form1 Activate", "Form1 Form1=True|1 Form2=True|1 Form3=False|1 Form4=False|0"),
        new("Form1.Hide", "",
            "Form1 Deactivate / Form2 Activate", "Form2 Form1=False|1 Form2=True|1 Form3=False|1 Form4=False|0"),
    ], children: 4);
}
