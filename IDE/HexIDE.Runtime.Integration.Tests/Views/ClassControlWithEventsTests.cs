using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code, measured in https://github.com/hexide-io/HexIDE/issues/8338.
public sealed class ClassControlWithEventsTests
{
    [AvaloniaTheory]
    [InlineData("TextBox", "Change", "", "Text = \"one\"")]
    [InlineData("CommandButton", "Click", "", "Value = True")]
    [InlineData("CheckBox", "Click", "", "Value = 1")]
    [InlineData("ListBox", "Click", "AddItem \"one\"", "ListIndex = 0")]
    [InlineData("ComboBox", "Click", "AddItem \"one\"", "ListIndex = 0")]
    [InlineData("OptionButton", "Click", "", "Value = True")]
    [InlineData("HScrollBar", "Change", "", "Value = 1")]
    public async Task Code_raises_the_controls_own_handler_then_the_newest_listener_first(
        string kind, string eventName, string setup, string action)
    {
        var run = await Run($"""
            {Pair}
            {(setup.Length == 0 ? "" : "Form1.Control1." + setup)}
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Form1.Control1.{action}
            Unload Form1
            """, Form(Block(kind, "Control1"), $"""
            Private Sub Control1_{eventName}()
                Debug.Print "form"
            End Sub
            """), Listener(kind, $"""
            Private Sub watched_{eventName}()
                Debug.Print Me.Label
            End Sub
            """));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form", "B", "A");
    }

    [AvaloniaFact]
    public async Task PictureBox_Resize_reaches_classes_without_a_form_handler()
    {
        var run = await Run($"""
            {Pair}
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Form1.Show
            Form1.Control1.Width = 1500
            Unload Form1
            """, Form(Block("PictureBox", "Control1")), Listener("PictureBox", """
            Private Sub watched_Resize()
                Debug.Print Me.Label
            End Sub
            """));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("B", "A");
    }

