using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.IDE;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Dialogs;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// Keys that come while a handler of the program's is still at work, and a key with two letters (#9058, #9108). What's expected is what VB6 logged for the same
/// programs and real keys (docs/vb6-fidelity-oracle/key-events-keydown-keypress-and-keyup.md, sw92).
/// </summary>
public class KeysBehindAHandlerTests
{
    private const string Arguments = "KeyCode As Integer, Shift As Integer";
    // What a program with a loop of its own does.
    private const string Loop = "Public Sub Turn()\nDo Until over\nDoEvents\nLoop\nEnd Sub\n";

    private static OptionTabStopTests.Run Program(string first, string code, bool preview = false) => OptionTabStopTests.Start($"""
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight = 3000
           ClientWidth = 6000
           KeyPreview = {(preview ? -1 : 0)}
           Begin VB.{first} K1
              Height = 375
              Left = 120
              TabIndex = 0
              Top = 120
              Width = 2000
           End
           Begin VB.TextBox T2
              Height = 375
              Left = 3000
              TabIndex = 1
              Top = 120
              Width = 2000
           End
        End
        Attribute VB_Name = "Form1"
        Private over As Boolean
        Public Sub Finish(): over = True: End Sub
        {code}
        """);

    private static string Logs(string control, bool typed) => $"""
        Private Sub {control}_KeyPress(KeyAscii As Integer): Debug.Print "{control}.P" & KeyAscii: End Sub
        Private Sub {control}_KeyUp({Arguments}): Debug.Print "{control}.U" & KeyCode: End Sub
        Private Sub {control}_GotFocus(): Debug.Print "{control}.Got": End Sub
        Private Sub {control}_LostFocus(): Debug.Print "{control}.Lost": End Sub
        {(typed ? $"Private Sub {control}_Change(): Debug.Print \"{control} \" & {control}.Text: End Sub" : $"Private Sub {control}_Click(): Debug.Print \"{control}.Click\": End Sub")}

        """;

    // Ends the program's loop, also where a test has failed: the run couldn't be put away while it goes round.
    private sealed class Ending(OptionTabStopTests.Run run) : IDisposable
    {
        public void Dispose() => Call(run, "Finish");
    }

    private static InputElement Focused(OptionTabStopTests.Run run)
    {
        var window = run.Window.OwnedWindows.LastOrDefault(owned => owned.Content is MessageBox) ?? run.Window;
        return window.FocusManager?.GetFocusedElement() as InputElement ?? window;
    }

    // A few turns of the message loop. One that runs till nothing waits any more never ends while the program goes round with DoEvents.
    private static void Pass()
    {
        for (var i = 0; i < 12; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.UIThread.Post(() => frame.Continue = false, DispatcherPriority.Background);
            Dispatcher.UIThread.PushFrame(frame);
        }
    }

    private static void Call(OptionTabStopTests.Run run, string sub)
    {
        ((VBFormRuntime)run.Window).ExecuteSub(sub);
        Pass();
    }

    private static void Raise(OptionTabStopTests.Run run, RoutedEvent routed, Key key)
    {
        var at = Focused(run);
        at.RaiseEvent(new KeyEventArgs { RoutedEvent = routed, Key = key, Source = at });
    }

