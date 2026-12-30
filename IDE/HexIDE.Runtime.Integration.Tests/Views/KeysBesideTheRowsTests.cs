using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Debugging;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>What VB6's logged keys (<see cref="KeysInControlsTests"/>) have no row for: how a button looks after a key, where the focus is, and rarer keys.</summary>
public class KeysBesideTheRowsTests
{
    private static OptionTabStopTests.Run Program(string controls, string code, IDebugGate? gate = null) => OptionTabStopTests.Start($"""
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight = 4500
           ClientWidth = 6000
           {controls}
        End
        Attribute VB_Name = "Form1"
        {code}
        """, gate);

    private static string Box(string type, string name, int tab, string more = "") =>
        $"Begin VB.{type} {name}\nHeight = {(type == "ListBox" ? 1400 : 375)}\nLeft = {100 + 1900 * (tab % 3)}\nTabIndex = {tab}\nTop = {100 + 1600 * (tab / 3)}\nWidth = 1800\n{more}\nEnd";

    private static T Named<T>(OptionTabStopTests.Run run, string name) where T : Control =>
        run.Window.GetVisualDescendants().OfType<T>().Single(control => VBProps.GetName(control) == name);

    private static string Focused(OptionTabStopTests.Run run) => ((Control)run.Window.FocusManager!.GetFocusedElement()!).GetSelfAndVisualAncestors().OfType<Control>()
        .Select(VBProps.GetName).First(name => !string.IsNullOrEmpty(name))!;

    private static void Press(OptionTabStopTests.Run run, Key key, RawInputModifiers modifiers = RawInputModifiers.None, bool release = true)
    {
        run.Window.KeyPress(key, modifiers, PhysicalKey.None, null);
        if (release)
            run.Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        OptionTabStopTests.Pump();
    }

    // The button went on looking pressed until it lost the focus. A slow handler has let the press through by the time it answers.
    [AvaloniaTheory]
    [InlineData("CommandButton", "KeyCode = 0")]
    [InlineData("CheckBox", "KeyCode = 0")]
    [InlineData("OptionButton", "KeyCode = 0")]
    [InlineData("CommandButton", "Dim t: t = Timer: Do While Timer < t + 0.1: Loop: KeyCode = 0")]
    public void A_Space_that_KeyDown_stops_leaves_the_button_as_it_was(string type, string code)
    {
        using var run = Program(Box(type, "B1", 0), $"Private Sub B1_KeyDown(KeyCode As Integer, Shift As Integer)\n{code}\nEnd Sub\nPrivate Sub B1_Click()\nDebug.Print \"Click\"\nEnd Sub\n");
        var button = Named<Button>(run, "B1");
        button.Focus();
        run.Printed.Clear();

        Press(run, Key.Space);

        button.IsPressed.Should().BeFalse();
        run.Printed.Should().BeEmpty();
        button.ClickMode.Should().Be(ClickMode.Release);
        run.Errors.Should().BeEmpty();
    }

