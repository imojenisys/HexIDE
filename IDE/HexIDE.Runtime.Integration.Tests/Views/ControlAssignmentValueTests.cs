using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using static HexIDE.Runtime.Integration.Tests.Views.UserControlKeyTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9203, VB6 SP6 native and p-code, docs/vb6-fidelity-oracle/setting-a-standard-control-from-code-events-and-refusals.md.
public class ControlAssignmentValueTests
{
    private const string ButtonEvents = """
        Private Sub Command1_Click()
            Debug.Print ">click " & Command1.Value
        End Sub
        Private Sub Command1_MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)
            Debug.Print ">down " & Command1.Value
        End Sub
        Private Sub Command1_MouseUp(Button As Integer, Shift As Integer, X As Single, Y As Single)
            Debug.Print ">up " & Command1.Value
        End Sub
        Private Sub Command1_KeyUp(KeyCode As Integer, Shift As Integer)
            If KeyCode = 32 Then Debug.Print ">key up " & Command1.Value
        End Sub
        """;

    private static string Command(string roles = "") =>
        Block("VB.CommandButton", "Command1", 0, extra: $"Caption = \"&Go\"\n{roles}");

    private static void Check(bool shown, string controls, string code, string events, params string[] expected)
    {
        var run = MDIChildRuntimeTests.Run(shown ? "Form1.Show\nForm1.Probe" : "Load Form1", controls, ordinaryForm: true,
            form1Load: shown ? "" : code, form1Declarations: "Private Watching As Boolean", form1Events: events + (shown ? $"\nPublic Sub Probe()\n{code}\nEnd Sub" : ""));
        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line.StartsWith('>')).Should().Equal(expected);
    }

    public static TheoryData<bool, string, string> ButtonAssignments()
    {
        var rows = new TheoryData<bool, string, string>();
        foreach (var shown in new[] { false, true })
        {
            rows.Add(shown, "Command1.Value = True", ">click True");
            rows.Add(shown, "Command1.Value = 1", ">click True");
            rows.Add(shown, "Command1 = True", ">click True");
            rows.Add(shown, """CallByName Command1, "Value", VbLet, True""", ">click True");
            rows.Add(shown, "Command1.Enabled = False\nCommand1.Value = True", ">click True");
            rows.Add(shown, "Command1.Visible = False\nCommand1.Value = True", ">click True");
            rows.Add(shown, "Command1.Value = True\nCommand1.Value = True", ">click True|>click True");
            rows.Add(shown, "Command1.Value = False", "");
            rows.Add(shown, "Command1_Click", ">click False");
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ButtonAssignments))]
    public void Button_Value_follows_the_raised_Click(bool shown, string statement, string during) =>
        Check(shown, Command(), $"""
            Debug.Print ">before " & Command1.Value
            {statement}
            Debug.Print ">after " & Command1.Value
            """, ButtonEvents, [">before False", .. during.Split('|', StringSplitOptions.RemoveEmptyEntries), ">after False"]);

    [AvaloniaTheory]
    [InlineData(false, "Command1.Value = False", "")]
    [InlineData(true, "Command1.Value = False", "")]
    [InlineData(false, "Command1.Value = True", ">nested True")]
    [InlineData(true, "Command1.Value = True", ">nested True")]
    [InlineData(false, "Command1_Click", ">nested True")]
    [InlineData(true, "Command1_Click", ">nested True")]
    [InlineData(false, "DoEvents", "")]
    [InlineData(true, "DoEvents", "")]
    public void A_Click_keeps_Value_True_until_it_returns(bool shown, string statement, string nested) =>
        Check(shown, Command(), """
            Command1.Value = True
            Debug.Print ">after " & Command1.Value
            """, $"""
            Private Sub Command1_Click()
                Static Inside As Boolean
                If Inside Then
                    Debug.Print ">nested " & Command1.Value
                Else
                    Inside = True
                    Debug.Print ">enter " & Command1.Value
                    {statement}
                    Debug.Print ">leave " & Command1.Value
                    Inside = False
                End If
            End Sub
            """, [">enter True", .. nested.Split('|', StringSplitOptions.RemoveEmptyEntries), ">leave True", ">after False"]);

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_the_clicked_array_element_has_True_Value(bool shown) =>
        Check(shown, Command() + Block("VB.CommandButton", "cmd", 1, extra: "Index = 0")
                + Block("VB.CommandButton", "cmd", 2, extra: "Index = 1"),
            """
            Command1.Value = True
            Debug.Print ">after " & cmd(0).Value & " " & cmd(1).Value
            """, """
            Private Sub Command1_Click()
                cmd(1).Value = True
            End Sub
            Private Sub cmd_Click(Index As Integer)
                Debug.Print ">" & Index & " " & cmd(0).Value & " " & cmd(1).Value
            End Sub
            """, ">1 False True", ">after False False");

    [AvaloniaTheory]
    [InlineData("mouse", ">down False|>click True|>up False")]
    [InlineData("space", ">key up False|>click True")]
    [InlineData("enter", ">click True")]
    [InlineData("access key", ">click True")]
    [InlineData("default", ">click True")]
    [InlineData("cancel", ">click True")]
    public void Button_Value_is_True_only_in_the_Click_from_input(string gesture, string expected)
    {
        var roles = gesture switch { "default" => "Default = -1", "cancel" => "Cancel = -1", _ => "" };
        var run = MDIChildRuntimeTests.Run("Form1.Show", Command(roles) + Block("VB.TextBox", "Text1", 1),
            ordinaryForm: true, form1Events: ButtonEvents + """

            Public Sub ReadValue()
                Debug.Print ">after " & Command1.Value
            End Sub
            """, input: window =>
            {
                var button = Named(window, "Command1");
                if (gesture == "mouse")
                {
                    var at = button.TranslatePoint(new Point(10, 10), window)!.Value;
                    window.MouseMove(at);
                    window.MouseDown(at, MouseButton.Left);
                    window.MouseUp(at, MouseButton.Left);
                }
                else
                {
                    (gesture is "space" or "enter" ? button : Named(window, "Text1")).Focus().Should().BeTrue();
                    var (key, modifiers) = gesture switch
                    {
                        "space" => (Key.Space, RawInputModifiers.None),
                        "access key" => (Key.G, RawInputModifiers.Alt),
                        "cancel" => (Key.Escape, RawInputModifiers.None),
                        _ => (Key.Enter, RawInputModifiers.None),
                    };
                    window.KeyPress(key, modifiers, PhysicalKey.None, null);
                    window.KeyRelease(key, modifiers, PhysicalKey.None, null);
                }
                Dispatcher.UIThread.RunJobs();
                window.Context.ExecuteSub("ReadValue");
                Dispatcher.UIThread.RunJobs();
            });
        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line.StartsWith('>')).Should().Equal([.. expected.Split('|'), ">after False"]);
    }

    // The event pump runs this Click after the one already waiting in MsgBox (#9203).
    [AvaloniaFact]
    public void A_Click_waiting_behind_a_MsgBox_has_not_started()
    {
        var boxes = new List<Window>();
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window.Content is Dialogs.MessageBox)
                boxes.Add(window);
        });
        var run = MDIChildRuntimeTests.Run("Form1.Show", Command() + Block("VB.CommandButton", "Command2", 1),
            ordinaryForm: true, form1Events: """
            Public Sub BeginClick()
                Command1.Value = True
            End Sub
            Public Sub ReadValues()
                Debug.Print ">after " & Command1.Value & " " & Command2.Value
            End Sub
            Private Sub Command1_Click()
                Debug.Print ">before box " & Command1.Value & " " & Command2.Value
                MsgBox "Waiting"
                Debug.Print ">after box " & Command1.Value & " " & Command2.Value
            End Sub
            Private Sub Command2_Click()
                Debug.Print ">second " & Command1.Value & " " & Command2.Value
            End Sub
            """, input: window =>
            {
                window.Context.ExecuteSub("BeginClick");
                Dispatcher.UIThread.RunJobs();
                boxes.Should().ContainSingle();
                window.Events.IsWaitingOnWindow.Should().BeTrue();
                Named(window, "Command2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.Events.WaitingHandlers.Should().Contain("Command2_Click");
                boxes.Single().GetVisualDescendants().OfType<Button>().Single(button => button.Content?.ToString() == "OK")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.Context.ExecuteSub("ReadValues");
                Dispatcher.UIThread.RunJobs();
            });
        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line.StartsWith('>')).Should()
            .Equal(">before box True False", ">after box True False", ">second False True", ">after False False");
    }

    private static Control Named(Window window, string name) =>
        window.GetLogicalDescendants().OfType<Control>().Single(control => VBProps.GetName(control) == name);

    public static TheoryData<bool, string, string, int, int> ScrollSteps()
    {
        var rows = new TheoryData<bool, string, string, int, int>();
        foreach (var shown in new[] { false, true })
        foreach (var binding in new[] { "direct", "object", "CallByName" })
        {
            foreach (var value in new[] { "0", "-1", "-32768", "\"0\"", "Empty", "True", "False", "0.4", "0.5" })
                rows.Add(shown, binding, value, 380, 7);
            rows.Add(shown, binding, "1", 0, 1);
            rows.Add(shown, binding, "32767", 0, 32767);
            rows.Add(shown, binding, "\"3\"", 0, 3);
            rows.Add(shown, binding, "0.6", 0, 1);
            rows.Add(shown, binding, "1000", 0, 1000);
            rows.Add(shown, binding, "32768", 6, 7);
            rows.Add(shown, binding, "\"x\"", 13, 7);
            rows.Add(shown, binding, "Null", 94, 7);
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ScrollSteps))]
    public void Intrinsic_scroll_steps_check_the_coerced_Integer(bool shown, string binding, string value, int error, int step)
    {
        var code = new List<string> { "Dim target As Object", "On Error Resume Next" };
        var expected = new List<string>();
        foreach (var bar in new[] { "H", "V" })
        foreach (var property in new[] { "SmallChange", "LargeChange" })
        {
            var assignment = binding switch
            {
                "object" => $"target.{property} = {value}",
                "CallByName" => $"""CallByName {bar}, "{property}", VbLet, {value}""",
                _ => $"{bar}.{property} = {value}",
            };
            code.AddRange([$"Set target = {bar}", $"{bar}.{property} = 7", "Err.Clear", assignment,
                $"""Debug.Print ">{bar}.{property} " & Err.Number & " " & {bar}.{property}"""]);
            expected.Add($">{bar}.{property} {error} {step}");
        }
        Check(shown, Block("VB.HScrollBar", "H", 0, extra: "Max = 100") + Block("VB.VScrollBar", "V", 1, extra: "Max = 100"),
            string.Join('\n', code), "", [.. expected]);
    }

    public static TheoryData<bool, int, int, string, int, string, int> ComboEdits()
    {
        var rows = new TheoryData<bool, int, int, string, int, string, int>();
        foreach (var shown in new[] { false, true })
        foreach (var style in new[] { 0, 1, 2 })
        {
            void Row(int count, string statement, int error, string text, int selected = -1) =>
                rows.Add(shown, style, count, statement, error, style == 2 && selected < 0 ? "" : text, selected);
            foreach (var count in new[] { 0, 2 })
            {
                Row(count, "ListIndex = 5", 380, "");
                Row(count, "ListIndex = -2", 380, "");
                Row(count, "ListIndex = Combo1.ListCount", 380, "");
                Row(count, "ListIndex = -1", 0, "typed");
                Row(count, """List(Combo1.ListCount) = "new" """, 0, "");
                Row(count, """List(-1) = "new" """, 0, "");
            }
            Row(0, """List(1) = "new" """, 381, "typed");
            Row(2, """List(0) = "new" """, 0, "");
            Row(2, """List(1) = "new" """, 0, "");
            Row(2, "ListIndex = 40000", 6, "typed");
            Row(2, """ListIndex = "x" """, 13, "typed");
            Row(2, "ListIndex = Null", 94, "typed");
            Row(2, """List(9) = "new" """, 381, "typed");
            Row(2, """List(-5) = "new" """, -2147024882, "typed");
            Row(2, """AddItem "z" """, 0, "typed");
            Row(2, "RemoveItem 0", 0, "typed");
            Row(2, "ItemData(0) = 5", 0, "typed");
            Row(2, """AddItem "z", 9""", 5, "typed");
            Row(2, "RemoveItem 9", 5, "typed");
            Row(2, "ListIndex = 5", 380, "b", 1);
            Row(2, """List(1) = "new" """, 0, "new", 1);
            Row(2, """List(0) = "new" """, 0, "b", 1);
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ComboEdits))]
    public void An_editable_combo_clears_typed_text_only_for_measured_list_edits(
        bool shown, int style, int count, string statement, int error, string text, int selected)
    {
        var items = count == 0 ? "" : "Combo1.AddItem \"a\"\nCombo1.AddItem \"b\"";
        var setup = selected >= 0 ? "Combo1.ListIndex = 1" : style == 2 ? "" : """Combo1.Text = "typed" """;
        var caret = style != 2 && selected < 0 ? " & \" \" & Combo1.SelStart" : "";
        Check(shown, Block("VB.ComboBox", "Combo1", 0, extra: $"Style = {style}\nHeight = 1200"), $"""
            {items}
            {setup}
            On Error Resume Next
            Debug.Print ">before " & Combo1.ListIndex{caret}
            Watching = True
            Combo1.{statement}
            Debug.Print ">after " & Err.Number & " [" & Combo1.Text & "] " & Combo1.ListIndex{caret}
            """, """
            Private Sub Combo1_Click()
                If Watching Then Debug.Print ">Click"
            End Sub
            Private Sub Combo1_Change()
                If Watching Then Debug.Print ">Change"
            End Sub
            """, $">before {selected}{(caret.Length == 0 ? "" : " 0")}",
            $">after {error} [{text}] {selected}{(caret.Length == 0 ? "" : " 0")}");
    }
}
