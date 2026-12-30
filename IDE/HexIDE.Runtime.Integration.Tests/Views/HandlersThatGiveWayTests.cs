using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components.InBox;
using MessageBox = HexIDE.Runtime.Dialogs.MessageBox;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A control does a key's or a click's work once the program's KeyDown or MouseDown is through (#9108). Each step has to log the same whether the handlers run at
/// once or give way before every statement, as they mostly do before their first one under a debugger.
/// </summary>
public class HandlersThatGiveWayTests
{
    private const string Common = "Object = \"{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}#2.0#0\"; \"MSCOMCTL.OCX\"";
    private const string Common2 = "Object = \"{86CF1D34-0C5F-11D2-A9FC-0000F8754DA1}#2.0#0\"; \"MSCOMCT2.OCX\"";
    private const string Keys = "KeyDown(KeyCode As Integer, Shift As Integer)|KeyUp(KeyCode As Integer, Shift As Integer)";
    private const string Mouse = "MouseDown(Button As Integer, Shift As Integer, x As Single, y As Single)|MouseUp(Button As Integer, Shift As Integer, x As Single, y As Single)|Click()";
    private const string Node = "(ByVal Node As MSComctlLib.Node)";

    // The library, the type, its size, what Load does, what each handler logs, and the handlers.
    private static readonly Dictionary<string, (string Ocx, string Type, int Width, int Height, string Load, string State, string Events)> Kinds = new()
    {
        ["TreeView"] = (Common, "MSComctlLib.TreeView", 4000, 2400, """
            K.Nodes.Add , , "a", "aaaa"
            K.Nodes.Add "a", 4, "b", "bbbb"
            K.Nodes.Add "a", 4, "e", "eeee"
            K.Nodes.Add , , "c", "cccc"
            K.Nodes.Add "c", 4, "d", "dddd"
            K.Style = 7
            K.LineStyle = 1
            Set K.SelectedItem = K.Nodes(1)
            """, "K.SelectedItem.Key & K.Nodes(1).Expanded & K.Nodes(4).Expanded", $"{Keys}|{Mouse}|DblClick()|NodeClick{Node}|Expand{Node}|Collapse{Node}"),
        ["Slider"] = (Common, "MSComctlLib.Slider", 4000, 500, "K.Max = 100\nK.Value = 50", "K.Value", $"{Keys}|{Mouse}|Scroll()|Change()"),
        ["UpDown"] = (Common2, "MSComCtl2.UpDown", 300, 2400, "K.Max = 100\nK.Value = 50", "K.Value",
            Mouse.Replace("|Click()", "") + "|Change()|UpClick()|DownClick()"),
    };

    private static string Form(string kind, string first = "", string body = "")
    {
        var (ocx, type, width, height, load, state, events) = Kinds[kind];
        return $"""
            VERSION 5.00
            {ocx}
            Begin VB.Form Form1
               ClientHeight    =   3600
               ClientWidth     =   6000
               Begin {type} K
                  Height          =   {height}
                  Left            =   120
                  TabIndex        =   0
                  Top             =   120
                  Width           =   {width}
               End
            End
            Attribute VB_Name = "Form1"
            Dim Ready As Boolean
            Private Function State() As String
               State = {state}
            End Function
            Private Sub Form_Load()
               {load}
               Ready = True
            End Sub
            {string.Join("\n", events.Split('|').Select(e => $"""
            Private Sub K_{e}
               If Ready Then Debug.Print "{e[..e.IndexOf('(')]} " & State()
               {(e.StartsWith(first + "(", StringComparison.Ordinal) ? body : "")}
            End Sub
            """))}
            """;
    }

    private sealed class Hand(VBFormRuntime window)
    {
        private readonly Pointer pointer = new(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        internal Control K { get; } = window.GetVisualDescendants().OfType<Control>().First(control => VBProps.GetName(control) == "K");
        private Point At(double x, double y) => K.TranslatePoint(new Point(x < 1 ? K.Bounds.Width * x : x, y < 1 ? K.Bounds.Height * y : y), window)!.Value;

        // Straight to the control, so that nothing the program still has to do gets a turn between one and the next.
        internal void Press(double x, double y, int count = 1) => K.RaiseEvent(new PointerPressedEventArgs(K, pointer, window, At(x, y), 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None, count));

        internal void Move(double x, double y) => K.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, K, pointer, window, At(x, y), 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));