    private static void Type(OptionTabStopTests.Run run, string text)
    {
        var at = Focused(run);
        at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text, Source = at });
    }

    // US-International: the accent and then X are ' and x, which Windows sends one behind the other.
    [AvaloniaTheory]
    [InlineData("TextBox", "K1_KeyDown", "If KeyCode = 88 Then T2.SetFocus", false, "K1.P39 K1 ' K1.P120 K1 'x K1.Lost T2.Got T2.U88")]
    [InlineData("ComboBox", "K1_KeyDown", "If KeyCode = 88 Then T2.SetFocus", false, "K1.P39 K1 ' K1.P120 K1 'x K1.Lost T2.Got T2.U88")]
    [InlineData("TextBox", "Form_KeyDown", "If KeyCode = 88 Then T2.SetFocus", true, "K1.P39 K1 ' K1.P120 K1 'x K1.Lost T2.Got T2.U88")]
    [InlineData("TextBox", "K1_KeyDown", "If KeyCode = 88 Then KeyCode = 0", false, "K1.P39 K1 ' K1.P120 K1 'x K1.U88")]
    [InlineData("TextBox", "K1_KeyDown", "If KeyCode = 88 Then MsgBox \"here\"", false, "K1.P39 K1 ' K1.P120 K1 'x")]
    [InlineData("TextBox", "K1_KeyDown", "", false, "K1.P39 K1 ' K1.P120 K1 'x K1.U88")]
    public void Both_letters_of_a_key_go_where_it_was_pressed(string type, string handler, string does, bool preview, string logged)
    {
        using var run = Program(type, $"Private Sub {handler}({Arguments}): {does}: End Sub\n" + Logs("K1", true) + Logs("T2", true), preview);
        run.Printed.Clear();
        try
        {
            Raise(run, InputElement.KeyDownEvent, Key.X);
            DroppedLetters.AnotherFollows = true;
            Type(run, "'");
            DroppedLetters.AnotherFollows = false;
            Type(run, "x");
            Pass();
            if (run.Window.OwnedWindows.LastOrDefault(owned => owned.Content is MessageBox) is { } box)
            {
                run.Printed.Should().BeEmpty("the letters wait for the handler");
                ((Control)box.Content!).GetVisualDescendants().OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pass();
            }
            else
            {
                Raise(run, InputElement.KeyUpEvent, Key.X);
                Pass();
            }
        }
        finally
        {
            DroppedLetters.AnotherFollows = false;
        }

        run.Errors.Should().BeEmpty();
        string.Join(" ", run.Printed).Should().Be(logged);
    }

    // The next text has no key of its own, as an input method's, and is for whatever has the focus.
    [AvaloniaFact]
    public void What_comes_after_a_keys_last_letter_stays_where_it_is()
    {
        using var run = Program("TextBox", $"Private Sub K1_KeyDown({Arguments}): T2.SetFocus: End Sub\n" + Logs("K1", true) + Logs("T2", true));
        run.Printed.Clear();
        Raise(run, InputElement.KeyDownEvent, Key.X);
        Type(run, "x");
        Type(run, "y");
        Pass();
        string.Join(" ", run.Printed).Should().Be("K1.P120 K1 x K1.Lost T2.Got T2.P121 T2 y");
    }

    // Space goes up while its KeyDown calls DoEvents: VB6 gives no Click then, whatever KeyDown makes of KeyCode.
    [AvaloniaTheory]
    [InlineData("CommandButton", "")]
    [InlineData("CheckBox", "")]
    [InlineData("OptionButton", "")]
    [InlineData("CommandButton", "KeyCode = 0")]
    [InlineData("CheckBox", "KeyCode = 0")]
    [InlineData("OptionButton", "KeyCode = 0")]
    public void A_Space_that_goes_up_inside_its_own_KeyDown_clicks_nothing(string type, string after)
    {
        using var run = Program(type, $"Private Sub K1_KeyDown({Arguments})\nDo Until over\nDoEvents\nLoop\n{after}\nDebug.Print \"through\"\nEnd Sub\n" + Logs("K1", false));
        using var ending = new Ending(run);
        Unchoose(run);

        Raise(run, InputElement.KeyDownEvent, Key.Space);
        Pass();
        Raise(run, InputElement.KeyUpEvent, Key.Space);
        Pass();
        Call(run, "Finish");

        string.Join(" ", run.Printed).Should().Be("K1.P32 K1.U32 through");
        Looks(run);
    }

    // It goes up before the program has got to its KeyDown: a loop of the program's own calls DoEvents now and then.
    [AvaloniaTheory]
    [InlineData("CommandButton", "KeyCode = 0", "K1.P32 K1.U32")]
    [InlineData("CheckBox", "KeyCode = 0", "K1.P32 K1.U32")]
    [InlineData("OptionButton", "KeyCode = 0", "K1.P32 K1.U32")]
    [InlineData("CommandButton", "", "K1.P32 K1.U32 K1.Click")]
    [InlineData("CheckBox", "", "K1.P32 K1.U32 K1.Click")]
    [InlineData("OptionButton", "", "K1.P32 K1.U32 K1.Click")]
    public void A_tapped_Space_goes_by_what_its_KeyDown_says_later(string type, string does, string logged)
    {
        using var run = Program(type, $"Private Sub K1_KeyDown({Arguments}): {does}: End Sub\n" + Logs("K1", false) + Loop);
        using var ending = new Ending(run);
        Unchoose(run);
        Call(run, "Turn");
        run.Printed.Clear();

        Raise(run, InputElement.KeyDownEvent, Key.Space);
        Raise(run, InputElement.KeyUpEvent, Key.Space);
        Pass();
        string.Join(" ", run.Printed).Should().Be(logged);
        Looks(run);
    }

    // KeyPress leaves the button, which then has its Click at once. The release that's waiting gives it no second one.
    [AvaloniaTheory]
    [InlineData("CommandButton")]
    [InlineData("CheckBox")]
    public void A_tapped_Space_clicks_once_where_KeyPress_leaves_the_button(string type)
    {
        using var run = Program(type, "Private Sub K1_KeyPress(KeyAscii As Integer): T2.SetFocus: End Sub\nPrivate Sub K1_Click(): Debug.Print \"Click\": End Sub\n" + Loop);
        using var ending = new Ending(run);
        Unchoose(run);
        Call(run, "Turn");
        run.Printed.Clear();

        Raise(run, InputElement.KeyDownEvent, Key.Space);
        Raise(run, InputElement.KeyUpEvent, Key.Space);
        Pass();
        run.Printed.Should().Equal("Click");
    }

    // The program takes the focus from a button while Space is held, so its release goes elsewhere. A later Space that's pressed elsewhere and comes up on the button is no press of it.
    [AvaloniaTheory]
    [InlineData("CommandButton")]
    [InlineData("CheckBox")]
    [InlineData("OptionButton")]
    public void A_Space_pressed_elsewhere_clicks_no_button(string type)
    {
        using var run = Program(type, $"Public Sub Away(): T2.SetFocus: End Sub\nPrivate Sub T2_KeyDown({Arguments}): K1.SetFocus: End Sub\nPrivate Sub K1_Click(): Debug.Print \"Click\": End Sub\n");
        Unchoose(run);
        Raise(run, InputElement.KeyDownEvent, Key.Space);
        Pass();
        Call(run, "Away");
        Raise(run, InputElement.KeyUpEvent, Key.Space);
        Pass();
        if (Named(run, "K1") is VBOptionButton option)
            option.Value = false;
        run.Printed.Clear();

        Raise(run, InputElement.KeyDownEvent, Key.Space);
        Pass();
        // An option that gets the focus is chosen by that.
        var before = run.Printed.Count;
        Raise(run, InputElement.KeyUpEvent, Key.Space);
        Pass();
        run.Printed.Skip(before).Should().BeEmpty();
    }

    // A KeyUp that calls DoEvents is through before the Click comes, and a CheckBox still has its old Value there.
    [AvaloniaTheory]
    [InlineData("CommandButton")]
    [InlineData("CheckBox")]
    [InlineData("OptionButton")]
    public void The_Click_waits_for_a_KeyUp_with_DoEvents(string type)
    {
        using var run = Program(type, $"Private Sub K1_KeyUp({Arguments})\nDo Until over\nDoEvents\nLoop\nDebug.Print \"through\"\nEnd Sub\nPrivate Sub K1_Click(): Debug.Print \"Click\": End Sub\n");
        using var ending = new Ending(run);
        Unchoose(run);

        Raise(run, InputElement.KeyDownEvent, Key.Space);
        Raise(run, InputElement.KeyUpEvent, Key.Space);
        Pass();
        run.Printed.Should().BeEmpty();
        Call(run, "Finish");
        run.Printed.Should().Equal("through", "Click");
        Looks(run);
    }

    // The button takes the focus back that its KeyDown gave away. A program that goes by LostFocus and GotFocus has to end with the one that has it.
    [AvaloniaTheory]
    [InlineData("CommandButton")]
    [InlineData("CheckBox")]
    [InlineData("OptionButton")]
    public void The_focus_events_of_a_button_that_takes_it_back_come_in_order(string type)
    {
        using var run = Program(type, $"Private Sub K1_KeyDown({Arguments}): T2.SetFocus: End Sub\n" + Logs("K1", false) + Logs("T2", true) + Loop);
        using var ending = new Ending(run);
        Unchoose(run);
        Call(run, "Turn");
        run.Printed.Clear();

        Raise(run, InputElement.KeyDownEvent, Key.Space);
        Raise(run, InputElement.KeyUpEvent, Key.Space);
        Pass();
        string.Join(" ", run.Printed.Where(line => line.EndsWith("Lost", StringComparison.Ordinal) || line.EndsWith("Got", StringComparison.Ordinal))).Should().Be("K1.Lost T2.Got T2.Lost K1.Got");
        run.Printed.Count(line => line == "K1.Click").Should().Be(1);
    }

    // A Korean syllable has no KeyPress here (#1509), and went in at once, before a digit that was waiting for the same loop.
    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("ComboBox")]
    public void Letters_of_every_kind_go_in_as_they_were_typed(string type)
    {
        try
        {
            Vb6TextEncoding.SimulateHostCodePage(949);
            using var run = Program(type, Loop + "Public Sub Fin(): Debug.Print K1.Text: End Sub\n");
            using var ending = new Ending(run);
            Call(run, "Turn");
            Raise(run, InputElement.KeyDownEvent, Key.D1);
            Type(run, "1");
            Type(run, "\uAC00");
            Type(run, "2");
            Type(run, "\uB098\uB2E4");
            Pass();
            Call(run, "Fin");
            run.Errors.Should().BeEmpty();
            run.Printed.Should().Equal("1\uAC002\uB098\uB2E4");
        }
        finally
        {
            Vb6TextEncoding.ResetHostCodePage();
        }
    }

    // A click on a row gives it the focus. KeyPress fills the list anew, and the letter looks in the new one.
    [AvaloniaFact]
    public void A_letter_looks_in_the_list_that_its_KeyPress_has_filled_anew()
    {
        using var run = Program("ListBox", """
            Private Sub Form_Load()
            K1.AddItem "ant": K1.AddItem "bee"
            End Sub
            Private Sub K1_KeyPress(KeyAscii As Integer)
            K1.Clear
            K1.AddItem "cat": K1.AddItem "bat"
            End Sub
            Private Sub K1_Click(): Debug.Print K1.Text: End Sub
            """);
        var list = (VBListBox)Named(run, "K1");
        list.SelectedIndex = 0;
        ((Control)list.ContainerFromIndex(0)!).Focus();
        Pass();
        run.Printed.Clear();

        Raise(run, InputElement.KeyDownEvent, Key.B);
        Type(run, "b");
        Pass();
        run.Printed.Should().Equal("bat");
    }

    // Each Show used to add the watch once more, and HexIDE's own windows had one too.
    [AvaloniaFact]
    public void A_form_is_watched_once_and_no_other_window_is()
    {
        var before = DroppedLetters.Hook;
        var watched = 0;
        DroppedLetters.Hook = _ => watched++;
        try
        {
            using var run = Program("TextBox", "");
            for (var i = 0; i < 3; i++)
            {
                run.Window.Hide();
                run.Window.Show();
                Pass();
            }
            var other = new Window();
            other.Show();
            other.Close();
            watched.Should().Be(1);
        }
        finally
        {
            DroppedLetters.Hook = before;
        }
    }

    private static Control Named(OptionTabStopTests.Run run, string name) =>
        run.Window.GetVisualDescendants().OfType<Control>().First(control => VBProps.GetName(control) == name);

    // An option that has the focus and isn't chosen, as one that code has chosen another for.
    private static void Unchoose(OptionTabStopTests.Run run)
    {
        var button = (Button)Named(run, "K1");
        button.Focus();
        Pass();
        if (button is VBOptionButton option)
            option.Value = false;
        Pass();
        run.Printed.Clear();
    }

    private static void Looks(OptionTabStopTests.Run run) => ((Button)Named(run, "K1")).IsPressed.Should().BeFalse();
}