    [AvaloniaFact]
    public async Task Window_input_passes_KeyPress_ByRef_through_the_form_and_both_classes()
    {
        var run = await Run($"""
            {ShowPair}
            """, Form(Block("TextBox", "Control1"), """
            Private Sub Control1_KeyDown(KeyCode As Integer, Shift As Integer)
                Debug.Print "form down"
            End Sub
            Private Sub Control1_KeyPress(KeyAscii As Integer)
                Debug.Print "form press " & KeyAscii
                KeyAscii = KeyAscii + 1
            End Sub
            """), Listener("TextBox", """
            Private Sub watched_KeyDown(KeyCode As Integer, Shift As Integer)
                Debug.Print Me.Label & " down"
            End Sub
            Private Sub watched_KeyPress(KeyAscii As Integer)
                Debug.Print Me.Label & " press " & KeyAscii
                KeyAscii = KeyAscii + 1
            End Sub
            """), window =>
            {
                var box = window.GetVisualDescendants().OfType<VBTextBox>().Single();
                box.IsFocused.Should().BeTrue();
                window.KeyPress(Key.A, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyTextInput("a");
                window.KeyRelease(Key.A, RawInputModifiers.None, PhysicalKey.None, null);
                Dispatcher.UIThread.RunJobs();
                box.Text.Should().Be("d");
            });

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form down", "B down", "A down", "form press 97", "B press 98", "A press 99");
    }

    [AvaloniaFact]
    public async Task A_class_can_cancel_Validate_when_a_click_would_leave_the_TextBox()
    {
        var run = await Run("""
            Set a = New Listener
            a.Watch Form1.Control1
            Form1.Show
            Form1.Control1.SetFocus
            """, Form(Block("TextBox", "Control1") + Block("CommandButton", "Other", 1), """
            Private Sub Other_Click()
                Debug.Print "clicked"
            End Sub
            """), Listener("TextBox", """
            Private Sub watched_Validate(Cancel As Boolean)
                Debug.Print "validate"
                Cancel = True
            End Sub
            """), window =>
            {
                var box = window.GetVisualDescendants().OfType<VBTextBox>().Single();
                var button = window.GetVisualDescendants().OfType<VBCommandButton>().Single();
                box.IsFocused.Should().BeTrue();
                var point = button.TranslatePoint(new Point(8, 8), window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                window.MouseUp(point, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                box.IsFocused.Should().BeTrue();
            });

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("validate");
    }

    [AvaloniaFact]
    public async Task Nothing_detaches_only_that_variable_and_it_can_watch_another_TextBox()
    {
        var run = await Run($"""
            {Pair}
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            b.Watch Nothing
            Form1.Control1.Text = "two"
            b.Watch Form1.Other
            Form1.Other.Text = "another"
            Unload Form1
            """, Form(Block("TextBox", "Control1") + Block("TextBox", "Other", 1), """
            Private Sub Control1_Change()
                Debug.Print "form"
            End Sub
            """), Listener("TextBox", TextChange));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form", "A", "B");
    }

    [AvaloniaFact]
    public async Task A_control_does_not_keep_its_listener_alive_and_a_listener_does_not_prevent_unload()
    {
        var run = await Run($"""
            {Pair}
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Set b = Nothing
            Form1.Control1.Text = "two"
            Unload Form1
            Debug.Print "forms " & Forms.Count
            """, Form(Block("TextBox", "Control1")), Listener("TextBox", TextChange + "\n" + """
            Private Sub Class_Terminate()
                If Label = "B" Then Debug.Print "B terminates"
            End Sub
            """));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("B terminates", "A", "forms 0");
    }

    [AvaloniaFact]
    public async Task A_queued_event_skips_a_listener_that_terminated_while_it_waited()
    {
        var run = await Run("Form1.Show", Form(Block("TextBox", "Control1"), """
            Private watcher As Listener
            Private Sub Form_Load()
                Set watcher = New Listener
                watcher.Watch Control1
            End Sub
            Public Sub DropListener()
                Set watcher = Nothing
            End Sub
            """), Listener("TextBox", """
            Private Sub watched_Change()
                Debug.Print "change"
            End Sub
            Private Sub Class_Terminate()
                Debug.Print "terminate"
            End Sub
            """), window =>
            {
                var context = window.Context;
                var box = window.GetVisualDescendants().OfType<VBTextBox>().Single();
                var queued = context.Events.Run("queue a change", async () =>
                {
                    using var posting = context.Events.Posting();
                    box.Text = "one";
                    context.Events.WaitingHandlers.Should().Contain("watched_Change");
                    await context.ExecuteControlEventAsync("DropListener", []);
                    return true;
                });
                Dispatcher.UIThread.RunJobs();
                queued.Exception.Should().BeNull();
                queued.IsCompletedSuccessfully.Should().BeTrue();
                context.Events.WaitingHandlers.Should().BeEmpty();
            });

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("terminate");
    }

    [AvaloniaFact]
    public async Task A_class_hears_a_control_made_with_Controls_Add()
    {
        var run = await Run("""
            Set a = New Listener
            Dim button As CommandButton
            Set button = Form1.Controls.Add("VB.CommandButton", "Added")
            a.Watch button
            button.Value = True
            Unload Form1
            """, Form("", """
            Private Sub Added_Click()
                Debug.Print "form"
            End Sub
            """), Listener("CommandButton", """
            Private Sub watched_Click()
                Debug.Print "class"
            End Sub
            """));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("class");
    }

    [AvaloniaFact]
    public async Task The_control_forms_error_boundary_reports_a_class_handler_error_once()
    {
        var run = await Run("""
            Set a = New Listener
            a.Watch Form1.Control1
            Form1.Control1.Text = "one"
            Debug.Print "after"
            Unload Form1
            """, Form(Block("TextBox", "Control1")), Listener("TextBox", """
            Private Sub watched_Change()
                Err.Raise 5
            End Sub
            """));

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<VBRunTimeException>().Which.Error.ErrNo.Should().Be(5);
        run.Printed.Should().Equal("after");
    }

    [AvaloniaTheory]
    [InlineData(false, "Form1.Other", "13")]
    [InlineData(true, "Form1.Other", "13")]
    [InlineData(false, "Form1.Control1(0)", "459")]
    public async Task A_TextBox_listener_refuses_wrong_control_kinds_and_array_elements(
        bool formListener, string source, string error)
    {
        var run = await Run($"""
            Set a = New Listener
            Dim candidate As Object
            Set candidate = {source}
            On Error Resume Next
            {(formListener ? "Form1" : "a")}.Watch candidate
            Debug.Print CStr(Err.Number)
            On Error GoTo 0
            Unload Form1
            """, Form(Block("TextBox", "Control1", extra: "Index = 0\n") + Block("CommandButton", "Other", 1),
                formListener ? Listener("TextBox") : ""), Listener("TextBox"));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(error);
    }

    private const string Pair = """
        Set a = New Listener
        Set b = New Listener
        a.Label = "A"
        b.Label = "B"
        """;

    private const string ShowPair = Pair + "\n" + """
        a.Watch Form1.Control1
        b.Watch Form1.Control1
        Form1.Show
        Form1.Control1.SetFocus
        """;

    private const string TextChange = """
        Private Sub watched_Change()
            Debug.Print Me.Label
        End Sub
        """;

    private static string Listener(string kind, string handlers = "") => $"""
        Private WithEvents watched As {kind}
        Public Label As String

        Public Sub Watch(ByVal source As Object)
            Set watched = source
        End Sub
        {handlers}
        """;

    private static string Block(string kind, string name, int tab = 0, string extra = "") => $"""
        Begin VB.{kind} {name}
            Left = 120
            Top = {120 + tab * 720}
            Width = 1200
            Height = 420
            TabIndex = {tab}
            {extra}
        End

        """;

    private static string Form(string controls, string handlers = "") => $"""
        VERSION 5.00
        Begin VB.Form Form1
            ClientWidth = 4000
            ClientHeight = 3000
            {controls}
        End
        Attribute VB_Name = "Form1"
        {handlers}
        """;

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    private sealed record Result(List<string> Printed, List<Exception> Errors);

    private static async Task<Result> Run(string main, string form, string listener, Action<VBFormRuntime>? input = null)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        project.AddForm(new FormDeserializer().Deserialize(project, form.ReplaceLineEndings("\r\n"), new Sink())!);
        AddModule("Listener", ModuleKind.ClassModule, listener);
        AddModule("Module1", ModuleKind.StandardModule, $"""
            Private a As Listener
            Private b As Listener
            Sub Main()
                {main}
            End Sub
            """);

        void AddModule(string name, ModuleKind kind, string code)
        {
            var module = new ModuleDefinition(project, name, kind);
            module.UpdateCode(code.ReplaceLineEndings("\r\n"));
            project.AddModule(module);
        }

        var result = new Result([], []);
        void OnError(VBWindowContext _, Exception error) => result.Errors.Add(error);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var owner = new Window();
        VBFormRuntime? window = null;
        var program = new VBProgram(project, new VBWindowContext(new StandaloneStandardLib(owner, "")), null,
            definition => window = (VBFormRuntime)VBLoader.OpenWindow(definition));
        VBDebugConsole.Output += result.Printed.Add;
        VBWindowContext.Faulted += OnError;
        VBWindowContext.RunTimeError += OnError;
        VBWindowContext.CompileError += OnError;
        try
        {
            var run = VBLoader.RunSubMain(program, cancel.Token);
            try
            {
                if (input is not null && !run.IsCompleted)
                {
                    Dispatcher.UIThread.RunJobs();
                    window!.IsVisible.Should().BeTrue();
                    window.UpdateLayout();
                    input(window);
                }
            }
            finally
            {
                if (input is not null)
                    cancel.Cancel();
                await run;
            }
            return result;
        }
        finally
        {
            VBDebugConsole.Output -= result.Printed.Add;
            VBWindowContext.Faulted -= OnError;
            VBWindowContext.RunTimeError -= OnError;
            VBWindowContext.CompileError -= OnError;
            owner.Close();
        }
    }
}
