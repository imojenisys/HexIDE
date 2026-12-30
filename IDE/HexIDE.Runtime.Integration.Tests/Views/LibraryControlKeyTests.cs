using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class LibraryControlKeyTests
{
    private static readonly string[] Controls = ["ListView", "TreeView", "TabStrip", "SSTab", "Slider", "MonthView"];

    // #9298, sections 1 and 5 (VB6 SP6, native and p-code). Raw Control is the VB6 modifier under test.
    public static IEnumerable<TheoryDataRow<string, bool, Key, RawInputModifiers, int, int, string?>> Keys()
    {
        (Key Key, RawInputModifiers Modifiers, int Code, int Ascii, string? Text)[] rows =
        [
            (Key.Delete, 0, 46, 0, null), (Key.Insert, 0, 45, 0, null),
            (Key.F2, 0, 113, 0, null), (Key.F5, 0, 116, 0, null), (Key.F12, 0, 123, 0, null),
            (Key.Left, 0, 37, 0, null), (Key.Up, 0, 38, 0, null),
            (Key.Right, 0, 39, 0, null), (Key.Down, 0, 40, 0, null),
            (Key.Home, 0, 36, 0, null), (Key.End, 0, 35, 0, null),
            (Key.PageUp, 0, 33, 0, null), (Key.PageDown, 0, 34, 0, null),
            (Key.Down, RawInputModifiers.Shift, 40, 0, null), (Key.Delete, RawInputModifiers.Shift, 46, 0, null),
            (Key.Down, RawInputModifiers.Control, 40, 0, null),
            (Key.LeftShift, RawInputModifiers.Shift, 16, 0, null), (Key.LeftCtrl, RawInputModifiers.Control, 17, 0, null),
            (Key.C, 0, 67, 99, "c"), (Key.C, RawInputModifiers.Shift, 67, 67, "C"),
            (Key.D5, 0, 53, 53, "5"), (Key.Space, 0, 32, 32, " "),
            (Key.Add, 0, 107, 43, "+"), (Key.Subtract, 0, 109, 45, "-"), (Key.Multiply, 0, 106, 42, "*"),
            (Key.Back, 0, 8, 8, null), (Key.Enter, 0, 13, 13, null), (Key.Escape, 0, 27, 27, null),
            (Key.A, RawInputModifiers.Control, 65, 1, null), (Key.C, RawInputModifiers.Control, 67, 3, null),
            (Key.Space, RawInputModifiers.Control, 32, 32, null), (Key.Enter, RawInputModifiers.Control, 13, 10, null),
            (Key.Tab, 0, 9, 0, null), (Key.Tab, RawInputModifiers.Shift, 9, 0, null),
        ];
        foreach (var control in Controls)
            foreach (var preview in new[] { false, true })
                foreach (var (key, modifiers, code, ascii, text) in rows)
                    yield return new(control, preview, key, modifiers, code, ascii, text);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Keys))]
    public void Measured_key_events(string control, bool preview, Key key, RawInputModifiers modifiers, int code, int ascii, string? text)
    {
        var expected = new List<string>();
        var shift = modifiers == RawInputModifiers.Control ? 2 : modifiers == RawInputModifiers.Shift ? 1 : 0;
        var releasedShift = key is Key.LeftShift or Key.LeftCtrl ? 0 : shift;
        var sstab = control == "SSTab";
        var previewKey = preview && (sstab ? key is not (Key.Left or Key.Right)
            : code is not (>= 33 and <= 40) && !(control == "TreeView" && key is Key.Add or Key.Subtract));
        if (key != Key.Tab || sstab)
        {
            if (previewKey) expected.Add($"fD{code}:{shift}");
            expected.Add($"D{code}:{shift}");
        }
        if (ascii != 0)
        {
            if (preview) expected.Add($"fP{ascii}");
            expected.Add($"P{ascii}");
        }
        if (key != Key.Tab)
        {
            // SSTab gives Up/Down's release to the newly focused control (section 2).
            var receiver = sstab && modifiers == 0 ? key switch { Key.Up => "previous", Key.Down => "next", _ => "" } : "";
            if (previewKey) expected.Add($"fU{code}:{releasedShift}");
            expected.Add($"{receiver}U{code}:{releasedShift}");
        }
        var log = Run(control, preview, (window, _) => Send(window, key, modifiers, text), otherKeys: true);
        log.Should().Equal(expected);
    }

    // #9298, section 2. One log contains the key events and the work each key does.
    [AvaloniaTheory]
    [InlineData("ListView", Key.Down, RawInputModifiers.None, null, "D40:0 ItemClick:cherry U40:0")]
    [InlineData("ListView", Key.Down, RawInputModifiers.Shift, null, "D40:1 ItemClick:cherry U40:1")]
    [InlineData("ListView", Key.Down, RawInputModifiers.Control, null, "D40:2 ItemClick:cherry U40:2")]
    [InlineData("ListView", Key.Left, RawInputModifiers.None, null, "D37:0 ItemClick:banana U37:0")]
    [InlineData("ListView", Key.Right, RawInputModifiers.None, null, "D39:0 ItemClick:banana U39:0")]
    [InlineData("ListView", Key.Space, RawInputModifiers.None, " ", "fD32:0 D32:0 fP32 P32 ItemClick:banana fU32:0 U32:0")]
    [InlineData("ListView", Key.C, RawInputModifiers.None, "c", "fD67:0 D67:0 fP99 P99 ItemClick:cherry fU67:0 U67:0")]
    [InlineData("TreeView", Key.Down, RawInputModifiers.None, null, "D40:0 NodeClick:cherry U40:0")]
    [InlineData("TreeView", Key.Down, RawInputModifiers.Control, null, "D40:2 U40:2")]
    [InlineData("TreeView", Key.Right, RawInputModifiers.None, null, "D39:0 Expand U39:0")]
    [InlineData("TreeView", Key.Add, RawInputModifiers.None, "+", "D107:0 Expand fP43 P43 U107:0")]
    [InlineData("TreeView", Key.Enter, RawInputModifiers.None, null, "Expand fD13:0 D13:0 fP13 P13 fU13:0 U13:0")]
    [InlineData("TreeView", Key.C, RawInputModifiers.None, "c", "fD67:0 D67:0 fP99 P99 NodeClick:cherry fU67:0 U67:0")]
    [InlineData("TabStrip", Key.Right, RawInputModifiers.None, null, "D39:0 BeforeClick Click U39:0")]
    [InlineData("TabStrip", Key.End, RawInputModifiers.None, null, "D35:0 BeforeClick Click U35:0")]
    [InlineData("Slider", Key.Right, RawInputModifiers.None, null, "D39:0 Scroll U39:0 Change")]
    [InlineData("Slider", Key.PageDown, RawInputModifiers.None, null, "D34:0 Scroll U34:0 Change")]
    [InlineData("Slider", Key.End, RawInputModifiers.None, null, "D35:0 Change U35:0 Change")]
    [InlineData("SSTab", Key.Right, RawInputModifiers.None, null, "D39:0 Click U39:0")]
    [InlineData("SSTab", Key.Down, RawInputModifiers.None, null, "fD40:0 D40:0 fU40:0 nextU40:0")]
    [InlineData("MonthView", Key.Left, RawInputModifiers.None, null, "D37:0 SelChange:6-14 U37:0")]
    [InlineData("MonthView", Key.Up, RawInputModifiers.None, null, "D38:0 SelChange:6-8 U38:0")]
    [InlineData("MonthView", Key.PageUp, RawInputModifiers.None, null, "D33:0 SelChange:5-15 U33:0")]
    [InlineData("MonthView", Key.Down, RawInputModifiers.Shift, null, "D40:1 U40:1")]
    [InlineData("MonthView", Key.Down, RawInputModifiers.Control, null, "D40:2 SelChange:6-22 U40:2")]
    public void Key_work_runs_between_its_measured_events(string control, Key key, RawInputModifiers modifiers, string? text, string expected)
    {
        var log = Run(control, true, (window, _) => Send(window, key, modifiers, text), actions: true, otherKeys: true);
        log.Should().Equal(expected.Split(' '));
    }

    // #9298, sections 3–5. The handlers change their actual ByRef arguments.
    [AvaloniaTheory]
    [InlineData("ListView", Key.Down, null, "Box1 D 0", "D40:0 U40:0")]
    [InlineData("ListView", Key.Delete, null, "Box1 D 38", "fD46:0 D46:0 ItemClick:apple fU46:0 U46:0")]
    [InlineData("TreeView", Key.Right, null, "Box1 D 0", "D39:0 U39:0")]
    [InlineData("TreeView", Key.Add, "+", "Box1 D 0", "D107:0 fP43 P43 U107:0")]
    [InlineData("TreeView", Key.Enter, null, "Box1 D 0", "Expand fD13:0 D13:0 fP13 P13 fU13:0 U13:0")]
    [InlineData("TreeView", Key.Delete, null, "Box1 D 38", "fD46:0 D46:0 NodeClick:apple fU46:0 U46:0")]
    [InlineData("TabStrip", Key.Right, null, "Box1 D 0", "D39:0 U39:0")]
    [InlineData("SSTab", Key.Right, null, "Box1 D 0", "D39:0 Click U39:0")]
    [InlineData("Slider", Key.Right, null, "Box1 D 0", "D39:0 U39:0 Change")]
    [InlineData("Slider", Key.Delete, null, "Box1 D 38", "fD46:0 D46:0 Scroll fU46:0 U46:0")]
    [InlineData("MonthView", Key.Down, null, "Box1 D 0", "D40:0 U40:0")]
    [InlineData("MonthView", Key.Delete, null, "Box1 D 38", "fD46:0 D46:0 SelChange:6-8 fU46:0 U46:0")]
    [InlineData("ListView", Key.C, "c", "Box1 D 0", "fD67:0 D67:0 fP99 P99 ItemClick:cherry fU67:0 U67:0")]
    [InlineData("ListView", Key.Space, " ", "Box1 D 0", "fD32:0 D32:0 fP32 P32 ItemClick:banana fU32:0 U32:0")]
    [InlineData("ListView", Key.Space, " ", "Box1 P 0", "fD32:0 D32:0 fP32 P32 fU32:0 U32:0")]
    [InlineData("ListView", Key.C, "c", "Form D 0", "fD67:0 fU67:0 U67:0")]
    [InlineData("TreeView", Key.C, "c", "Form D 38", "fD67:0 D38:0 NodeClick:apple fU67:0 U67:0")]
    [InlineData("ListView", Key.C, "c", "Form P 0", "fD67:0 D67:0 fP99 fU67:0 U67:0")]
    [InlineData("ListView", Key.C, "c", "Box1 P 100", "fD67:0 D67:0 fP99 P99 ItemClick:date fU67:0 U67:0")]
    [InlineData("TreeView", Key.C, "c", "Form P 100", "fD67:0 D67:0 fP99 P100 NodeClick:date fU67:0 U67:0")]
    [InlineData("TreeView", Key.C, "c", "Box1 P 0", "fD67:0 D67:0 fP99 P99 fU67:0 U67:0")]
    public void ByRef_arguments_change_what_the_key_does(string control, Key key, string? text, string change, string expected)
    {
        var log = Run(control, true, (window, _) => Send(window, key, text: text), actions: true, change: change);
        log.Should().Equal(expected.Split(' '));
    }

    [AvaloniaFact]
    public void Zero_KeyAscii_stops_ItemClick_but_still_checks_the_item()
    {
        var log = Run("ListView", false, (window, _) => Send(window, Key.Space, text: " "), actions: true,
            change: "Box1 P 0", configure: source => source.Replace("Box1.View = 3", "Box1.View = 3: Box1.Checkboxes = True"));
        log.Should().Equal("D32:0", "ItemCheck:banana", "P32", "U32:0");
    }

    // #9112, #9298 section 6. The fixtures use the measured item/node order and a hidden child.
    [AvaloniaTheory]
    [InlineData("ListView", "coc", "cherry coconut coconut")]
    [InlineData("ListView", "ccc", "cherry coconut cherry")]
    [InlineData("ListView", "aa", "apple apple")]
    [InlineData("ListView", "bc", "banana")]
    [InlineData("ListView", " c", "banana cherry")]
    [InlineData("TreeView", "co", "cherry coat")]
    [InlineData("TreeView", "cc", "cherry coat")]
    [InlineData("TreeView", "aa", "apple")]
    [InlineData("TreeView", "be", "")]
    [InlineData("TreeView", "dc", "date")]
    public void Letters_search_visible_entries_in_order(string control, string letters, string expected)
    {
        var log = Run(control, false, (window, _) =>
        {
            foreach (var letter in letters)
                Send(window, letter == ' ' ? Key.Space : Key.A + (letter - 'a'), text: letter.ToString());
        }, actions: true);
        log.Where(entry => entry.Contains("Click:", StringComparison.Ordinal))
            .Select(entry => entry.Split(':')[1]).Should().Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [AvaloniaTheory]
    [InlineData("ListView")]
    [InlineData("TreeView")]
    [InlineData("TabStrip")]
    [InlineData("SSTab")]
    [InlineData("Slider")]
    [InlineData("MonthView")]
    public void No_keyboard_key_ends_the_program(string control)
    {
        Run(control, true, (window, box) =>
        {
            foreach (var modifiers in new[] { RawInputModifiers.None, RawInputModifiers.Shift, RawInputModifiers.Control })
                foreach (var key in Enum.GetValues<Key>().Distinct().Where(key => key != Key.None))
                {
                    box.Focus();
                    Send(window, key, modifiers);
                }
        });
    }

    [AvaloniaTheory]
    [InlineData("ListView")]
    [InlineData("TreeView")]
    public void A_pause_expires_the_prefix(string control)
    {
        var log = Run(control, false, (window, _) =>
        {
            Send(window, Key.C, text: "c");
            Thread.Sleep(TimeSpan.FromMilliseconds(1120));
            Send(window, Key.O, text: "o");
        }, actions: true);
        log.Where(entry => entry.Contains("Click:", StringComparison.Ordinal))
            .Select(entry => entry.Split(':')[1]).Should().Equal("cherry");
    }

    // What typing leads to, letter by letter, in both controls alike (VB6 SP6, native and p-code, 30 December 2026).
    [Theory]
    [InlineData(1, "c", "2")]
    [InlineData(1, "ch", "2 2")]
    [InlineData(1, "chi", "2 2 3")]
    [InlineData(1, "cho", "2 2 4")]
    [InlineData(1, "cc", "2 3")]
    [InlineData(1, "ccc", "2 3 4")]
    [InlineData(1, "ccd", "2 3 15")]
    [InlineData(1, "cch", "2 3 3")]
    [InlineData(1, "cherry p", "2 2 2 2 2 2 6 6")]
    [InlineData(1, "chxc", "2 2 2 2")]
    [InlineData(1, "a c", "7 7 8")]
    [InlineData(1, "aa", "7 8")]
    [InlineData(1, "x", "1")]
    [InlineData(1, "12", "9 10")]
    [InlineData(1, "11", "9 10")]
    [InlineData(1, "1 ", "9 11")]
    [InlineData(1, "-", "12")]
    [InlineData(1, "\u00e9", "13")]
    [InlineData(1, "\u00e4", "14")]
    [InlineData(2, "ch", "3 3")]
    [InlineData(2, "che", "3 3 6")]
    [InlineData(1, " c", "1 2")]
    public void Typing_finds_the_item_that_VB6_finds(int selected, string typed, string reached)
    {
        string[] items = ["apple", "cherry", "chive", "chorus", "date", "cherry pie", "a b", "a c", "10", "12", "1 x", "-5", "\u00e9clair", "\u00c4rger", "ccd"];
        var search = new KeyboardPrefixSearch();
        var at = items[selected - 1];
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var path = typed.Select(letter => at = search.Match(letter.ToString(), now, items, at, item => item) ?? at)
            .Select(item => System.Array.IndexOf(items, item) + 1).ToArray();
        path.Should().Equal(reached.Split(' ').Select(int.Parse));
    }

    [Theory]
    [InlineData(false, "cherry")]
    [InlineData(true, null)]
    public void A_space_begins_a_text_in_a_TreeView_alone(bool tree, string? found)
    {
        string[] items = ["apple", "cherry"];
        var search = new KeyboardPrefixSearch(spaceBegins: tree);
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        search.Match(" ", now, items, items[0], item => item).Should().BeNull();
        search.Match("c", now, items, items[0], item => item).Should().Be(found);
    }

    [Fact]
    public void After_a_second_typing_begins_anew()
    {
        string[] items = ["apple", "cherry", "chive", "hazel"];
        var search = new KeyboardPrefixSearch();
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        search.Match("c", now, items, items[0], item => item).Should().Be("cherry");
        search.Match("h", now + System.Diagnostics.Stopwatch.Frequency * 11 / 10, items, items[1], item => item).Should().Be("hazel");
    }

    [AvaloniaTheory]
    [InlineData(Key.Up, 38)]
    [InlineData(Key.Right, 39)]
    public void Icon_view_keeps_the_item_when_an_arrow_has_no_target(Key key, int code)
    {
        // VB6's own list was about 100 pixels wide, its form having no _ExtentX: two icons in a line.
        var log = Run("ListView", false, (window, box) =>
        {
            Send(window, key);
            box.IsFocused.Should().BeTrue();
        }, actions: true, configure: source => source.Replace("Box1.View = 3", "Box1.View = 0: Box1.Width = 1500"));
        log.Should().Equal($"D{code}:0", $"U{code}:0");
    }

    [AvaloniaTheory]
    [InlineData(RawInputModifiers.None, "Next1")]
    [InlineData(RawInputModifiers.Shift, "Previous1")]
    public void SSTab_Tab_delivers_KeyDown_before_focus_moves(RawInputModifiers modifiers, string target)
    {
        var log = Run("SSTab", true, (window, _) =>
        {
            Send(window, Key.Tab, modifiers);
            var focused = window.FocusManager!.GetFocusedElement().Should().BeAssignableTo<Control>().Subject;
            VBProps.GetName(focused).Should().Be(target);
        });
        var shift = modifiers == RawInputModifiers.Shift ? 1 : 0;
        log.Should().Equal($"fD9:{shift}", $"D9:{shift}");
    }

    [AvaloniaFact]
    public void A_ListView_control_array_supplies_Index_before_the_key_arguments()
    {
        var log = Run("ListView", false, (window, _) => Send(window, Key.C, text: "c"), configure: source => source
            .Replace("TabIndex = 1", "Index = 7\n      TabIndex = 1")
            .Replace("Box1.", "Box1(7).")
            .Replace("Box1_KeyDown(", "Box1_KeyDown(Index As Integer, ")
            .Replace("Box1_KeyPress(", "Box1_KeyPress(Index As Integer, ")
            .Replace("Box1_KeyUp(", "Box1_KeyUp(Index As Integer, ")
            .Replace("\"D\" & KeyCode", "\"D\" & Index & \":\" & KeyCode")
            .Replace("\"P\" & KeyAscii", "\"P\" & Index & \":\" & KeyAscii")
            .Replace("\"U\" & KeyCode", "\"U\" & Index & \":\" & KeyCode"));
        log.Should().Equal("D7:67:0", "P7:99", "U7:67:0");
    }

    [AvaloniaFact]
    public void A_WithEvents_variable_receives_the_previewed_control_keys()
    {
        var log = Run("ListView", true, (window, _) => Send(window, Key.C, text: "c"), configure: source =>
            source.Replace("Private Sub Form_Load()", "Private WithEvents Watch As MSComctlLib.ListView\nPrivate Sub Form_Load()\nSet Watch = Box1")
            + "\n" + Handlers("Watch", "w", null));
        log.Should().Equal("fD67:0", "D67:0", "wD67:0", "fP99", "P99", "wP99", "fU67:0", "U67:0", "wU67:0");
    }

    public static IEnumerable<TheoryDataRow<string, string>> Waiting() =>
        from control in Controls.Append("DTPicker") from end in new[] { "KeyUp", "Escape", "Escape to the form" } select new TheoryDataRow<string, string>(control, end);

    // hexide-read's programs. TextBox, ListBox, PictureBox and CommandButton hear the key there too.
    [AvaloniaTheory]
    [MemberData(nameof(Waiting))]
    public void A_KeyDown_that_waits_in_a_loop_with_DoEvents_hears_the_next_key(string control, string end)
    {
        var form = end == "Escape to the form";
        var log = Run(control, form, (window, box) =>
        {
            var sent = false;
            void SendTheNext(string line)
            {
                if (sent || line.Trim() != "waits")
                    return;
                sent = true;
                Dispatcher.UIThread.Post(() =>
                {
                    // The window's own KeyPress and KeyRelease run all that waits first, the loop to its end included.
                    if (end != "KeyUp")
                        Raise(InputElement.KeyDownEvent, Key.Escape);
                    Raise(InputElement.KeyUpEvent, end == "KeyUp" ? Key.Delete : Key.Escape);
                }, DispatcherPriority.Input);
            }

            void Raise(Avalonia.Interactivity.RoutedEvent routed, Key key) =>
                box.RaiseEvent(new KeyEventArgs { RoutedEvent = routed, Key = key, Source = box });

            VBDebugConsole.Output += SendTheNext;
            try
            {
                window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.None, null);
                for (var i = 0; i < 200; i++)
                    Dispatcher.UIThread.RunJobs();
            }
            finally { VBDebugConsole.Output -= SendTheNext; }
        }, configure: source => source
            .Replace("Attribute VB_Name = \"Form1\"", "Attribute VB_Name = \"Form1\"\nPrivate waiting As Boolean")
            .Replace("Debug.Print \"D\" & KeyCode & \":\" & Shift", $"""
                Debug.Print "D" & KeyCode & ":" & Shift
                If KeyCode = 27 And {!form} Then waiting = False
                If KeyCode = 46 Then
                    Dim n As Long
                    waiting = True
                    Debug.Print "waits"
                    Do While waiting And n < 1500
                        DoEvents
                        n = n + 1
                    Loop
                    Debug.Print "goes on, waiting: " & waiting
                End If
                """)
            .Replace("Debug.Print \"fD\" & KeyCode & \":\" & Shift", "Debug.Print \"fD\" & KeyCode & \":\" & Shift\nIf KeyCode = 27 Then waiting = False")
            .Replace("Debug.Print \"U\" & KeyCode & \":\" & Shift", "Debug.Print \"U\" & KeyCode & \":\" & Shift\nwaiting = False"));
        log.Should().Contain("goes on, waiting: False");
        log.IndexOf(end switch { "KeyUp" => "U46:0", "Escape" => "D27:0", _ => "fD27:0" }).Should().BePositive().And.BeLessThan(log.IndexOf("goes on, waiting: False"));
    }

    private static void Send(VBFormRuntime window, Key key, RawInputModifiers modifiers = 0, string? text = null)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, text);
        if (text is not null)
            window.KeyTextInput(text);
        window.KeyRelease(key, key is Key.LeftShift or Key.LeftCtrl ? 0 : modifiers, PhysicalKey.None, text);
        Dispatcher.UIThread.RunJobs();
    }

    private static List<string> Run(string control, bool preview, Action<VBFormRuntime, Control> send,
        bool actions = false, string? change = null, bool otherKeys = false, Func<string, string>? configure = null)
    {
        var library = control switch { "SSTab" => "TabDlg", "MonthView" or "DTPicker" => "MSComCtl2", _ => "MSComctlLib" };
        var source = $"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 4600
               ClientWidth = 6000
               KeyPreview = {(preview ? "-1" : "0")}
               Begin {library}.{control} Box1
                  Left = 120
                  Top = 800
                  Width = 2800
                  Height = 2350
                  TabIndex = 1
               End
               Begin VB.TextBox Previous1
                  Left = 3500
                  Top = 120
                  Width = 1000
                  Height = 300
                  TabIndex = 0
               End
               Begin VB.TextBox Next1
                  Left = 3500
                  Top = 3400
                  Width = 1000
                  Height = 300
                  TabIndex = 2
               End
            End
            Attribute VB_Name = "Form1"

            Private Sub Form_Load()
                {Setup(control)}
            End Sub

            {Handlers("Box1", "", change)}
            {Handlers("Form", "f", change)}
            {(actions ? Actions(control) : "")}
            {(otherKeys ? ReleaseHandler("Next1", "next") + "\n" + ReleaseHandler("Previous1", "previous") : "")}
            """;
        return ComboBoxSelectionTests.Run(configure?.Invoke(source) ?? source, (window, printed) =>
        {
            var box = window.GetLogicalDescendants().OfType<Control>().Single(c => VBProps.GetName(c) == "Box1");
            box.Focus();
            box.IsFocused.Should().BeTrue();
            Dispatcher.UIThread.RunJobs();
            printed.Clear();
            send(window, box);
        }).Select(line => line.Trim()).ToList();
    }

    private static string ReleaseHandler(string name, string prefix) => $"""
        Private Sub {name}_KeyUp(KeyCode As Integer, Shift As Integer)
            Debug.Print "{prefix}U" & KeyCode & ":" & Shift
        End Sub
        """;

    private static string Setup(string control) => control switch
    {
        "ListView" => """
            Box1.View = 3
            Box1.ColumnHeaders.Add , , "Name"
            Box1.ListItems.Add , , "apple"
            Box1.ListItems.Add , , "banana"
            Box1.ListItems.Add , , "cherry"
            Box1.ListItems.Add , , "coconut"
            Box1.ListItems.Add , , "date"
            Set Box1.SelectedItem = Box1.ListItems(2)
            """,
        "TreeView" => """
            Box1.Nodes.Add , , "a", "apple"
            Box1.Nodes.Add , , "b", "banana"
            Box1.Nodes.Add "b", 4, "be", "berry"
            Box1.Nodes.Add , , "c", "cherry"
            Box1.Nodes.Add , , "d", "date"
            Box1.Nodes.Add , , "co", "coat"
            Set Box1.SelectedItem = Box1.Nodes("b")
            """,
        "TabStrip" => """
            Box1.Tabs.Add , , "Second"
            Box1.Tabs.Add , , "Third"
            """,
        "MonthView" => "Box1.Value = #6/15/2001#",
        _ => "",
    };

    private static string Handlers(string owner, string prefix, string? change)
    {
        string Edit(string kind, string argument) => change?.Split(' ') is [var target, var ev, var value]
            && target == owner && ev == kind
                ? value == "yield"
                    ? "Debug.Print \"start:\" & Box1.SelectedItem.Text\nDoEvents\nDebug.Print \"end:\" & Box1.SelectedItem.Text"
                    : $"{argument} = {value}"
                : "";
        return $"""
            Private Sub {owner}_KeyDown(KeyCode As Integer, Shift As Integer)
                Debug.Print "{prefix}D" & KeyCode & ":" & Shift
                {Edit("D", "KeyCode")}
            End Sub
            Private Sub {owner}_KeyPress(KeyAscii As Integer)
                Debug.Print "{prefix}P" & KeyAscii
                {Edit("P", "KeyAscii")}
            End Sub
            Private Sub {owner}_KeyUp(KeyCode As Integer, Shift As Integer)
                Debug.Print "{prefix}U" & KeyCode & ":" & Shift
            End Sub
            """;
    }

    private static string Actions(string control) => control switch
    {
        "ListView" => """
            Private Sub Box1_ItemClick(ByVal Item As MSComctlLib.ListItem)
                Debug.Print "ItemClick:" & Item.Text
            End Sub
            Private Sub Box1_ItemCheck(ByVal Item As MSComctlLib.ListItem)
                Debug.Print "ItemCheck:" & Item.Text
            End Sub
            """,
        "TreeView" => """
            Private Sub Box1_NodeClick(ByVal Node As MSComctlLib.Node)
                Debug.Print "NodeClick:" & Node.Text
            End Sub
            Private Sub Box1_Expand(ByVal Node As MSComctlLib.Node)
                Debug.Print "Expand"
            End Sub
            """,
        "TabStrip" => """
            Private Sub Box1_BeforeClick(Cancel As Integer)
                Debug.Print "BeforeClick"
            End Sub
            Private Sub Box1_Click()
                Debug.Print "Click"
            End Sub
            """,
        "Slider" => """
            Private Sub Box1_Scroll()
                Debug.Print "Scroll"
            End Sub
            Private Sub Box1_Change()
                Debug.Print "Change"
            End Sub
            """,
        "SSTab" => """
            Private Sub Box1_Click(PreviousTab As Integer)
                Debug.Print "Click"
            End Sub
            """,
        "MonthView" => """
            Private Sub Box1_SelChange(ByVal StartDate As Date, ByVal EndDate As Date, Cancel As Integer)
                Debug.Print "SelChange:" & Month(StartDate) & "-" & Day(StartDate)
            End Sub
            """,
        _ => "",
    };
}
