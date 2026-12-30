using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Tests;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>The focus events of moves that neither a key nor the mouse makes, or that go to another form (#9096, #9058).</summary>
public class FocusOnOtherWaysTests
{
    private static string Form(string name, string blocks, string code) =>
        $"VERSION 5.00\nBegin VB.Form {name}\nClientHeight = 3000\nClientWidth = 6000\n{blocks}End\nAttribute VB_Name = \"{name}\"\n{code}";

    private static string Block(string type, string name, int tabIndex, string more = "") =>
        $"Begin {type} {name}\nHeight = 400\nLeft = {120 + 2000 * (tabIndex % 3)}\nTabIndex = {tabIndex}\nTop = {120 + 1000 * (tabIndex / 3)}\nWidth = 1800\n{more}End\n";

    private static string Logs(string control, params string[] events) =>
        string.Concat(events.Select(name => $"Private Sub {control}_{name}\nDebug.Print \"{control}.{name.Split('(')[0]}\"\nEnd Sub\n"));

    private const string Mouse = "(Button As Integer, Shift As Integer, X As Single, Y As Single)";
    private const string Key_ = "(KeyCode As Integer, Shift As Integer)";

    private static T Named<T>(OptionTabStopTests.Run run, string name) where T : Control =>
        run.Window.GetVisualDescendants().OfType<T>().Single(control => VBProps.GetName(control) == name);

    private static void Pointer(Control control, PointerType type, bool down)
    {
        var top = TopLevel.GetTopLevel(control)!;
        var at = control.TranslatePoint(new Point(5, 5), top)!.Value;
        control.RaiseEvent(down
            ? new PointerPressedEventArgs(control, new Pointer(7, type, true), top, at, 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None)
            : new PointerReleasedEventArgs(control, new Pointer(7, type, true), top, at, 1, new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
    }

    // Avalonia gives the focus as a finger or a pen is lifted, before the button's Click. The program that saves in LostFocus and closes in Click has both, in that order.
    [AvaloniaTheory]
    [InlineData(PointerType.Touch, "")]
    [InlineData(PointerType.Pen, "")]
    [InlineData(PointerType.Mouse, "")]
    [InlineData(PointerType.Touch, "Unload Me")]
    public void A_tap_on_a_button_has_the_focus_events_before_its_Click(PointerType type, string click)
    {
        using var run = OptionTabStopTests.Start(Form("Form1", Block("VB.TextBox", "Text1", 0) + Block("VB.CommandButton", "Command1", 1),
            Logs("Text1", "LostFocus()") + Logs("Command1", "GotFocus()", "MouseDown" + Mouse, "MouseUp" + Mouse)
            + $"Private Sub Command1_Click()\nDebug.Print \"Command1.Click\"\n{click}\nEnd Sub\n"));
        var button = Named<VBCommandButton>(run, "Command1");
        // A button is only clicked where it has been drawn.
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        run.Printed.Clear();

        Pointer(button, type, down: true);
        OptionTabStopTests.Pump();
        Pointer(button, type, down: false);
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        run.Printed.Take(4).Should().Equal("Command1.MouseDown", "Text1.LostFocus", "Command1.GotFocus", "Command1.Click");
    }

    [AvaloniaFact]
    public void A_tap_on_a_button_whose_LostFocus_gives_the_focus_back_leaves_it_there()
    {
        using var run = OptionTabStopTests.Start(Form("Form1", Block("VB.TextBox", "Text1", 0) + Block("VB.TextBox", "Text2", 1),
            "Private Sub Text1_LostFocus()\nDebug.Print \"Text1.LostFocus\"\nText1.SetFocus\nEnd Sub\n" + Logs("Text1", "GotFocus()") + Logs("Text2", "GotFocus()", "LostFocus()")
            + "Public Sub Fin()\nDebug.Print ActiveControl.Name\nEnd Sub\n"));
        run.Printed.Clear();

        Pointer(Named<VBTextBox>(run, "Text2"), PointerType.Touch, down: true);
        Pointer(Named<VBTextBox>(run, "Text2"), PointerType.Touch, down: false);
        OptionTabStopTests.Pump();
        run.Call("Fin");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("Text1.LostFocus", "Text2.GotFocus", "Text2.LostFocus", "Text1.GotFocus", "Text1");
    }

    // The events of a letter's move don't start inside the letter's own handlers. There a DoEvents in the first kept the second waiting until the first had ended.
    [AvaloniaTheory]
    [InlineData(Key.F3, null)]
    [InlineData(Key.X, "x")]
    public void A_DoEvents_in_Activate_lets_the_GotFocus_behind_it_run(Key key, string? text)
    {
        using var run = OptionTabStopTests.Start(Form("Form1", Block("VB.TextBox", "Text1", 0), "Private Sub Text1_KeyDown" + Key_ + "\nForm2.Show\nEnd Sub\nPublic Sub Fin()\nUnload Form2\nEnd Sub\n"),
            second: Form("Form2", Block("VB.TextBox", "Text9", 0),
                "Private Sub Form_Activate()\nDim i As Integer\nFor i = 1 To 3\nDoEvents\nNext\nDebug.Print \"Activate ends\"\nEnd Sub\n" + Logs("Text9", "GotFocus()")));
        var box = Named<VBTextBox>(run, "Text1");
        Window? shown = null;
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => shown = window);
        run.Printed.Clear();

        box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = box });
        // The letter comes to the new form, and goes back to Text1.
        var at = shown!.FocusManager!.GetFocusedElement() as InputElement ?? shown;
        if (text is not null)
            at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text, Source = at });
        OptionTabStopTests.Pump();
        run.Call("Fin");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("Text9.GotFocus", "Activate ends");
    }

    // What a form's Activate does itself comes at once: a Change it causes runs before its next line.
    [AvaloniaFact]
    public void A_Change_that_Activate_causes_runs_inside_it()
    {
        using var run = OptionTabStopTests.Start(Form("Form1", Block("VB.TextBox", "Text1", 0),
            "Private Sub Form_Load()\nMe.Show\nForm2.Show\nEnd Sub\nPrivate Sub Form_Activate()\nText1.Text = Text1.Text & \"x\"\nDebug.Print \"Activate ends\"\nEnd Sub\n"
            + Logs("Text1", "Change()") + "Public Sub Fin()\nUnload Form2\nEnd Sub\n"), second: Form("Form2", Block("VB.TextBox", "Text9", 0), ""));
        run.Printed.Clear();

        run.Window.Activate();
        OptionTabStopTests.Pump();
        run.Call("Fin");

        run.Errors.Should().BeEmpty();
        run.Printed.Take(2).Should().Equal("Text1.Change", "Activate ends");
    }

    // A press that comes before the last key's events have run has them first.
    [AvaloniaFact]
    public void A_press_behind_a_key_that_moved_the_focus_comes_after_the_keys_events()
    {
        using var run = OptionTabStopTests.Start(Form("Form1", Block("VB.TextBox", "Text1", 0) + Block("VB.TextBox", "Text2", 1) + Block("VB.CommandButton", "Command1", 2),
            "Private Sub Text1_KeyDown" + Key_ + "\nText2.SetFocus\nEnd Sub\n" + Logs("Text1", "LostFocus()") + Logs("Text2", "GotFocus()", "LostFocus()")
            + Logs("Command1", "GotFocus()", "MouseDown" + Mouse)));
        var box = Named<VBTextBox>(run, "Text1");
        run.Printed.Clear();

        box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F3, Source = box });
        Pointer(Named<VBCommandButton>(run, "Command1"), PointerType.Mouse, down: true);
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("Text1.LostFocus", "Text2.GotFocus", "Command1.MouseDown", "Text2.LostFocus", "Command1.GotFocus");
    }

    // The same as from one form to another. Before, the LostFocus ran in the middle: the first child was the active one, and the keys went to the second.
    [AvaloniaFact]
    public void A_check_in_LostFocus_holds_when_another_MDI_child_is_clicked()
    {
        var run = MDIChildRuntimeTests.Run("Form2.Show\nDoEvents\nForm1.Show\nDoEvents", mdiClientWidth: 9000, mdiClientHeight: 6000,
            designerLines: Block("VB.TextBox", "Text1", 0), form2Blocks: Block("VB.TextBox", "Text1", 0), form1Declarations: "Private n As Integer",
            form1Events: Logs("Text1", "GotFocus()") + "Private Sub Text1_LostFocus()\nDebug.Print \"Text1.LostFocus\"\nn = n + 1\nIf n = 1 Then Text1.SetFocus\nEnd Sub\n",
            onOutput: null, input: window =>
            {
                var children = window.GetVisualDescendants().OfType<MdiChildFrame>().ToArray();
                VBTextBox BoxOf(MdiChildFrame child) => child.GetVisualDescendants().OfType<VBTextBox>().Single();
                var active = children.Single(child => child.IsActive);
                var other = children.Single(child => !child.IsActive);
                BoxOf(active).IsKeyboardFocusWithin.Should().BeTrue();

                Pointer(BoxOf(other), PointerType.Mouse, down: true);
                Pointer(BoxOf(other), PointerType.Mouse, down: false);
                OptionTabStopTests.Pump();

                var focused = (Visual)window.FocusManager!.GetFocusedElement()!;
                focused.FindAncestorOfType<MdiChildFrame>().Should().BeSameAs(children.Single(child => child.IsActive), "the keys go to the active child");
            });

        run.Errors.Should().BeEmpty();
    }

    // Two MDI children, and what's done with them: measured on VB6 with real keys and clicks (docs/vb6-fidelity-oracle/a-lostfocus-that-moves-the-focus.md).
    [AvaloniaTheory]
    [InlineData("click", "", "Text1.LostFocus, Form1.Deactivate, Other.Activate, Text9.GotFocus")]
    [InlineData("click", "Text1.SetFocus", "Text1.LostFocus, Form1.Deactivate, Other.Activate, Text9.GotFocus, Text9.LostFocus, Other.Deactivate, Form1.Activate, Text1.GotFocus")]
    [InlineData("Other.Show", "", "Text1.KeyDown, Text1.KeyPress, Text1.Change, Text1.LostFocus, Form1.Deactivate, Other.Activate, Text9.GotFocus")]
    [InlineData("Dialog.Show vbModal", "", "Text1.KeyDown, Text1.KeyPress, Text1.Change, Text1.LostFocus, Dialog.Activate, Text8.GotFocus, back, Text1.GotFocus")]
    public void The_focus_goes_between_MDI_children_as_in_VB6(string by, string inLostFocus, string events)
    {
        static string Activity(string form) => $"Private Sub Form_Activate()\nDebug.Print \"{form}.Activate\"\nEnd Sub\nPrivate Sub Form_Deactivate()\nDebug.Print \"{form}.Deactivate\"\nEnd Sub\n";
        var form1 = Form("One", "MDIChild = -1\n" + Block("VB.TextBox", "Text1", 0), "Private n As Integer\n" + Activity("Form1") + Logs("Text1", "GotFocus()", "Change()", "KeyPress(KeyAscii As Integer)")
            + $"Private Sub Text1_LostFocus()\nDebug.Print \"Text1.LostFocus\"\nIf n = 1 Then n = 2: {inLostFocus}\nEnd Sub\n"
            + $"Private Sub Text1_KeyDown{Key_}\nDebug.Print \"Text1.KeyDown\"\n{(by == "click" ? "" : by)}\n{(by.EndsWith("vbModal", StringComparison.Ordinal) ? "Debug.Print \"back\"" : "")}\nEnd Sub\n"
            + "Public Sub Go()\nMe.Show\nText1.SetFocus\nn = 1\nEnd Sub\n");
        var other = Form("Other", "MDIChild = -1\n" + Block("VB.TextBox", "Text9", 0), Activity("Other") + Logs("Text9", "GotFocus()", "LostFocus()"));
        var dialog = Form("Dialog", Block("VB.TextBox", "Text8", 0), Activity("Dialog") + Logs("Text8", "GotFocus()") + "Private Sub Text8_KeyDown" + Key_ + "\nUnload Me\nEnd Sub\n");
        var run = MDIChildRuntimeTests.Run($"{(by == "click" ? "Other.Show\nDoEvents" : "")}\nOne.Show\nDoEvents\nOne.Go\nDoEvents\nDebug.Print \"now\"", mdiClientWidth: 9000, mdiClientHeight: 6000,
            extraForms: [form1, other, dialog], input: window =>
            {
                Window? shown = null;
                using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((opened, _) => shown = opened);
                VBTextBox Box(string name) => window.GetVisualDescendants().OfType<VBTextBox>().Single(box => VBProps.GetName(box) == name);

                if (by == "click")
                {
                    Pointer(Box("Text9"), PointerType.Mouse, down: true);
                    Pointer(Box("Text9"), PointerType.Mouse, down: false);
                }
                else
                {
                    var box = Box("Text1");
                    box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.X, Source = box });
                    var at = (shown ?? window).FocusManager!.GetFocusedElement() as InputElement ?? shown ?? window;
                    at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "x", Source = at });
                    OptionTabStopTests.Pump();
                    if (shown is not null)
                        at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = at });
                }
                OptionTabStopTests.Pump();
            });

        run.Errors.Should().BeEmpty();
        string.Join(", ", run.Log.SkipWhile(line => line != "now").Skip(1).TakeWhile(line => !line.Contains("QueryUnload")).Where(line => !line.EndsWith("Resize", StringComparison.Ordinal) && !line.StartsWith("MDIForm1", StringComparison.Ordinal))).Should().Be(events);
    }

    // A LostFocus that gives the focus back while the children change over leaves nothing waiting: the next click's events come with it.
    [AvaloniaFact]
    public void Nothing_is_left_waiting_after_MDI_children_have_changed_over()
    {
        var run = MDIChildRuntimeTests.Run("One.Show\nDoEvents\nDebug.Print \"now\"", mdiClientWidth: 9000, mdiClientHeight: 6000,
            extraForms: [Form("One", "MDIChild = -1\n" + Block("VB.TextBox", "Text1", 0), "Private n As Integer\n" + Logs("Text1", "GotFocus()")
                    + "Private Sub Text1_LostFocus()\nDebug.Print \"Text1.LostFocus\"\nn = n + 1: If n = 1 Then Text1.SetFocus\nEnd Sub\n"
                    + "Private Sub Form_Load()\nMe.Move 0, 0, 4200, 3000\nMe.Show\nOther.Move 4500, 0, 4200, 3000\nOther.Show\nMe.SetFocus\nText1.SetFocus\nEnd Sub\n"),
                Form("Other", "MDIChild = -1\n" + Block("VB.TextBox", "Text9", 0), Logs("Text9", "GotFocus()", "LostFocus()"))],
            input: window =>
            {
                var box = window.GetVisualDescendants().OfType<VBTextBox>().Single(box => VBProps.GetName(box) == "Text9");
                Pointer(box, PointerType.Mouse, down: true);
                Pointer(box, PointerType.Mouse, down: false);
                OptionTabStopTests.Pump();
            });

        run.Errors.Should().BeEmpty();
        string.Join(", ", run.Log.SkipWhile(line => line != "now").Skip(1).Where(line => line.StartsWith("Text", StringComparison.Ordinal))).Should().Be("Text1.LostFocus, Text9.GotFocus");
        PressOrder.IsHolding.Should().BeFalse();
    }

    // The child that the MsgBox came up over isn't the one with the focus once it's closed: the letter typed next goes where the check has sent the focus.
    [AvaloniaFact]
    public void A_letter_after_a_MsgBox_goes_to_the_MDI_child_the_check_has_gone_back_to()
    {
        InputElement? at = null;
        Window? asked = null;
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((opened, _) => asked = opened.Content is HexIDE.Runtime.Dialogs.MessageBox ? opened : asked);
        var run = MDIChildRuntimeTests.Run("Other.Show\nDoEvents\nOne.Show\nDoEvents\nOne.Go\nDoEvents\nDebug.Print \"now\"", mdiClientWidth: 9000, mdiClientHeight: 6000,
            extraForms: [Form("One", "MDIChild = -1\n" + Block("VB.TextBox", "Text1", 0), "Private n As Integer\n" + Logs("Text1", "GotFocus()", "Change()")
                    + "Private Sub Text1_LostFocus()\nDebug.Print \"Text1.LostFocus\"\nIf n = 1 Then n = 2: MsgBox \"no\": Text1.SetFocus\nEnd Sub\n"
                    + "Public Sub Go()\nMe.Show\nText1.SetFocus\nn = 1\nEnd Sub\n"),
                Form("Other", "MDIChild = -1\n" + Block("VB.TextBox", "Text9", 0), Logs("Text9", "GotFocus()", "LostFocus()", "Change()"))],
            input: window =>
            {
                var box = window.GetVisualDescendants().OfType<VBTextBox>().Single(box => VBProps.GetName(box) == "Text9");
                Pointer(box, PointerType.Mouse, down: true);
                Pointer(box, PointerType.Mouse, down: false);
                OptionTabStopTests.Pump();
                asked!.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                asked!.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                OptionTabStopTests.Pump();
                at = window.FocusManager!.GetFocusedElement() as InputElement;
                (at ?? window).RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "x", Source = at ?? window });
                OptionTabStopTests.Pump();
            });

        run.Errors.Should().BeEmpty();
        string.Join(", ", run.Log.SkipWhile(line => line != "now").Skip(1).Where(line => line.StartsWith("Text", StringComparison.Ordinal))).Should()
            .Be("Text1.LostFocus, Text9.GotFocus, Text9.LostFocus, Text1.GotFocus, Text1.Change");
        VBProps.GetName(at!).Should().Be("Text1");
    }

    // The form had the focus itself. It loses it when one of its controls gets it, in an MDI child as in any form.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_form_without_a_control_that_can_have_the_focus_loses_it_to_one_that_gets_it(bool ordinary)
    {
        var run = MDIChildRuntimeTests.Run("Form1.Show\nDoEvents\nDebug.Print \"now\"\nForm1.Give\nDoEvents\nDebug.Print \"done\"", logChildFocus: true, ordinaryForm: ordinary,
            designerLines: Block("VB.TextBox", "Text1", 0, "Enabled = 0\n"),
            form1Events: Logs("Text1", "GotFocus()") + "Public Sub Give()\nText1.Enabled = True\nText1.SetFocus\nEnd Sub\n");

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "now").TakeWhile(line => line != "done").Should().Equal("now", "Form1 LostFocus", "Text1.GotFocus");
    }

    // As on any form: the letter goes to the box that heard its KeyDown, though that KeyDown has shown a modal form, which holds the MDI form and its child.
    [AvaloniaFact]
    public void A_letter_in_an_MDI_child_whose_KeyDown_shows_a_modal_form_stays_there()
    {
        var run = MDIChildRuntimeTests.Run("Form1.Show\nDoEvents", mdiClientWidth: 9000, mdiClientHeight: 6000, designerLines: Block("VB.TextBox", "Text1", 0),
            form1Events: Logs("Text1", "Change()") + "Private Sub Text1_KeyDown" + Key_ + "\nDialog.Show vbModal\nDebug.Print \"back \" & Text1.Text\nEnd Sub\n",
            extraForms: [Form("Dialog", Block("VB.TextBox", "Text9", 0), Logs("Text9", "Change()") + "Private Sub Text9_KeyDown" + Key_ + "\nUnload Me\nEnd Sub\n")],
            input: window =>
            {
                Window? shown = null;
                using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((opened, _) => shown = opened);
                var box = window.GetVisualDescendants().OfType<VBTextBox>().Single();

                box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.X, Source = box });
                var at = shown!.FocusManager!.GetFocusedElement() as InputElement ?? shown;
                at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "x", Source = at });
                OptionTabStopTests.Pump();
                at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = at });
                OptionTabStopTests.Pump();
            });

        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line == "back x" || line.EndsWith("Change", StringComparison.Ordinal)).Should().Equal("Text1.Change", "back x");
    }

    // An open list closes when the focus goes to a UserControl too, or from a combo box inside one to its neighbour.
    [AvaloniaTheory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(2, true)]
    public void A_list_closes_when_its_Click_gives_the_focus_to_a_UserControl_or_inside_one(int style, bool inside)
    {
        const string Fill = "Combo1.AddItem \"a\"\nCombo1.AddItem \"b\"\n";
        var combo = Block("VB.ComboBox", "Combo1", 0, $"Style = {style}\n") + (inside ? Block("VB.TextBox", "Text1", 1) : "");
        var run = MDIChildRuntimeTests.Run("Form1.Show\nDoEvents", ordinaryForm: true, clientWidth: 9000, clientHeight: 6000, userControlName: "UC",
            userControlSource: inside
                ? NestedUserControlProject.Control("UC", combo, "Private Sub UserControl_Initialize()\n" + Fill + "End Sub\nPrivate Sub Combo1_Click()\nDebug.Print \"Click\"\nText1.SetFocus\nEnd Sub\n")
                : NestedUserControlProject.Control("UC", Block("VB.TextBox", "Text1", 0)),
            designerLines: (inside ? "" : combo) + Block("P.UC", "uc1", 1),
            form1Load: inside ? "" : Fill, form1Events: inside ? "" : "Private Sub Combo1_Click()\nDebug.Print \"Click\"\nuc1.SetFocus\nEnd Sub\n",
            input: window =>
            {
                var box = window.GetVisualDescendants().OfType<VBComboBox>().Single();
                box.Focus();
                OptionTabStopTests.Pump();
                window.KeyPressQwerty(PhysicalKey.F4, RawInputModifiers.None);
                OptionTabStopTests.Pump();
                box.IsDropDownOpen.Should().BeTrue();

                window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
                OptionTabStopTests.Pump();

                box.IsDropDownOpen.Should().BeFalse();
                window.GetVisualDescendants().OfType<VBTextBox>().Single().IsKeyboardFocusWithin.Should().BeTrue();
            });

        run.Errors.Should().BeEmpty();
        run.Log.Should().Contain("Click");
    }
}
