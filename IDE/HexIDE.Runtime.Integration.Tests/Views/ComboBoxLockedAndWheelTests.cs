using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A ComboBox with Locked, by the mouse, the wheel and code (#9068), and the wheel over one without it (#9070). The keys are in KeysInControlsTests. Every
/// line is VB6's, from real clicks and notches: the oracle page is key-events-keydown-keypress-and-keyup.md.
/// </summary>
public class ComboBoxLockedAndWheelTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    [AvaloniaTheory]
    [InlineData(0, false, "Click cherry 0+0 3", "cherry 0+6 3")]
    [InlineData(0, true, "", "apple 0+5 1")]
    [InlineData(2, false, "Click cherry 3", "cherry 3")]
    [InlineData(2, true, "", "apple 1")]
    public void An_item_picked_with_the_mouse(int style, bool locked, string events, string after)
    {
        using var run = new Run(style, locked);
        run.Combo.IsDropDownOpen = true;
        Dispatcher.UIThread.RunJobs();
        run.Window.UpdateLayout();
        run.Log.Clear();

        var item = run.Combo.ContainerFromIndex(3)!;
        var top = TopLevel.GetTopLevel(item)!;
        var at = item.TranslatePoint(new Point(10, 5), top)!.Value;
        top.MouseMove(at);
        top.MouseDown(at, MouseButton.Left);
        top.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        run.Combo.IsDropDownOpen.Should().Be(locked);
        string.Join("~", run.Log).Should().Be(events);
        run.State().Should().Be(after);
    }

    [AvaloniaTheory]
    [InlineData(false, "Click kiwi 0+0 4", "kiwi 0+4 4")]
    [InlineData(true, "", "apple 0+5 1")]
    public void An_item_pressed_in_a_Simple_Combos_list(bool locked, string events, string after)
    {
        using var run = new Run(1, locked);

        var item = run.Combo.ContainerFromIndex(4)!;
        var at = item.TranslatePoint(new Point(10, 5), run.Window)!.Value;
        run.Window.MouseDown(at, MouseButton.Left);
        run.Window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        string.Join("~", run.Log).Should().Be(events);
        run.State().Should().Be(after);
    }

    [AvaloniaTheory]
    [InlineData(0, false, "Click avocado 0+0 2~Click cherry 0+0 3~Click avocado 0+0 2", "avocado 0+7 2")]
    [InlineData(0, true, "", "apple 0+5 1")]
    [InlineData(2, false, "Click avocado 2~Click cherry 3~Click avocado 2", "avocado 2")]
    [InlineData(2, true, "", "apple 1")]
    [InlineData(1, false, "", "apple 0+5 1")]
    [InlineData(1, true, "", "apple 0+5 1")]
    public void Two_notches_down_and_one_up(int style, bool locked, string events, string after)
    {
        using var run = new Run(style, locked);

        foreach (var notch in new[] { -1, -1, 1 })
            run.Turn(notch);

        string.Join("~", run.Log).Should().Be(events);
        run.State().Should().Be(after);
    }

    // Text = from code leaves the caret at the start. A click on the button has the list look for it, and where no item begins with it nothing changes.
    [AvaloniaTheory]
    [InlineData("qq", "qq 0+0 -1")]
    [InlineData("che", "cherry 0+6 3")]
    public void A_click_on_the_button_of_one_that_has_the_focus(string text, string open)
    {
        using var run = new Run(0, false, $"Combo1.Text = \"{text}\"");
        run.State().Should().Be($"{text} 0+0 -1");

        var at = new Point(run.Combo.Bounds.Width - 6, run.Combo.Bounds.Height / 2);
        at = run.Combo.TranslatePoint(at, run.Window)!.Value;
        run.Window.MouseDown(at, MouseButton.Left);
        run.Window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        run.Combo.IsDropDownOpen.Should().BeTrue();
        run.State().Should().Be(open);
        run.Log.Should().BeEmpty();
    }

    // Three notches in one turn, as a quick one sends them.
    [AvaloniaTheory]
    [InlineData(false, "KeyDown 40~Click avocado 2~KeyDown 40~Click cherry 3~KeyDown 40~Click kiwi 4~KeyDown 40~KeyDown 38~Click cherry 3")]
    [InlineData(true, "")]
    public void A_notch_is_an_arrows_KeyDown_without_a_KeyUp(bool locked, string events)
    {
        using var run = new Run(2, locked, keys: "KeyCode = KeyCode");

        run.Turn(-3);
        run.Turn(-1);
        run.Turn(1);

        string.Join("~", run.Log).Should().Be(events);
    }

    [AvaloniaFact]
    public void KeyCode_0_stops_a_notch()
    {
        using var run = new Run(2, false, keys: "KeyCode = 0");

        run.Turn(-1);

        run.Log.Should().Equal("KeyDown 40");
        run.State().Should().Be("apple 1");
    }

    [AvaloniaFact]
    public void Parts_of_a_notch_add_up_to_one()
    {
        using var run = new Run(2, false);

        foreach (var _ in Enumerable.Range(0, 5))
            run.Turn(-0.25);

        run.Log.Should().Equal("Click avocado 2");
    }

    [AvaloniaFact]
    public void The_wheel_stops_at_the_last_item_without_a_Click()
    {
        using var run = new Run(2, false);

        foreach (var _ in Enumerable.Range(0, 5))
            run.Turn(-1);

        run.Log.Should().Equal("Click avocado 2", "Click cherry 3", "Click kiwi 4");
    }

    [AvaloniaFact]
    public void The_wheel_turns_the_box_under_the_mouse_without_the_focus()
    {
        using var run = new Run(2, false);
        run.Window.FindDescendantOfType<VBTextBox>()!.Focus();
        Dispatcher.UIThread.RunJobs();

        run.Turn(-1);

        run.Log.Should().Equal("Click avocado 2");
        run.Combo.IsKeyboardFocusWithin.Should().BeFalse();
    }

    [AvaloniaFact]
    public void Code_still_changes_a_locked_box_and_reads_and_sets_Locked()
    {
        using var run = new Run(0, false, """
            Combo1.Locked = True
            Debug.Print "locked "; Combo1.Locked
            Combo1.Text = "new": Combo1.SelStart = 1: Combo1.SelText = "x"
            Combo1.ListIndex = 2
            On Error Resume Next
            Combo1.Locked = "abc": Debug.Print "err "; Err.Number: Err.Clear
            Combo1.Locked = 2: Debug.Print "two "; Combo1.Locked; " "; TypeName(Combo1.Locked)
            Combo1.Locked = Null: Debug.Print "null "; Err.Number: Err.Clear
            Combo1.Locked = 0: Debug.Print "off "; Combo1.Locked
            """);

        run.Early.Select(line => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries))).Should().Equal(
            "Click apple 0+5 1", "locked True", "Change new 0+0 -1", "Change nxew 2+0 -1", "Click avocado 0+7 2", "err 13", "two True Boolean", "null 94", "off False");
    }

    [AvaloniaFact]
    public void One_that_code_locks_later_takes_no_letters_until_its_unlocked()
    {
        using var run = new Run(0, false, "Combo1.Locked = True");

        run.Window.KeyTextInput("k");
        Dispatcher.UIThread.RunJobs();
        run.State().Should().Be("apple 0+5 1");

        run.Combo.Locked = false;
        run.Window.KeyTextInput("k");
        Dispatcher.UIThread.RunJobs();
        run.State().Should().Be("k 1+0 -1");
    }

    private sealed class Run : IDisposable
    {
        private readonly List<Exception> errors = [];
        private readonly Action<string> print;

        public VBFormRuntime Window { get; }
        public VBComboBox Combo { get; }
        public List<string> Early { get; } = [];
        public List<string> Log { get; } = [];

        public Run(int style, bool locked, string load = "", string? keys = null)
        {
            var state = style == 2 ? "Combo1.Text & \" \" & Combo1.ListIndex" : "Combo1.Text & \" \" & Combo1.SelStart & \"+\" & Combo1.SelLength & \" \" & Combo1.ListIndex";
            var source = $"""
                VERSION 5.00
                Begin VB.Form Form1
                   ClientHeight = 4500
                   ClientWidth = 6000
                   Begin VB.ComboBox Combo1
                      Height = {(style == 1 ? 1400 : 315)}
                      Left = 120
                      {(locked ? "Locked = -1  'True" : "")}
                      Style = {style}
                      TabIndex = 0
                      Top = 120
                      Width = 2500
                   End
                   Begin VB.TextBox Text1
                      Height = 285
                      Left = 3000
                      TabIndex = 1
                      Top = 2000
                      Width = 1500
                   End
                End
                Attribute VB_Name = "Form1"
                Private Sub Form_Load()
                Me.Show
                Combo1.SetFocus
                Combo1.AddItem "banana": Combo1.AddItem "apple": Combo1.AddItem "avocado": Combo1.AddItem "cherry": Combo1.AddItem "kiwi"
                Combo1.ListIndex = 1
                {load}
                End Sub
                Private Sub Combo1_Click()
                Debug.Print "Click " & {state}
                End Sub
                {(keys is null ? "" : $"Private Sub Combo1_KeyDown(KeyCode As Integer, Shift As Integer)\r\nDebug.Print \"KeyDown \" & KeyCode\r\n{keys}\r\nEnd Sub\r\nPrivate Sub Combo1_KeyUp(KeyCode As Integer, Shift As Integer)\r\nDebug.Print \"KeyUp\"\r\nEnd Sub")}
                {(style == 2 ? "" : $"Private Sub Combo1_Change()\r\nDebug.Print \"Change \" & {state}\r\nEnd Sub")}
                """;
            var project = new ProjectDefinition(VBProjectType.EXE, "P");
            var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new NullSink())!;
            project.AddForm(form);
            print = Early.Add;
            VBDebugConsole.Output += print;
            VBWindowContext.Faulted += Failed;
            VBLoader.RunForm(form, CancellationToken.None, out var window, null);
            Window = window;
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Combo = Window.FindDescendantOfType<VBComboBox>()!;
            VBDebugConsole.Output -= print;
            print = Log.Add;
            VBDebugConsole.Output += print;
        }

        private void Failed(VBWindowContext context, Exception error) => errors.Add(error);

        public void Turn(double notches)
        {
            // Over its text, which a Simple Combo's list is under.
            Window.MouseWheel(new Point(40, 18), new Vector(0, notches));
            Dispatcher.UIThread.RunJobs();
        }

        public string State()
        {
            errors.Should().BeEmpty();
            var (start, length) = Combo.TextSelection;
            return Combo.IsDropdownList ? $"{Combo.VBText} {Combo.SelectedIndex}" : $"{Combo.VBText} {start}+{length} {Combo.SelectedIndex}";
        }

        public void Dispose()
        {
            VBDebugConsole.Output -= print;
            VBWindowContext.Faulted -= Failed;
            Window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
