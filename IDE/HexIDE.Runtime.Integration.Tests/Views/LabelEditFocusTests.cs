using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Dialogs;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class LabelEditFocusTests
{
    // #9306 measured the timer's SetFocus with real keys in native and p-code VB6 SP6. The ListView and
    // TreeView oracle pages' "What ends an edit" tables also cover the click and Tab.
    [AvaloniaTheory]
    [InlineData("ListView", "Timer", true)]
    [InlineData("TreeView", "Timer", true)]
    [InlineData("ListView", "Click", true)]
    [InlineData("TreeView", "Click", true)]
    [InlineData("ListView", "Tab", true)]
    [InlineData("TreeView", "Tab", true)]
    [InlineData("ListView", "Form", true)]
    [InlineData("TreeView", "Form", true)]
    [InlineData("ListView", "Timer", false)]
    [InlineData("TreeView", "Timer", false)]
    [InlineData("ListView", "Click", false)]
    [InlineData("TreeView", "Click", false)]
    [InlineData("ListView", "Tab", false)]
    [InlineData("TreeView", "Tab", false)]
    [InlineData("ListView", "Form", false)]
    [InlineData("TreeView", "Form", false)]
    public async Task Leaving_the_editor_finishes_it_before_the_focus_events(string kind, string route, bool changed)
    {
        using var run = Start(kind);
        var control = Named(run.Window, "Edited");
        var text = Named(run.Window, "Text1");
        BeginEdit(run, changed);
        VBFormRuntime? second = null;
        using var watch = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((opened, _) => second = opened);
        if (route == "Timer")
        {
            run.Call("Arm");
            await WaitFor(() => run.Printed.Contains("Timer"));
            run.Printed.Remove("Timer");
        }
        else if (route == "Click")
        {
            var point = text.TranslatePoint(new Point(8, 8), run.Window)!.Value;
            run.Window.MouseDown(point, MouseButton.Left);
            run.Window.MouseUp(point, MouseButton.Left);
        }
        else if (route == "Tab")
            run.Tab();
        else
            run.Call("ShowSecond");
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        Editors(control).Should().BeEmpty();
        var expected = changed ? new[] { "After old|b", "Lost", "Got" } : ["Lost", "Got"];
        if (route is "Click" or "Tab")
            expected = ["Validate", .. expected];
        run.Printed.Should().Equal(expected);
        if (route == "Form")
            Named(second!, "Text1").IsFocused.Should().BeTrue();
        else
            text.IsFocused.Should().BeTrue();
        run.Printed.Clear();
        run.Call("ReadLabel");
        run.Printed.Should().Equal(changed ? "b" : "old");
    }

    // VB6 SP6 with real keys, #9306.
    [AvaloniaTheory]
    [InlineData("ListView")]
    [InlineData("TreeView")]
    public void A_buttons_letter_ends_the_edit_before_the_Click(string kind)
    {
        using var run = Start(kind);
        BeginEdit(run, changed: true);
        run.Press(PhysicalKey.G, RawInputModifiers.Alt);

        run.Errors.Should().BeEmpty();
        Editors(Named(run.Window, "Edited")).Should().BeEmpty();
        run.Printed.Should().Equal("Validate", "After old|b", "Click b", "Lost", "Go Got");
    }

    [AvaloniaTheory]
    [InlineData("ListView", true)]
    [InlineData("TreeView", true)]
    [InlineData("ListView", false)]
    [InlineData("TreeView", false)]
    public void A_list_thats_hidden_keeps_what_was_typed(string kind, bool changed)
    {
        using var run = Start(kind);
        BeginEdit(run, changed);
        run.Call("HideEdited");
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        run.Printed.Where(line => line.StartsWith("After", StringComparison.Ordinal)).Should().Equal(changed ? ["After old|b"] : []);
        run.Printed.Clear();
        run.Call("ReadLabel");
        run.Printed.Should().Equal(changed ? "b" : "old");
    }

    [AvaloniaTheory]
    [InlineData("ListView", RawInputModifiers.None, "Go")]
    [InlineData("TreeView", RawInputModifiers.None, "Go")]
    [InlineData("ListView", RawInputModifiers.Shift, "Text1")]
    [InlineData("TreeView", RawInputModifiers.Shift, "Text1")]
    public void Tab_goes_on_from_the_list(string kind, RawInputModifiers shift, string expected)
    {
        using var run = Start(kind);
        ((InputElement)Named(run.Window, "Go")).SetValue(KeyboardNavigation.IsTabStopProperty, true);
        BeginEdit(run, changed: true);
        run.Press(PhysicalKey.Tab, shift);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("Validate", "After old|b", "Lost", expected == "Go" ? "Go Got" : "Got");
        Named(run.Window, expected).IsFocused.Should().BeTrue();
    }

    // Reasoned from Validate coming first: where it refuses, the focus stays, and so does the edit.
    [AvaloniaTheory]
    [InlineData("ListView")]
    [InlineData("TreeView")]
    public void A_Validate_that_refuses_Tab_leaves_the_edit_open(string kind)
    {
        using var run = Start(kind, validate: "Cancel = True");
        BeginEdit(run, changed: true);
        run.Tab();
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("Validate");
        Editors(Named(run.Window, "Edited")).Should().ContainSingle().Which.IsFocused.Should().BeTrue();
    }

    // #9306 measured both calls with Text1 already focused.
    [AvaloniaTheory]
    [InlineData("ListView")]
    [InlineData("TreeView")]
    public void Starting_without_the_focus(string kind)
    {
        using var run = Start(kind);
        var control = Named(run.Window, "Edited");
        Named(run.Window, "Text1").IsFocused.Should().BeTrue();
        run.Printed.Clear();
        run.Call("Edit");
        if (kind == "ListView")
        {
            Editors(control).Should().BeEmpty();
            run.Printed.Should().BeEmpty();
            Named(run.Window, "Text1").IsFocused.Should().BeTrue();
        }
        else
        {
            Editors(control).Should().ContainSingle();
            run.Printed.Should().Equal("Before");
            run.Press(PhysicalKey.Enter);
            Editors(control).Should().BeEmpty();
            control.IsFocused.Should().BeTrue();
            run.Printed.Should().Equal("Before", "Edited Got");
        }
        run.Errors.Should().BeEmpty();
    }

    // #9306 asks for safe completion even when the handler changes the UI or suspends.
    [AvaloniaTheory]
    [InlineData("ListView", "MsgBox")]
    [InlineData("TreeView", "MsgBox")]
    [InlineData("ListView", "Remove")]
    [InlineData("TreeView", "Remove")]
    [InlineData("ListView", "Unload")]
    [InlineData("TreeView", "Unload")]
    [InlineData("ListView", "FocusBack")]
    [InlineData("TreeView", "FocusBack")]
    [InlineData("ListView", "Restart")]
    [InlineData("TreeView", "Restart")]
    public void AfterLabelEdit_can_change_the_form(string kind, string action)
    {
        var collection = Collection(kind);
        using var run = Start(kind, action switch
        {
            "MsgBox" => """MsgBox "Editing" """,
            "Remove" => $"Edited.{collection}.Remove 1",
            "Unload" => "Unload Me",
            "FocusBack" => "Edited.SetFocus",
            _ => "Edited.SetFocus: Edited.StartLabelEdit",
        });
        var control = Named(run.Window, "Edited");
        MessageBox? message = null;
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((opened, _) =>
        {
            if (opened.Content is MessageBox box)
                message = box;
        });
        BeginEdit(run, changed: true);
        run.Call("LeaveEdit");

        if (action == "MsgBox")
        {
            message.Should().NotBeNull();
            Editors(control).Should().BeEmpty();
            message!.GetVisualDescendants().OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            OptionTabStopTests.Pump();
            run.Printed.Should().Contain("Handler returned");
        }
        else if (action == "Restart")
        {
            // Inside its AfterLabelEdit a ListView begins no other edit, a TreeView does (measured, #9337).
            if (kind == "TreeView")
            {
                Editors(control).Should().ContainSingle().Which.IsFocused.Should().BeTrue();
                run.Press(PhysicalKey.Escape);
            }
        }
        else if (action == "Unload")
            run.Window.IsVisible.Should().BeFalse();
        else if (action == "FocusBack")
            control.IsFocused.Should().BeTrue();
        else
            run.Printed.Should().Contain("Handler returned");

        run.Errors.Should().BeEmpty();
        Editors(control).Should().BeEmpty();
        run.Printed.Count(line => line.StartsWith("After", StringComparison.Ordinal)).Should().Be(1);
    }

    [AvaloniaTheory]
    [InlineData("ListView")]
    [InlineData("TreeView")]
    public async Task BeforeLabelEdit_can_yield_while_the_form_closes(string kind)
    {
        using var run = Start(kind, before: "DoEvents");
        run.Call("FocusEdited");
        run.Printed.Clear();
        Dispatcher.UIThread.Post(run.Window.Close, DispatcherPriority.Input);
        run.Call("Edit");
        await WaitFor(() => !run.Window.IsVisible);
        run.Printed.Should().Contain("Before");
        Editors(Named(run.Window, "Edited")).Should().BeEmpty();
        run.Errors.Should().BeEmpty();
    }

    // In SmallIcon it's the font's height and 4 more (measured, #9308). In Icon it's reasoned from #9306's report of an overlap at 150%.
    [AvaloniaTheory]
    [InlineData(0L, "Icons")]
    [InlineData(1L, "SmallIcons")]
    public async Task Icon_views_center_a_one_line_editor_on_the_label(long view, string imageMember)
    {
        using var run = Start("ListView");
        run.Window.SetRenderScaling(1.5);
        var list = (VBListView)Named(run.Window, "Edited");
        var images = ToolbarImageListTests.Images();
        images.ImageWidth = images.ImageHeight = 48;
        list.TrySetProperty("View", new Vb6Value(view));
        list.TrySetProperty(imageMember, new Vb6Value((Control)images));
        BeginEdit(run, changed: false);
        var editor = Editors(list).Single();
        var line = editor.GetVisualDescendants().OfType<TextPresenter>().Single().TextLayout.Height;
        var border = editor.BorderThickness.Top + editor.BorderThickness.Bottom;
        var tolerance = 1 / run.Window.RenderScaling;
        var padding = editor.Padding.Top + editor.Padding.Bottom;
        if (view == 1)
            editor.Bounds.Height.Should().BeApproximately(17, tolerance);
        else
            editor.Bounds.Height.Should().BeInRange(line + border + padding - tolerance, line + border + tolerance);
        editor.TranslatePoint(new Point(0, editor.Bounds.Height / 2), list)!.Value.Y
            .Should().BeApproximately(list.GetItemLabelBounds(0).Center.Y, tolerance);
    }

    private static TextBox[] Editors(Control control) => control.GetVisualDescendants().OfType<TextBox>().ToArray();

    private static Control Named(Window window, string name) =>
        window.GetVisualDescendants().OfType<Control>().Single(control => VBProps.GetName(control) == name);

    private static void BeginEdit(OptionTabStopTests.Run run, bool changed)
    {
        run.Call("FocusEdited");
        run.Printed.Clear();
        run.Call("Edit");
        run.Window.UpdateLayout();
        Editors(Named(run.Window, "Edited")).Should().ContainSingle().Which.IsFocused.Should().BeTrue();
        if (changed)
            run.Window.KeyTextInput("b");
        OptionTabStopTests.Pump();
        run.Printed.Should().Equal("Before");
        run.Printed.Clear();
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }

    private static string Collection(string kind) => kind == "TreeView" ? "Nodes" : "ListItems";

    private static OptionTabStopTests.Run Start(string kind, string after = "", string before = "", string validate = "")
    {
        var collection = Collection(kind);
        var setup = kind == "TreeView" ? "Edited.Nodes.Add , , , \"old\"" : """
            Edited.ColumnHeaders.Add , , "Name"
            Edited.ListItems.Add , , "old"
            """;
        return OptionTabStopTests.Start($$"""
            VERSION 5.00
            Object = "{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}#2.0#0"; "MSCOMCTL.OCX"
            Begin VB.Form Form1
               ClientHeight = 4200
               ClientWidth = 4800
               Begin VB.TextBox Text1
                  Height = 420
                  Width = 1200
                  TabIndex = 0
               End
               Begin MSComctlLib.{{kind}} Edited
                  Height = 1800
                  Left = 120
                  Top = 720
                  Width = 3000
                  TabIndex = 1
                  {{(kind == "ListView" ? "View = 3" : "")}}
               End
               Begin VB.CommandButton Go
                  Caption = "&Go"
                  Height = 420
                  Left = 3300
                  Width = 900
                  TabIndex = 2
                  TabStop = 0
               End
               Begin VB.Timer Timer1
                  Enabled = 0
                  Interval = 20
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
                {{setup}}
                Set Edited.SelectedItem = Edited.{{collection}}(1)
            End Sub
            Public Sub FocusEdited(): Edited.SetFocus: End Sub
            Public Sub Edit(): Edited.StartLabelEdit: End Sub
            Public Sub LeaveEdit(): Text1.SetFocus: End Sub
            Public Sub Arm(): Timer1.Enabled = True: End Sub
            Public Sub HideEdited(): Edited.Visible = False: End Sub
            Public Sub ReadLabel(): Debug.Print Edited.{{collection}}(1).Text: End Sub
            Public Sub ShowSecond(): Form2.Show: End Sub
            Private Sub Timer1_Timer()
                Timer1.Enabled = False
                Debug.Print "Timer"
                Text1.SetFocus
            End Sub
            Private Sub Edited_BeforeLabelEdit(Cancel As Integer)
                Debug.Print "Before"
                {{before}}
            End Sub
            Private Sub Edited_AfterLabelEdit(Cancel As Integer, NewString As String)
                Debug.Print "After " & Edited.{{collection}}(1).Text & "|" & NewString
                {{after}}
                {{(after.Length > 0 ? "Debug.Print \"Handler returned\"" : "")}}
            End Sub
            Private Sub Edited_Validate(Cancel As Boolean)
                Debug.Print "Validate"
                {{validate}}
            End Sub
            Private Sub Go_Click(): Debug.Print "Click " & Edited.{{collection}}(1).Text: End Sub
            Private Sub Go_GotFocus(): Debug.Print "Go Got": End Sub
            Private Sub Edited_GotFocus(): Debug.Print "Edited Got": End Sub
            Private Sub Edited_LostFocus(): Debug.Print "Lost": End Sub
            Private Sub Text1_GotFocus(): Debug.Print "Got": End Sub
            """, second: """
            VERSION 5.00
            Begin VB.Form Form2
               ClientHeight = 1800
               ClientWidth = 2400
               Begin VB.TextBox Text1
                  Height = 420
                  Width = 1200
                  TabIndex = 0
               End
            End
            Attribute VB_Name = "Form2"
            Private Sub Text1_GotFocus(): Debug.Print "Got": End Sub
            """);
    }
}