    // Its Click gives the focus away. The list closes then, as in VB6 (measured, #9096), and the combo box doesn't take the focus back as it does.
    [AvaloniaTheory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void A_list_whose_Click_gives_the_focus_away_closes_and_lets_it_go(int style, bool byMouse)
    {
        using var run = Program(Box("ComboBox", "C1", 0, $"Style = {style}") + "\n" + Box("TextBox", "T1", 1) + "\n" + Box("TextBox", "T2", 2),
            "Private Sub Form_Load()\nC1.AddItem \"a\"\nC1.AddItem \"b\"\nMe.Show\nC1.SetFocus\nEnd Sub\nPrivate Sub C1_Click()\nDebug.Print \"Click \" & C1.Text\nT1.SetFocus\nEnd Sub\n"
            + "Private Sub C1_GotFocus()\nDebug.Print \"C1.Got\"\nEnd Sub\nPrivate Sub C1_LostFocus()\nDebug.Print \"C1.Lost\"\nEnd Sub\n"
            + "Private Sub T1_GotFocus()\nDebug.Print \"T1.Got\"\nEnd Sub\nPrivate Sub T1_LostFocus()\nDebug.Print \"T1.Lost\"\nEnd Sub\n");
        var combo = Named<VBComboBox>(run, "C1");
        run.Printed.Clear();
        Press(run, Key.F4);
        combo.IsDropDownOpen.Should().BeTrue();

        if (byMouse)
        {
            var item = combo.ContainerFromIndex(0)!;
            var root = TopLevel.GetTopLevel(item)!;
            var at = item.TranslatePoint(new Point(5, 5), root)!.Value;
            root.MouseDown(at, MouseButton.Left);
            root.MouseUp(at, MouseButton.Left);
            OptionTabStopTests.Pump();
        }
        else
            Press(run, Key.Down);

        combo.IsDropDownOpen.Should().BeFalse();
        Focused(run).Should().Be("T1");
        run.Printed.Should().Equal("Click a", "C1.Lost", "T1.Got");
        Press(run, Key.Tab);
        Focused(run).Should().Be("T2");
        run.Printed.Should().Equal("Click a", "C1.Lost", "T1.Got", "T1.Lost");
        run.Errors.Should().BeEmpty();
    }

    // The key's own work waits for a handler that gives the thread back in the middle, as nearly every one does under F5.
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_check_boxs_KeyUp_reads_the_Value_from_before_the_Click(int slice)
    {
        string Reads(string name, string arguments) => $"Private Sub K1_{name}({arguments})@If n Then Debug.Print ''{name} '' & K1.Value@End Sub@";
        using var run = OptionTabStopTests.Start(("VERSION 5.00@Begin VB.Form Form1@ClientHeight = 3000@ClientWidth = 6000@" + Box("CheckBox", "K1", 0, "Value = 1") + "@End@Attribute VB_Name = ''Form1''@Private n As Boolean@"
            + Reads("KeyDown", "KeyCode As Integer, Shift As Integer") + Reads("KeyPress", "KeyAscii As Integer") + Reads("KeyUp", "KeyCode As Integer, Shift As Integer") + Reads("Click", "")
            + "Public Sub Go()@n = True@End Sub@").Replace("''", "\"").Replace('@', '\n'), new HexIDE.Runtime.Debugging.DebugController { TimeSliceMs = slice });
        run.Call("Go");
        Named<VBCheckBox>(run, "K1").Focus();
        OptionTabStopTests.Pump();

        run.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        run.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("KeyDown 1", "KeyPress 1", "KeyUp 1", "Click 0");
    }

    // In a RichTextBox KeyCode has a say in a letter too, and in Enter, Esc and Tab (measured, #9047). None of them can know what it will be while the handler
    // still runs, as nearly every one does for a moment under F5.
    [AvaloniaTheory]
    [InlineData(0, Key.D1, "0", "[]")]
    [InlineData(-1, Key.D1, "0", "[]")]
    [InlineData(0, Key.D1, "KeyCode", "[1]")]
    [InlineData(-1, Key.D1, "KeyCode", "[1]")]
    [InlineData(0, Key.D1, "50", "[2]")]
    [InlineData(-1, Key.D1, "50", "[2]")]
    [InlineData(0, Key.Tab, "0", "[]")]
    [InlineData(-1, Key.Tab, "0", "[]")]
    [InlineData(0, Key.Tab, "KeyCode", "K2.GotFocus []")]
    [InlineData(-1, Key.Tab, "KeyCode", "K2.GotFocus []")]
    public void A_RichTextBoxs_KeyDown_stops_a_key_however_long_it_takes(int slice, Key key, string code, string expected)
    {
        using var run = OptionTabStopTests.Start(("VERSION 5.00@Begin VB.Form Form1@ClientHeight = 3000@ClientWidth = 6000@Begin RichTextLib.RichTextBox K1@Height = 900@Left = 100@TabIndex = 0@Top = 100@Width = 1800@End@"
            + Box("TextBox", "K2", 1) + "@End@Attribute VB_Name = ''Form1''@Private Sub K1_KeyDown(KeyCode As Integer, Shift As Integer)@Dim i As Integer@For i = 1 To 3: DoEvents: Next@KeyCode = " + code + "@End Sub@"
            + "Private Sub K2_GotFocus()@Debug.Print ''K2.GotFocus ''; @End Sub@Public Sub Fin()@Debug.Print ''['' & K1.Text & '']''@End Sub@").Replace("''", "\"").Replace('@', '\n'), new HexIDE.Runtime.Debugging.DebugController { TimeSliceMs = slice });
        Named<VBRichTextBox>(run, "K1").Focus();
        OptionTabStopTests.Pump();

        run.Window.KeyPress(key, RawInputModifiers.None, key == Key.Tab ? PhysicalKey.Tab : PhysicalKey.Digit1, key == Key.Tab ? null : "1");
        if (key != Key.Tab)
            run.Window.KeyTextInput("1");
        OptionTabStopTests.Pump();
        run.Window.KeyRelease(key, RawInputModifiers.None, key == Key.Tab ? PhysicalKey.Tab : PhysicalKey.Digit1, null);
        OptionTabStopTests.Pump();
        run.Call("Fin");

        run.Errors.Should().BeEmpty();
        string.Concat(run.Printed).Trim().Should().Be(expected);
    }

    // On a Mac Option goes with a key for a whole word, as Ctrl does elsewhere. It has Ctrl's KeyPress then, and isn't VB6's Alt, which takes back what was typed.
    [AvaloniaTheory]
    [InlineData("TextBox", "", Key.Back, "one ", "P127")]
    [InlineData("TextBox", "MultiLine = -1", Key.Back, "one ", "P127")]
    [InlineData("ComboBox", "", Key.Back, "one ", "P127")]
    [InlineData("TextBox", "", Key.Delete, "two", "")]
    public void Option_with_Backspace_or_Delete_takes_a_word_on_a_Mac(string type, string more, Key key, string left, string presses)
    {
        var keys = Application.Current!.PlatformSettings!.HotkeyConfiguration;
        var before = keys.WholeWordTextActionModifiers;
        using var run = Program(Box(type, "T1", 0, more), "Private Sub Form_Load()\nMe.Show\nT1.SetFocus\nT1.Text = \"one two\"\n" + (key == Key.Back ? "T1.SelStart = 7\n" : "")
            + "End Sub\nPrivate Sub T1_KeyPress(KeyAscii As Integer)\nDebug.Print \"P\" & KeyAscii\nEnd Sub\nPublic Sub Fin()\nDebug.Print T1.Text\nEnd Sub\n");
        keys.WholeWordTextActionModifiers = KeyModifiers.Alt;
        try
        {
            Press(run, key, RawInputModifiers.Alt);
        }
        finally
        {
            keys.WholeWordTextActionModifiers = before;
        }
        run.Call("Fin");

        run.Printed.Should().Equal(presses.Length > 0 ? [presses, left] : [left]);
        run.Errors.Should().BeEmpty();
    }

    // The wheel over a combo box raises a KeyDown and no KeyUp. A text without a key after it, as an input method's or a dictation's, went into that combo box.
    [AvaloniaFact]
    public void A_text_after_the_wheel_over_a_combo_box_goes_to_the_focus()
    {
        using var run = Program(Box("TextBox", "T1", 0) + "\n" + Box("ComboBox", "C1", 1), "Private Sub Form_Load()\nC1.AddItem \"a\"\nC1.AddItem \"b\"\nMe.Show\nT1.SetFocus\nEnd Sub\n"
            + "Private Sub C1_Click()\nDebug.Print C1.Text\nEnd Sub\nPublic Sub Fin()\nDebug.Print T1.Text & \"/\" & C1.Text\nEnd Sub\n");
        var combo = Named<VBComboBox>(run, "C1");
        run.Window.MouseWheel(combo.TranslatePoint(new Point(20, 10), run.Window)!.Value, new Vector(0, -1));
        OptionTabStopTests.Pump();

        run.Window.KeyTextInput("x");
        OptionTabStopTests.Pump();
        run.Call("Fin");

        run.Printed.Should().Equal("a", "x/a");
    }

    // With a RichTextBox the focus events come right behind the KeyDown that gives the focus away, and then the letter, which is its own still (measured, #9058). Its
    // own LostFocus isn't raised yet (#8035).
    [AvaloniaTheory]
    [InlineData("RichTextLib.RichTextBox", "T1.SetFocus", "R.KeyDown T1.GotFocus R.KeyPress [x][]")]
    [InlineData("VB.TextBox", "T1.SetFocus", "R.KeyDown R.KeyPress R.LostFocus T1.GotFocus [x][]")]
    public void A_letter_whose_KeyDown_gives_the_focus_away(string type, string does, string expected)
    {
        using var run = Program(Box("TextBox", "T1", 0) + "\n" + Box("TextBox", "R", 1).Replace("VB.TextBox", type), "Private Sub Form_Load()\nMe.Show\nR.SetFocus\nEnd Sub\n"
            + $"Private Sub R_KeyDown(KeyCode As Integer, Shift As Integer)\nDebug.Print \"R.KeyDown\"\n{does}\nEnd Sub\nPrivate Sub R_KeyPress(KeyAscii As Integer)\nDebug.Print \"R.KeyPress\"\nEnd Sub\n"
            + "Private Sub R_LostFocus()\nDebug.Print \"R.LostFocus\"\nEnd Sub\nPrivate Sub T1_GotFocus()\nDebug.Print \"T1.GotFocus\"\nEnd Sub\nPublic Sub Fin()\nDebug.Print \"[\" & R.Text & \"][\" & T1.Text & \"]\"\nEnd Sub\n");
        run.Printed.Clear();

        var at = (InputElement)run.Window.FocusManager!.GetFocusedElement()!;
        at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.X, Source = at });
        at = (InputElement)run.Window.FocusManager!.GetFocusedElement()!;
        at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "x", Source = at });
        OptionTabStopTests.Pump();
        run.Call("Fin");

        run.Errors.Should().BeEmpty();
        string.Join(" ", run.Printed).Should().Be(expected);
    }

    // Shift+Tab only closed the list: a second one was needed to get out.
    [AvaloniaTheory]
    [InlineData(0, false, "T2")]
    [InlineData(0, true, "T1")]
    [InlineData(2, false, "T2")]
    [InlineData(2, true, "T1")]
    public void Tab_leaves_a_combo_box_whose_list_is_open(int style, bool back, string next)
    {
        using var run = Program(Box("TextBox", "T1", 0) + "\n" + Box("ComboBox", "C1", 1, $"Style = {style}") + "\n" + Box("TextBox", "T2", 2),
            "Private Sub Form_Load()\nC1.AddItem \"a\"\nC1.AddItem \"b\"\nMe.Show\nC1.SetFocus\nEnd Sub\n");
        var combo = Named<VBComboBox>(run, "C1");
        Press(run, Key.F4);
        combo.IsDropDownOpen.Should().BeTrue();

        Press(run, Key.Tab, back ? RawInputModifiers.Shift : RawInputModifiers.None);

        combo.IsDropDownOpen.Should().BeFalse();
        Focused(run).Should().Be(next);
    }

    // The words behind the stars don't show (measured).
    [AvaloniaTheory]
    [InlineData(5, Key.Right, false, 24, 0)]
    [InlineData(5, Key.Left, false, 0, 0)]
    [InlineData(5, Key.Right, true, 5, 19)]
    [InlineData(5, Key.Left, true, 0, 5)]
    public void Ctrl_and_an_arrow_go_to_the_end_in_a_password_box(int from, Key arrow, bool shift, int start, int length)
    {
        using var run = Program(Box("TextBox", "T1", 0, "PasswordChar = \"*\"\nText = \"my secret-one two  three\""),
            $"Private Sub Form_Load()\nMe.Show\nT1.SetFocus\nT1.SelStart = {from}\nEnd Sub\nPublic Sub Fin()\nDebug.Print T1.SelStart & \" \" & T1.SelLength\nEnd Sub\n");
        run.Printed.Clear();

        Press(run, arrow, RawInputModifiers.Control | (shift ? RawInputModifiers.Shift : 0));
        run.Call("Fin");

        run.Printed.Should().Equal($"{start} {length}");
    }

    // Ten items, six in a column. By columns with every MultiSelect, and where there's no item beside nothing moves (measured).
    [AvaloniaTheory]
    [InlineData(0, 1, Key.Right, "Click 7")]
    [InlineData(0, 7, Key.Left, "Click 1")]
    [InlineData(0, 7, Key.Right, "")]
    [InlineData(0, 5, Key.Right, "")]
    [InlineData(0, 1, Key.Left, "")]
    [InlineData(1, 1, Key.Right, "Click 7")]
    [InlineData(1, 7, Key.Right, "Click 7")]
    [InlineData(2, 7, Key.Left, "Click 1")]
    [InlineData(2, 1, Key.Left, "Click 1")]
    [InlineData(0, 1, Key.PageDown, "Click 9")]
    [InlineData(1, 1, Key.PageDown, "Click 9")]
    [InlineData(2, 9, Key.PageUp, "Click 0")]
    public void A_key_goes_by_columns_in_a_list_that_has_them(int multiSelect, int from, Key arrow, string expected)
    {
        using var run = Program(Box("ListBox", "L1", 0, $"Columns = 3\nMultiSelect = {multiSelect}"),
            $"Private Sub Form_Load()\nDim i\nFor i = 0 To 9\nL1.AddItem i\nNext\nMe.Show\nL1.ListIndex = {from}\nL1.SetFocus\nEnd Sub\nPrivate Sub L1_Click()\nDebug.Print \"Click \" & L1.ListIndex\nEnd Sub\n");
        var list = Named<VBListBox>(run, "L1");
        list.Height = 6 * list.ContainerFromIndex(0)!.Bounds.Height + 4;
        run.Window.UpdateLayout();
        run.Printed.Clear();

        Press(run, arrow);

        string.Join(" ", run.Printed).Should().Be(expected);
        list.ListIndex.Should().Be(expected.Length > 0 ? int.Parse(expected[^1..]) : from);
    }

    // Copying overtook the typing before it, which was waiting for the handler.
    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("ComboBox")]
    public void Cut_comes_after_what_was_pressed_before_it(string type)
    {
        using var run = Program(Box(type, "B1", 0, "Text = \"abc\""), """
            Private Sub Form_Load()
            Me.Show
            B1.SetFocus
            B1.SelStart = 3
            End Sub
            Public Sub Code()
            Dim i, n
            For i = 1 To 200
            n = n + 1
            Next
            Debug.Print "over " & B1.Text
            End Sub
            """, new DebugController { TimeSliceMs = -1 });
        run.Printed.Clear();

        // It gives the thread back at its first statement, and the keys come then.
        ((VBFormRuntime)run.Window).ExecuteSub("Code");
        foreach (var (key, modifiers) in new[] { (Key.Home, KeyModifiers.Shift), (Key.X, KeyModifiers.Control) })
        {
            var at = (InputElement)run.Window.FocusManager!.GetFocusedElement()!;
            at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers, Source = at });
        }
        run.Printed.Should().BeEmpty("the premise: it's still running");
        OptionTabStopTests.Pump();

        run.Printed.Should().Equal("over abc");
        Named<Control>(run, "B1").Should().Match<Control>(box => (box is TextBox ? ((TextBox)box).Text : ((ComboBox)box).Text) == "");
        run.Errors.Should().BeEmpty();
    }

    // With two of Shift, Ctrl and Alt a letter raises the KeyPress it does with Ctrl alone or none at all, and Backspace and Enter none (#9082).
    [AvaloniaTheory]
    [InlineData(Key.S, RawInputModifiers.Control | RawInputModifiers.Shift, "D83,3 P19 U83,3")]
    [InlineData(Key.A, RawInputModifiers.Control | RawInputModifiers.Shift, "D65,3 P1 U65,3")]
    [InlineData(Key.D6, RawInputModifiers.Control | RawInputModifiers.Shift, "D54,3 P30 U54,3")]
    [InlineData(Key.OemMinus, RawInputModifiers.Control | RawInputModifiers.Shift, "D189,3 P31 U189,3")]
    [InlineData(Key.S, RawInputModifiers.Control | RawInputModifiers.Alt, "D83,6 U83,6")]
    [InlineData(Key.S, RawInputModifiers.Alt | RawInputModifiers.Shift, "D83,5 U83,5")]
    [InlineData(Key.F5, RawInputModifiers.Control | RawInputModifiers.Shift | RawInputModifiers.Alt, "D116,7 U116,7")]
    [InlineData(Key.Down, RawInputModifiers.Control | RawInputModifiers.Shift, "D40,3 U40,3")]
    [InlineData(Key.Back, RawInputModifiers.Control | RawInputModifiers.Shift, "D8,3 U8,3")]
    [InlineData(Key.Delete, RawInputModifiers.Alt, "D46,4 U46,4")]
    [InlineData(Key.Enter, RawInputModifiers.Control | RawInputModifiers.Shift, "D13,3 U13,3")]
    [InlineData(Key.Enter, RawInputModifiers.Alt, "D13,4 U13,4")]
    public void A_TextBox_hears_a_key_with_two_modifiers(Key key, RawInputModifiers modifiers, string expected)
    {
        using var run = Program(Box("TextBox", "T1", 0, "Text = \"abc\""), Heard("T1", "T1.SelStart = 1"));
        run.Printed.Clear();

        Press(run, key, modifiers);

        string.Join(" ", run.Printed).Should().Be(expected);
        Named<TextBox>(run, "T1").Text.Should().Be("abc");
    }

    // Ctrl+Shift+Backspace has no KeyPress in any control, and Alt+Backspace takes back what was typed (measured).
    [AvaloniaTheory]
    [InlineData("TextBox", "", "abcx", "abc")]
    [InlineData("TextBox", "MultiLine = -1", "abcx", "abcx")]
    [InlineData("ComboBox", "Style = 0", "abcx", "abc")]
    public void Backspace_with_Ctrl_and_Shift_does_nothing_and_with_Alt_it_is_Undo(string type, string more, string typed, string undone)
    {
        using var run = Program(Box(type, "T1", 0, more + "\nText = \"abc\""), Heard("T1", "T1.SelStart = 3") + "Public Sub Fin()\nDebug.Print T1.Text\nEnd Sub\n");
        run.Window.KeyTextInput("x");
        OptionTabStopTests.Pump();
        run.Printed.Clear();

        Press(run, Key.Back, RawInputModifiers.Control | RawInputModifiers.Shift);
        run.Call("Fin");
        Press(run, Key.Back, RawInputModifiers.Alt);
        run.Call("Fin");

        run.Printed.Should().Equal("D8,3", "U8,3", typed, "D8,4", "U8,4", undone);
    }

    // Backspace went into Avalonia's own search there, and nothing begins with that.
    [AvaloniaFact]
    public void Backspace_in_a_FileListBox_doesnt_spoil_the_letter_after_it()
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("hexide-keys").FullName;
        try
        {
            foreach (var file in new[] { "alpha.txt", "readme.txt" })
                System.IO.File.WriteAllText(System.IO.Path.Join(folder, file), "");
            using var run = Program(Box("FileListBox", "F1", 0), $"Private Sub Form_Load()\nF1.Path = \"{folder}\"\nMe.Show\nF1.SetFocus\nEnd Sub\nPublic Sub Fin()\nDebug.Print F1.FileName\nEnd Sub\n");
            run.Printed.Clear();

            Press(run, Key.Back);
            run.Window.KeyTextInput("r");
            OptionTabStopTests.Pump();
            run.Call("Fin");

            run.Printed.Should().Equal("readme.txt");
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    // Once the list has opened with none chosen, a letter looks from its start (measured). Before, it looks on from the first item.
    [AvaloniaTheory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void A_letter_looks_from_the_start_once_a_Dropdown_List_has_opened(bool opened, int expected)
    {
        using var run = Program(Box("ComboBox", "C1", 0, "Style = 2"),
            "Private Sub Form_Load()\nC1.AddItem \"apple\"\nC1.AddItem \"banana\"\nC1.AddItem \"avocado\"\nMe.Show\nC1.SetFocus\nEnd Sub\n");
        if (opened)
        {
            Press(run, Key.F4);
            Press(run, Key.Enter);
        }

        run.Window.KeyTextInput("a");
        OptionTabStopTests.Pump();

        Named<VBComboBox>(run, "C1").ListIndex.Should().Be(expected);
    }

    // Windows sends a character for it as well, which made it two of them (measured with real keys, #9045). A TextBox handles the key, and then none comes.
    [AvaloniaTheory]
    [InlineData("ListBox", "")]
    [InlineData("ComboBox", "Style = 2")]
    [InlineData("ComboBox", "Style = 0")]
    [InlineData("CommandButton", "")]
    [InlineData("CheckBox", "")]
    public void Ctrl_with_Backspace_raises_one_KeyPress(string type, string more)
    {
        using var run = Program(Box(type, "C1", 0, more), Heard("C1", ""));
        run.Printed.Clear();

        run.Window.KeyPress(Key.Back, RawInputModifiers.Control, PhysicalKey.None, null);
        run.Window.KeyTextInput("\x7f");
        run.Window.KeyRelease(Key.Back, RawInputModifiers.Control, PhysicalKey.None, null);
        OptionTabStopTests.Pump();

        run.Printed.Should().Equal("D8,2", "P127", "U8,2");
    }

    // The list opened on the release, though the focus had gone back meanwhile, and swallowed the next click (random programs beside VB6).
    [AvaloniaTheory]
    [InlineData("T1.SetFocus", "T1")]
    [InlineData("T2.SetFocus", "T2")]
    public void A_combo_box_that_has_lost_the_focus_again_opens_no_list(string inLostFocus, string left)
    {
        using var run = Program(string.Join('\n', Box("TextBox", "T1", 0), Box("ComboBox", "C1", 1, "Style = 2"), Box("TextBox", "T2", 2)),
            $"Private n As Integer\nPrivate Sub T1_LostFocus()\nn = n + 1: If n = 1 Then {inLostFocus}\nEnd Sub\nPrivate Sub Form_Load()\nC1.AddItem \"apple\"\nMe.Show\nT1.SetFocus\nEnd Sub\n");
        var combo = Named<VBComboBox>(run, "C1");
        void Click(Control control)
        {
            var at = control.TranslatePoint(new Avalonia.Point(12, 10), run.Window)!.Value;
            run.Window.MouseDown(at, MouseButton.Left);
            OptionTabStopTests.Pump();
            run.Window.MouseUp(at, MouseButton.Left);
            OptionTabStopTests.Pump();
        }

        Click(combo);
        combo.IsDropDownOpen.Should().BeFalse();
        Named<VBTextBox>(run, left).IsKeyboardFocusWithin.Should().BeTrue();

        Click(combo);
        combo.IsDropDownOpen.Should().BeTrue();
    }

    private static string Heard(string name, string load) => $"""
        Private Sub {name}_KeyDown(KeyCode As Integer, Shift As Integer)
        Debug.Print "D" & KeyCode & "," & Shift
        End Sub
        Private Sub {name}_KeyPress(KeyAscii As Integer)
        Debug.Print "P" & KeyAscii
        End Sub
        Private Sub {name}_KeyUp(KeyCode As Integer, Shift As Integer)
        Debug.Print "U" & KeyCode & "," & Shift
        End Sub
        Private Sub Form_Load()
        Me.Show
        {name}.SetFocus
        {load}
        End Sub

        """;
}