        internal void Release(double x, double y) => K.RaiseEvent(new PointerReleasedEventArgs(K, pointer, window, At(x, y), 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));

        internal void Click(double x, double y, int count = 1)
        {
            Press(x, y, count);
            Release(x, y);
        }

        internal void Lose() => pointer.Capture(null);

        internal void Key(Key key)
        {
            K.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = K });
            K.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, Source = K });
        }
    }

    private static void Settle()
    {
        for (var i = 0; i < 60; i++) Dispatcher.UIThread.RunJobs();
    }

    private static List<string> Did(string form, Action<Hand> does, bool sliced) => ComboBoxSelectionTests.Run(form, (window, printed) =>
    {
        var hand = new Hand(window);
        hand.K.Focus();
        Settle();
        // A Slider's Click asks what's under the pointer, and that's known only once a frame has been drawn.
        var middle = hand.K.TranslatePoint(new Point(hand.K.Bounds.Width / 2, hand.K.Bounds.Height / 2), window)!.Value;
        bool Found() => window.InputHitTest(middle) is Visual hit && (ReferenceEquals(hit, hand.K) || hand.K.IsVisualAncestorOf(hit));
        for (var i = 0; i < 500 && !Found(); i++)
        {
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Settle();
            System.Threading.Thread.Sleep(1);
        }
        Found().Should().BeTrue("a click has to find the control");
        printed.Clear();
        does(hand);
        Settle();
        window.Context.Events.IsIdle.Should().BeTrue();
    }, sliced);

    private static readonly Dictionary<string, Action<Hand>> Steps = new()
    {
        ["label"] = hand => hand.Click(48, 24),
        ["label, twice"] = hand => { hand.Click(48, 24); hand.Click(48, 24, 2); },
        ["plus"] = hand => hand.Click(19, 8),
        ["two labels"] = hand => { hand.Click(48, 24); hand.Click(48, 8); },
        ["empty"] = hand => hand.Click(48, 0.9),
        ["right side"] = hand => hand.Click(0.9, 0.5),
        ["left side"] = hand => hand.Click(20, 0.5),
        ["lower half"] = hand => hand.Click(0.5, 0.9),
        ["upper half"] = hand => hand.Click(0.5, 0.1),
        ["drag"] = hand => { hand.Press(0.5, 0.5); hand.Move(0.55, 0.5); hand.Move(0.6, 0.5); hand.Release(0.6, 0.5); },
        ["two presses"] = hand => { hand.Click(0.9, 0.5); hand.Click(0.9, 0.5); },
        ["lost"] = hand => { hand.Press(0.9, 0.5); hand.Lose(); },
        ["key and press"] = hand => { hand.Key(Key.Down); hand.Click(48, 0.5); },
    };

    public static TheoryData<string, string> Each => new(
        new[] { Key.Down, Key.Up, Key.Left, Key.Right, Key.Home, Key.End, Key.PageDown, Key.PageUp }.SelectMany(key => new[] { ("TreeView", "key " + key), ("Slider", "key " + key) })
            .Concat(new[] { Key.Add, Key.Subtract, Key.Multiply, Key.Enter }.Select(key => ("TreeView", "key " + key)))
            .Concat(new[] { "label", "label, twice", "plus", "two labels", "empty", "key and press" }.Select(step => ("TreeView", step)))
            .Concat(new[] { "right side", "left side", "drag", "two presses", "lost", "key and press" }.Select(step => ("Slider", step)))
            .Concat(new[] { "lower half", "upper half", "two presses", "lost" }.Select(step => ("UpDown", step))));

    [AvaloniaTheory]
    [MemberData(nameof(Each))]
    public void A_handler_that_gives_way_changes_nothing(string kind, string step)
    {
        Action<Hand> does = step.StartsWith("key ", StringComparison.Ordinal) && Enum.TryParse<Key>(step[4..], out var key) ? hand => hand.Key(key) : Steps[step];
        Did(Form(kind), does, sliced: true).Should().Equal(Did(Form(kind), does, sliced: false));
    }

    // VB6 raises MouseDown first, and the control does its part after it.
    [AvaloniaTheory]
    [InlineData("TreeView", "label", "MouseDown aFalseFalse", "NodeClick cFalseFalse")]
    [InlineData("Slider", "right side", "MouseDown 50", "Scroll 55")]
    [InlineData("UpDown", "upper half", "MouseDown 50", "Change 51")]
    [InlineData("TreeView", "key Down", "KeyDown aFalseFalse", "NodeClick cFalseFalse")]
    [InlineData("Slider", "key Down", "KeyDown 50", "Scroll 51")]
    public void The_handler_sees_the_control_as_it_was(string kind, string step, string before, string after)
    {
        Action<Hand> does = step.StartsWith("key ", StringComparison.Ordinal) ? hand => hand.Key(Enum.Parse<Key>(step[4..])) : Steps[step];
        foreach (var sliced in new[] { false, true })
            Did(Form(kind), does, sliced).Take(2).Should().Equal(before, after);
    }

    // What MouseDown changes is what the click finds, and what it takes away is gone.
    [AvaloniaTheory]
    [InlineData("TreeView", "label", "MouseDown", "K.Nodes.Remove \"c\"", "MouseDown aFalseFalse;MouseUp a;Click a")]
    [InlineData("TreeView", "label", "MouseDown", "K.Nodes(1).Expanded = True", "MouseDown aFalseFalse;Expand aTrueFalse;MouseUp aTrueFalse;Click aTrueFalse")]
    [InlineData("TreeView", "plus", "MouseDown", "K.Nodes.Clear: Ready = False", "MouseDown aFalseFalse")]
    [InlineData("TreeView", "key Down", "KeyDown", "Set K.SelectedItem = K.Nodes(4)", "KeyDown aFalseFalse;KeyUp cFalseFalse")]
    [InlineData("Slider", "right side", "MouseDown", "K.Value = 10", "MouseDown 50;Change 10;Scroll 15;MouseUp 15;Click 15;Change 15")]
    [InlineData("Slider", "key Down", "KeyDown", "K.Value = 10", "KeyDown 50;Change 10;Scroll 11;KeyUp 11;Change 11")]
    [InlineData("UpDown", "upper half", "MouseDown", "K.Value = 10", "MouseDown 50;Change 10;Change 11;MouseUp 11;UpClick 11")]
    public void The_control_goes_by_what_the_handler_leaves(string kind, string step, string first, string body, string logged)
    {
        Action<Hand> does = step.StartsWith("key ", StringComparison.Ordinal) ? hand => hand.Key(Enum.Parse<Key>(step[4..])) : Steps[step];
        var form = Form(kind, first, body);
        if (body.Contains("Remove \"c\"", StringComparison.Ordinal))
            form = form.Replace("K.SelectedItem.Key & K.Nodes(1).Expanded & K.Nodes(4).Expanded",
                "K.SelectedItem.Key\n   If K.Nodes.Count = 5 Then State = State & K.Nodes(1).Expanded & K.Nodes(4).Expanded");
        foreach (var sliced in new[] { false, true })
            Did(form, does, sliced).Should().Equal(logged.Split(';'), sliced ? "sliced" : "at once");
    }

    // The menu has what the handler has just put into it, and doesn't open for a button that's gone.
    [AvaloniaTheory]
    [InlineData("Set m = Button.ButtonMenus.Add(, , \"new\")", "new")]
    [InlineData("Bar.Buttons.Clear", null)]
    public void A_Toolbars_menu_opens_once_its_handler_is_through(string body, string? entries)
    {
        var form = $"""
            VERSION 5.00
            {Common}
            Begin VB.Form Form1
               ClientHeight    =   3600
               ClientWidth     =   6000
               Begin MSComctlLib.Toolbar K
                  Height          =   600
                  Left            =   0
                  TabIndex        =   0
                  Top             =   0
                  Width           =   6000
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
               K.Buttons.Add , "a", "Alpha", 5
            End Sub
            Private Sub K_ButtonDropDown(ByVal Button As MSComctlLib.Button)
               Dim m, i
               i = 1
               {body.Replace("Bar.", "K.")}
               Debug.Print "through"
            End Sub
            """;
        foreach (var sliced in new[] { false, true })
            ComboBoxSelectionTests.Run(form, (window, printed) =>
            {
                var bar = window.GetVisualDescendants().OfType<VBToolbar>().Single();
                var button = bar.GetVisualDescendants().OfType<Button>().First();
                var at = button.TranslatePoint(new Point(button.Bounds.Width - 3, button.Bounds.Height / 2), window)!.Value;
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
                Settle();
                var menus = bar.GetVisualDescendants().OfType<Control>().Select(FlyoutBase.GetAttachedFlyout).OfType<MenuFlyout>().ToList();
                string.Join(",", menus.SelectMany(menu => menu.Items.OfType<MenuItem>()).Select(entry => entry.Header)).Should().Be(entries ?? "", sliced ? "sliced" : "at once");
                menus.Should().HaveCount(entries is null ? 0 : 1);
                menus.ForEach(menu => menu.Hide());
            }, sliced).Should().Equal("through");
    }

    // The box stands before the control has done anything. After the answer it does it, once.
    [AvaloniaTheory]
    [InlineData("TreeView", "label", "MouseDown", "aFalseFalse", "NodeClick cFalseFalse")]
    [InlineData("TreeView", "key Down", "KeyDown", "aFalseFalse", "NodeClick cFalseFalse")]
    [InlineData("Slider", "right side", "MouseDown", "50", "Scroll 55")]
    [InlineData("Slider", "key Down", "KeyDown", "50", "Scroll 51")]
    [InlineData("UpDown", "upper half", "MouseDown", "50", "Change 51")]
    public void A_MsgBox_in_the_handler_comes_first(string kind, string step, string first, string before, string after)
    {
        Action<Hand> does = step.StartsWith("key ", StringComparison.Ordinal) ? hand => hand.Key(Enum.Parse<Key>(step[4..])) : Steps[step];
        var boxes = new List<Window>();
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => { if (window.Content is MessageBox) boxes.Add(window); });
        var log = Did(Form(kind, first, "MsgBox \"wait\"\n   Debug.Print \"answered \" & State()"), hand =>
        {
            does(hand);
            Settle();
            ((Control)boxes.Single().Content!).GetVisualDescendants().OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }, sliced: false);
        log.Take(3).Should().Equal($"{first} {before}", $"answered {before}", after);
        log.Count(line => line == after).Should().Be(1);
    }

    // The pointer is lost while MouseDown is still at work. The control takes its one step then, and none after it, as it does while a button is held.
    [AvaloniaTheory]
    [InlineData("Slider", "MouseDown 50;Scroll 55")]
    [InlineData("UpDown", "MouseDown 50;Change 51")]
    public void Without_the_pointer_a_control_takes_no_second_step(string kind, string logged) =>
        Did(Form(kind), hand =>
        {
            hand.Press(0.9, kind == "Slider" ? 0.5 : 0.1);
            hand.Lose();
            // A held control repeats by a timer, and only a frame lets one come due.
            var frame = new DispatcherFrame();
            using var end = DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromSeconds(1.2));
            Dispatcher.UIThread.PushFrame(frame);
        }, sliced: true).Should().Equal(logged.Split(';'));

    // On a Mac the window behind a box hears of no release, and the control doesn't lose the pointer either. One step comes once the box is answered, and no other.
    [AvaloniaTheory]
    [InlineData("Slider", "MouseDown 50;Scroll 55;Change 55")]
    [InlineData("UpDown", "MouseDown 50;Change 51")]
    public void Behind_a_box_in_MouseDown_a_control_is_not_held_any_more(string kind, string logged)
    {
        var boxes = new List<Window>();
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => { if (window.Content is MessageBox) boxes.Add(window); });
        Did(Form(kind, "MouseDown", "MsgBox \"wait\""), hand =>
        {
            hand.Press(0.9, kind == "Slider" ? 0.5 : 0.1);
            Settle();
            ((Control)boxes.Single().Content!).GetVisualDescendants().OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var frame = new DispatcherFrame();
            using var end = DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromSeconds(1.2));
            Dispatcher.UIThread.PushFrame(frame);
        }, sliced: false).Should().Equal(logged.Split(';'));
    }

    // The first step that a held control repeats has a handler at work for some seconds, in which its timer comes due six times and more. One step waits behind it, not all of them, or the
    // control would go on stepping long after the button is up. A second one can come due before the release has its turn.
    [AvaloniaTheory]
    [InlineData("Slider", "Scroll", "60", 3.2, "MouseDown 50;Scroll 55;Scroll 60")]
    [InlineData("UpDown", "Change", "52", 1.5, "MouseDown 50;Change 51;Change 52")]
    public void Behind_a_slow_handler_one_step_waits(string kind, string first, string slow, double seconds, string before)
    {
        var body = $"""
            Dim t As Single, n As Long
               If State() <> "{slow}" Then Exit Sub
               t = Timer
               Do While Timer >= t And Timer < t + {FormattableString.Invariant($"{seconds}")}: n = n + 1: Loop
               Debug.Print "through"
            """;
        var log = Did(Form(kind, first, body), hand =>
        {
            var frame = new DispatcherFrame();
            Action<string> heard = line => { if (line == "through") frame.Continue = false; };
            VBDebugConsole.Output += heard;
            try
            {
                using var late = DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromSeconds(30));
                hand.Press(0.9, kind == "Slider" ? 0.5 : 0.1);
                Dispatcher.UIThread.PushFrame(frame);
                hand.Release(0.9, kind == "Slider" ? 0.5 : 0.1);
            }
            finally
            {
                VBDebugConsole.Output -= heard;
            }
        }, sliced: true);
        var through = log.IndexOf("through");
        string.Join(";", log.Take(through)).Should().Be(before);
        log.Skip(through).Count(line => line.StartsWith(first + " ", StringComparison.Ordinal)).Should().BeInRange(1, 2, string.Join(";", log));
    }

    // SingleSel closes one node and opens another, and each of the program's handlers sees its own step.
    [AvaloniaFact]
    public void Each_step_of_SingleSel_waits_for_its_handler()
    {
        var form = Form("TreeView").Replace("Ready = True", "K.SingleSel = True\n   K.Nodes(1).Expanded = True\n   Ready = True");
        foreach (var sliced in new[] { false, true })
            Did(form, hand => hand.Click(48, 56), sliced).Should().Equal("MouseDown aTrueFalse", "Collapse aFalseFalse", "Expand aFalseTrue", "NodeClick cFalseTrue",
                "MouseUp cFalseTrue", "Click cFalseTrue");
    }

    // The node under the pointer has gone with the program's Collapse, so nothing is selected.
    [AvaloniaFact]
    public void A_node_that_Collapse_takes_away_is_not_selected()
    {
        var form = Form("TreeView", "Collapse", "K.Nodes.Remove \"c\"").Replace("Ready = True", "K.SingleSel = True\n   K.Nodes(1).Expanded = True\n   Ready = True")
            .Replace("K.SelectedItem.Key & K.Nodes(1).Expanded & K.Nodes(4).Expanded", "K.SelectedItem.Key & K.Nodes.Count");
        foreach (var sliced in new[] { false, true })
            Did(form, hand => hand.Click(48, 56), sliced).Should().Equal("MouseDown a5", "Collapse a5", "MouseUp a3", "Click a3");
    }

    // A click on the label of the node that's selected already starts its editor a double-click later: after the release, whose turn comes after the press.
    [AvaloniaFact]
    public void The_release_after_a_press_on_the_selected_label_starts_its_editor()
    {
        foreach (var sliced in new[] { false, true })
        {
            var edits = 0;
            Did(Form("TreeView"), hand =>
            {
                ((VBTreeView)hand.K).ScheduleLabelEdit = (_, _) => { edits++; return new System.Threading.CancellationTokenSource(); };
                hand.Click(48, 8);
            }, sliced);
            edits.Should().Be(1, sliced ? "sliced" : "at once");
        }
    }
}
