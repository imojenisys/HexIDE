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
using HexIDE.Runtime.Components;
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
                    context.Events.WaitingHandlers.Should().Contain("Control1_Change");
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


    [AvaloniaTheory]
    [InlineData("Set watched = source")]
    [InlineData("Set Me.watched = source")]
    [InlineData("Set a.watched = candidate")]
    public async Task A_refused_Set_keeps_the_old_connection_and_Nothing_disconnects_it(string assignment)
    {
        var outside = assignment.StartsWith("Set a.", StringComparison.Ordinal);
        var run = await Run($"""
            Set a = New Listener
            a.Label = "A"
            Dim candidate As Object
            Set candidate = Form1.Control1
            {Set()}
            On Error Resume Next
            Set candidate = Form1.Other
            {Set()}
            Debug.Print CStr(Err.Number)
            Err.Clear
            Set candidate = Form1.ArrayBox(0)
            {Set()}
            Debug.Print CStr(Err.Number)
            On Error GoTo 0
            Form1.Control1.Text = "one"
            Set candidate = Nothing
            {Set()}
            Form1.Control1.Text = "two"
            Unload Form1
            """, Form(Block("TextBox", "Control1") + Block("CommandButton", "Other", 1) + Block("TextBox", "ArrayBox", 2, "Index = 0")),
            outside ? Listener("TextBox", TextChange).Replace("Private WithEvents", "Public WithEvents")
                : Listener("TextBox", TextChange).Replace("Set watched = source", assignment));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("13", "459", "A");

        string Set() => outside ? assignment : "a.Watch candidate";
    }

    [AvaloniaTheory]
    [InlineData("ListView1")]
    [InlineData("RichText1")]
    [InlineData("Form1")]
    [InlineData("New Listener")]
    public async Task Only_the_declared_control_kind_can_replace_a_listener(string wrong)
    {
        var expression = wrong is "ListView1" or "RichText1" ? $"Form1.{wrong}" : wrong;
        var run = await Run($"""
            Set a = New Listener
            a.Label = "A"
            a.Watch Form1.Control1
            Dim wrong As Object
            Set wrong = {expression}
            On Error Resume Next
            a.Watch wrong
            Debug.Print CStr(Err.Number)
            On Error GoTo 0
            Form1.Control1.Text = "one"
            Unload Form1
            """, Form(Block("TextBox", "Control1")
                + Block("ListView", "ListView1", 1, library: "MSComctlLib")
                + Block("RichTextBox", "RichText1", 2, library: "RichTextLib")), Listener("TextBox", TextChange));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("13", "A");
    }

    [AvaloniaFact]
    public async Task Two_DigitsOnly_instances_kept_in_a_Collection_filter_their_own_boxes()
    {
        var run = await Run("""
            Dim one As Listener
            Set one = New Listener
            one.Attach Form1.Control1
            watchers.Add one
            Set one = New Listener
            one.Attach Form1.Other
            watchers.Add one
            Set one = Nothing
            Form1.Show
            Form1.Control1.SetFocus
            """, Form(Block("TextBox", "Control1") + Block("TextBox", "Other", 1)), """
            Private WithEvents txt As TextBox
            Public Sub Attach(t As TextBox)
                Set txt = t
            End Sub
            Private Sub txt_KeyPress(KeyAscii As Integer)
                If KeyAscii > 31 And (KeyAscii < 48 Or KeyAscii > 57) Then KeyAscii = 0
            End Sub
            """, window =>
            {
                var boxes = window.GetVisualDescendants().OfType<VBTextBox>().OrderBy(VBProps.GetName).ToArray();
                window.KeyTextInput("a1");
                boxes[1].Focus();
                window.KeyTextInput("2b");
                boxes.Select(box => box.Text).Should().Equal("1", "2");
            }, module: "Private watchers As New Collection");

        run.Errors.Should().BeEmpty();
    }

    // #8405 and oracle/extents, "Three handlers of one control's event", key rows.
    [AvaloniaTheory]
    [InlineData("KeyDown", "all", "66,1", "67,2")]
    [InlineData("KeyUp", "all", "66,1", "67,2")]
    [InlineData("KeyDown", "B", "65,0", "66,1")]
    [InlineData("KeyUp", "B", "65,0", "66,1")]
    [InlineData("KeyDown", "zero", "0,0", "0,0")]
    [InlineData("KeyUp", "zero", "0,0", "0,0")]
    public async Task KeyCode_and_Shift_go_to_all_handlers(string ev, string mode, string b, string a)
    {
        const string add = "KeyCode = KeyCode + 1: Shift = Shift + 1";
        var run = await Run(ShowPair, Form(Block("TextBox", "Control1"), $"""
            Private Sub Control1_{ev}(KeyCode As Integer, Shift As Integer)
                Debug.Print "form " & KeyCode & "," & Shift
                {(mode == "zero" ? "KeyCode = 0" : mode == "all" ? add : "")}
            End Sub
            """), Listener("TextBox", $"""
            Private Sub watched_{ev}(KeyCode As Integer, Shift As Integer)
                Debug.Print Label & " " & KeyCode & "," & Shift
                {(mode == "all" ? add : mode == "B" ? "If Label = \"B\" Then " + add : "")}
            End Sub
            """), window =>
            {
                window.KeyPress(Key.A, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyRelease(Key.A, RawInputModifiers.None, PhysicalKey.None, null);
            });

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form 65,0", "B " + b, "A " + a);
    }

    [AvaloniaFact]
    public async Task A_zero_KeyAscii_reaches_both_listeners_and_types_nothing()
    {
        var run = await Run(ShowPair, Form(Block("TextBox", "Control1"), """
            Private Sub Control1_KeyPress(KeyAscii As Integer)
                Debug.Print "form " & KeyAscii
                KeyAscii = 0
            End Sub
            Private Sub Control1_Change()
                Debug.Print "changed"
            End Sub
            """), Listener("TextBox", """
            Private Sub watched_KeyPress(KeyAscii As Integer)
                Debug.Print Label & " " & KeyAscii
            End Sub
            """), window =>
            {
                window.KeyTextInput("a");
                window.GetVisualDescendants().OfType<VBTextBox>().Single().Text.Should().BeNullOrEmpty();
            });

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form 97", "B 0", "A 0");
    }

    [AvaloniaFact]
    public async Task A_thousand_keys_leave_no_more_slots_than_one_key()
    {
        var run = await Run(ShowPair, Form(Block("TextBox", "Control1"), """
            Private Sub Control1_KeyPress(KeyAscii As Integer)
                KeyAscii = KeyAscii + 1
            End Sub
            """), Listener("TextBox", """
            Private Sub watched_KeyPress(KeyAscii As Integer)
                KeyAscii = KeyAscii + 1
            End Sub
            """), window =>
            {
                var state = window.Context.ExecutionContext.State;
                // Check the live slots after input has fully returned, including the first key.
                var before = state.memory.Count;
                window.KeyTextInput("a");
                state.memory.Count.Should().Be(before);
                for (var i = 1; i < 1000; i++)
                    window.KeyTextInput("a");
                state.memory.Count.Should().Be(before);
                window.GetVisualDescendants().OfType<VBTextBox>().Single().Text.Should().Be(new string('d', 1000));
            });

        run.Errors.Should().BeEmpty();
    }

    // #8405's Validate and MonthView rows. B and A both see the Cancel left by their predecessor.
    [AvaloniaTheory]
    [InlineData("", false, false, false)]
    [InlineData("form", true, true, true)]
    [InlineData("B", false, true, true)]
    [InlineData("A", false, false, true)]
    [InlineData("form B", true, false, false)]
    [InlineData("form A", true, true, false)]
    public async Task Validate_and_ValidateControls_use_the_last_Cancel(string changes, bool bSees, bool aSees, bool cancel)
    {
        var run = await Run(ShowPair + """
            
            On Error Resume Next
            Form1.ValidateControls
            Debug.Print "error " & Err.Number
            """, Form(Block("TextBox", "Control1") + Block("CommandButton", "Other", 1), $"""
            Private Sub Control1_Validate(Cancel As Boolean)
                Debug.Print "form " & Cancel
                {(changes.Contains("form", StringComparison.Ordinal) ? "Cancel = True" : "")}
            End Sub
            Private Sub Other_Click()
                Debug.Print "clicked"
            End Sub
            """), Listener("TextBox", $"""
            Private Sub watched_Validate(Cancel As Boolean)
                Debug.Print Label & " " & Cancel
                {ChangeCancel(changes)}
            End Sub
            """), window =>
            {
                var button = window.GetVisualDescendants().OfType<VBCommandButton>().Single();
                Click(window, button);
                (cancel ? window.GetVisualDescendants().OfType<VBTextBox>().Single().IsFocused : button.IsFocused).Should().BeTrue();
            });

        run.Errors.Should().BeEmpty();
        var events = new[] { "form False", "B " + bSees, "A " + aSees };
        var expected = events.Append(cancel ? "error 380" : "error 0").Concat(events);
        run.Printed.Should().Equal(cancel ? expected : expected.Append("clicked"));
    }

    [AvaloniaTheory]
    [InlineData("", false, false, false)]
    [InlineData("form", true, true, true)]
    [InlineData("B", false, true, true)]
    [InlineData("A", false, false, true)]
    [InlineData("form B", true, false, false)]
    [InlineData("form A", true, true, false)]
    public async Task MonthView_uses_the_last_Cancel_and_DateClick_reaches_all(string changes, bool bSees, bool aSees, bool cancel)
    {
        var run = await Run(Pair + """
            
            Form1.Show
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Form1.Control1.Value = #6/4/2001#
            """, Form("""
            Begin MSComCtl2.MonthView Control1
                Left = 120
                Top = 120
                Width = 2700
                Height = 2370
                CurrentDate = 37046
                MultiSelect = -1
            End
            """, $"""
            Private Sub Control1_SelChange(ByVal StartDate As Date, ByVal EndDate As Date, Cancel As Boolean)
                Debug.Print "form " & CBool(Cancel)
                {(changes.Contains("form", StringComparison.Ordinal) ? "Cancel = True" : "")}
            End Sub
            Private Sub Control1_DateClick(DateClicked As Date)
                Debug.Print "form date"
            End Sub
            """), Listener("MonthView", $"""
            Private Sub watched_SelChange(ByVal StartDate As Date, ByVal EndDate As Date, Cancel As Boolean)
                Debug.Print Label & " " & CBool(Cancel)
                {ChangeCancel(changes)}
            End Sub
            Private Sub watched_DateClick(DateClicked As Date)
                Debug.Print Label & " date"
            End Sub
            """), window =>
            {
                var calendar = window.GetVisualDescendants().OfType<VBMonthView>().Single();
                var point = new Point((30 % 7 + .5) * calendar.Bounds.Width / 7, (2 + 30 / 7 + .5) * calendar.Bounds.Height / 8);
                Click(window, calendar, point);
                calendar.TryGetProperty("SelStart", out var start);
                start.Should().Be(new Vb6Value(VbDate.FromDateTime(new DateTime(2001, 6, cancel ? 4 : 26))));
            });

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form False", "B " + bSees, "A " + aSees, "form date", "B date", "A date");
    }


    [AvaloniaFact]
    public async Task TreeView_commits_the_label_left_by_the_last_handler()
    {
        var run = await Run(Pair + """
            
            Form1.Show
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Form1.Control1.Nodes.Add , , "n", "old"
            Set Form1.Control1.SelectedItem = Form1.Control1.Nodes(1)
            Form1.Control1.StartLabelEdit
            """, Form("""
            Begin MSComctlLib.TreeView Control1
                Width = 2700
                Height = 2370
                LabelEdit = 0
            End
            """, """
            Private Sub Control1_AfterLabelEdit(Cancel As Integer, NewString As String)
                Debug.Print "form " & NewString
                NewString = NewString & "form"
            End Sub
            """), Listener("TreeView", """
            Private Sub watched_AfterLabelEdit(Cancel As Integer, NewString As String)
                Debug.Print Label & " " & NewString
                NewString = NewString & Label
            End Sub
            """), window =>
            {
                var tree = window.GetVisualDescendants().OfType<VBTreeView>().Single();
                var editor = tree.GetVisualDescendants().OfType<TextBox>().Single();
                editor.Text = "x";
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                Dispatcher.UIThread.RunJobs();
                tree.Nodes.SelectedItem!.Text.Should().Be("xformBA");
            });

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form x", "B xform", "A xformB");
    }

    [AvaloniaFact]
    public async Task PictureBox_mouse_events_pass_all_four_ByRef_values()
    {
        var run = await Run(Pair + """
            
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Form1.Show
            """, Form(Block("PictureBox", "Control1", extra: "BorderStyle = 0"), MouseHandlers("Control1", "\"form\"")),
            Listener("PictureBox", MouseHandlers("watched", "Label")), window =>
            {
                var picture = window.GetVisualDescendants().OfType<VBPictureBox>().Single();
                var point = picture.ChildHost!.TranslatePoint(new Point(8, 8), window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseMove(point, RawInputModifiers.LeftMouseButton);
                window.MouseUp(point, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
            });

        run.Errors.Should().BeEmpty();
        foreach (var ev in new[] { "MouseDown", "MouseMove", "MouseUp" })
            run.Printed.Where(line => line.StartsWith(ev + " ", StringComparison.Ordinal)).Should()
                .ContainInOrder($"{ev} form 1,0,120,120", $"{ev} B 2,1,135,135", $"{ev} A 3,2,150,150");
    }

    private static string MouseHandlers(string control, string who) => string.Join("\n",
        new[] { "MouseDown", "MouseMove", "MouseUp" }.Select(ev => $"""
            Private Sub {control}_{ev}(Button As Integer, Shift As Integer, X As Single, Y As Single)
                Debug.Print "{ev} " & {who} & " " & Button & "," & Shift & "," & X & "," & Y
                Button = Button + 1: Shift = Shift + 1: X = X + 15: Y = Y + 15
            End Sub
            """));

    [AvaloniaTheory]
    [InlineData("form")]
    [InlineData("B")]
    [InlineData("A")]
    public async Task Click_raised_during_DoEvents_runs_its_whole_handler_chain(string busy)
    {
        var run = await Run(Pair + """
            
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Form1.Show
            """, Form(Block("CommandButton", "Control1"), """
            Private Sub Control1_Click()
                Hear "form"
            End Sub
            """), Listener("CommandButton", """
            Private Sub watched_Click()
                Hear Label
            End Sub
            """), window =>
            {
                var button = window.GetVisualDescendants().OfType<VBCommandButton>().Single();
                var mouse = RawMouse(window);
                var at = button.TranslatePoint(new Point(8, 8), window)!.Value;
                void PressAndRelease()
                {
                    mouse(RawPointerEventType.LeftButtonDown, at);
                    mouse(RawPointerEventType.LeftButtonUp, at);
                }
                var frame = new DispatcherFrame();
                var sent = false;
                void DuringClick(string line)
                {
                    if (line == "busy")
                        InDoEvents(window, 20, () =>
                        {
                            sent = true;
                            PressAndRelease();
                        });
                    if (line == "done")
                        frame.Continue = false;
                }
                VBDebugConsole.Output += DuringClick;
                try
                {
                    PressAndRelease();
                    FinishFrame(frame);
                    sent.Should().BeTrue();
                }
                finally { VBDebugConsole.Output -= DuringClick; }
            }, module: BusyHandlers(busy, nested: 3));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(WithNestedEvent(busy, ["form", "B", "A"]));
    }

    [AvaloniaTheory]
    [InlineData("form")]
    [InlineData("B")]
    [InlineData("A")]
    public async Task Timer_does_not_tick_again_while_any_of_its_handlers_is_in_DoEvents(string busy)
    {
        var run = await Run(Pair + """
            
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Form1.Show
            Form1.Control1.Enabled = True
            """, Form(Block("Timer", "Control1", extra: "Interval = 50\nEnabled = 0"), """
            Private seen As Integer
            Private Sub Control1_Timer()
                seen = seen + 1
                Hear "form"
                If seen = 2 Then Control1.Enabled = False
            End Sub
            """), Listener("Timer", """
            Private Sub watched_Timer()
                Hear Label
            End Sub
            """), _ =>
            {
                var frame = new DispatcherFrame();
                var last = 0;
                void ExitAfterTwoTicks(string line)
                {
                    if (line == "A" && ++last == 2)
                        frame.Continue = false;
                }
                VBDebugConsole.Output += ExitAfterTwoTicks;
                try
                {
                    using var timeout = DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromSeconds(8));
                    Dispatcher.UIThread.PushFrame(frame);
                }
                finally { VBDebugConsole.Output -= ExitAfterTwoTicks; }
            }, module: BusyHandlers(busy));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(WithNestedEvent(busy, []).Concat(["form", "B", "A"]));
    }

    [AvaloniaTheory]
    [InlineData("form")]
    [InlineData("B")]
    [InlineData("A")]
    public async Task Mouse_moves_enter_DoEvents_whole_and_the_first_move_keeps_its_coordinates(string busy)
    {
        var run = await Run(Pair + """
            
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Form1.Show
            """, Form(Block("PictureBox", "Control1", extra: "BorderStyle = 0"), """
            Private Sub Control1_MouseMove(Button As Integer, Shift As Integer, X As Single, Y As Single)
                Hear "form", X
            End Sub
            """), Listener("PictureBox", """
            Private Sub watched_MouseMove(Button As Integer, Shift As Integer, X As Single, Y As Single)
                Hear Label, X
            End Sub
            """), window =>
            {
                var picture = window.GetVisualDescendants().OfType<VBPictureBox>().Single();
                var mouse = RawMouse(window);
                void Move(int at) => mouse(RawPointerEventType.Move, picture.ChildHost!.TranslatePoint(new Point(at, 8), window)!.Value);
                var frame = new DispatcherFrame();
                var during = 0;
                void DuringMove(string line)
                {
                    if (line == "busy")
                        InDoEvents(window, 60, () => NestedMove(16));
                    if (line == "A 240")
                        InDoEvents(window, 60, () => NestedMove(24));
                    if (line == "done")
                        frame.Continue = false;
                }
                VBDebugConsole.Output += DuringMove;
                try
                {
                    Move(8);
                    FinishFrame(frame);
                    during.Should().Be(2);
                }
                finally { VBDebugConsole.Output -= DuringMove; }

                void NestedMove(int at)
                {
                    during++;
                    Move(at);
                }
            }, module: BusyHandlers(busy, mouse: true, nested: 6));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(WithNestedEvent(busy, ["form 240", "B 240", "A 240", "form 360", "B 360", "A 360"], " 120"));
    }

    // Busy in DoEvents until that many handlers have run meanwhile, or for 300 ms where none may.
    private static string BusyHandlers(string busy, bool mouse = false, int nested = 0) => $"""
        Private entered As Boolean, nested As Integer
        Public Sub Hear(ByVal who As String{(mouse ? ", ByVal X As Single" : "")})
            Debug.Print who{(mouse ? " & \" \" & X" : "")}
            If entered Then nested = nested + 1
            If who = "{busy}" And Not entered Then
                entered = True
                Debug.Print "busy"
                Dim since As Single
                since = Timer
                Do
                    DoEvents
                Loop Until Timer < since Or Timer - since >= {(nested == 0 ? "0.3" : $"6 Or nested = {nested}")}
                Debug.Print "done"
            End If
        End Sub
        """;

    // Once the busy handler is in DoEvents: the timer can also come while the program has given the thread back between two statements.
    private static void InDoEvents(VBFormRuntime window, int after, Action act, int tries = 200) => DispatcherTimer.RunOnce(() =>
    {
        if (window.Context.Events.IsInDoEvents)
            act();
        else if (tries > 0)
            InDoEvents(window, 1, act, tries - 1);
    }, TimeSpan.FromMilliseconds(after));

    // A press finds its control only once a frame has been drawn, and the raw mouse below doesn't wait for one.
    private static void WaitForAFrame(VBFormRuntime window)
    {
        window.UpdateLayout();
        if (window.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => VBProps.GetName(c) == "Control1" && c.IsEffectivelyVisible) is not { } control
            || control.TranslatePoint(new Point(8, 8), window) is not { } at)
            return;
        for (var i = 0; i < 500 && !(window.InputHitTest(at) is Visual hit && (ReferenceEquals(hit, control) || control.IsVisualAncestorOf(hit))); i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(1);
        }
    }

    private static void FinishFrame(DispatcherFrame frame)
    {
        if (frame.Continue)
        {
            using var timeout = DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromSeconds(8));
            Dispatcher.UIThread.PushFrame(frame);
        }
        Dispatcher.UIThread.RunJobs();
    }

    // The headless mouse helpers drain the dispatcher before sending input, which can finish the DoEvents loop first.
    // Send at the platform callback instead, retaining Avalonia's hit testing, capture and routed events (#2666).
    private static Action<RawPointerEventType, Point> RawMouse(VBFormRuntime window)
    {
        var device = typeof(MouseDevice).GetConstructors().Single().Invoke(
            [new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true)]);
        var root = typeof(TopLevel).GetProperty("InputRoot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window);
        var input = (Action<RawInputEventArgs>)typeof(Avalonia.Platform.ITopLevelImpl).GetProperty("Input")!
            .GetValue(window.PlatformImpl)!;
        var constructor = typeof(RawPointerEventArgs).GetConstructors().Single(c =>
            c.GetParameters() is [_, _, _, _, { ParameterType: var p }, _] && p == typeof(Point));
        return (kind, at) => input((RawInputEventArgs)constructor.Invoke(
            [device, (ulong)Environment.TickCount64, root, kind, at, RawInputModifiers.None]));
    }

    private static IEnumerable<string> WithNestedEvent(string busy, string[] nested, string suffix = "")
    {
        foreach (var who in new[] { "form", "B", "A" })
        {
            yield return who + suffix;
            if (who != busy) continue;
            yield return "busy";
            foreach (var line in nested)
                yield return line;
            yield return "done";
        }
    }


    [AvaloniaFact]
    public async Task An_unloaded_form_can_hear_another_forms_TextBox()
    {
        var run = await Run("""
            Dim g As Form2
            Set g = New Form2
            Load Form1
            Set g.Watched = Form1.Control1
            Form1.Control1.Text = "one"
            Unload Form1
            """, Form(Block("TextBox", "Control1"), """
            Private Sub Control1_Change()
                Debug.Print "own"
            End Sub
            """), "", otherForm: """
            VERSION 5.00
            Begin VB.Form Form2
            End
            Attribute VB_Name = "Form2"
            Public WithEvents Watched As TextBox
            Private Sub Form_Load()
                Debug.Print "loaded"
            End Sub
            Private Sub Watched_Change()
                Debug.Print "G"
            End Sub
            """);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("own", "G");
    }

    [AvaloniaFact]
    public async Task KeyPreview_precedes_the_controls_handlers()
    {
        var run = await Run(ShowPair + "\nForm1.KeyPreview = True", Form(Block("TextBox", "Control1"), """
            Private Sub Form_KeyPress(KeyAscii As Integer)
                Debug.Print "preview " & KeyAscii
            End Sub
            Private Sub Control1_KeyPress(KeyAscii As Integer)
                Debug.Print "form " & KeyAscii
                KeyAscii = KeyAscii + 1
            End Sub
            """), Listener("TextBox", """
            Private Sub watched_KeyPress(KeyAscii As Integer)
                Debug.Print Label & " " & KeyAscii
                KeyAscii = KeyAscii + 1
            End Sub
            """), window => window.KeyTextInput("a"));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("preview 97", "form 97", "B 98", "A 99");
    }

    [AvaloniaFact]
    public async Task RichTextBox_uses_the_KeyCode_left_by_the_last_listener()
    {
        var run = await Run(ShowPair, Form(Block("RichTextBox", "Control1", library: "RichTextLib"), """
            Private Sub Control1_KeyDown(KeyCode As Integer, Shift As Integer)
                Debug.Print "form " & KeyCode & "," & Shift
                KeyCode = KeyCode + 1: Shift = Shift + 1
            End Sub
            Private Sub Control1_KeyPress(KeyAscii As Integer)
                Debug.Print "press " & KeyAscii
            End Sub
            """), Listener("RichTextBox", """
            Private Sub watched_KeyDown(KeyCode As Integer, Shift As Integer)
                Debug.Print Label & " " & KeyCode & "," & Shift
                KeyCode = KeyCode + 1: Shift = Shift + 1
            End Sub
            """), window =>
            {
                window.KeyPress(Key.A, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyRelease(Key.A, RawInputModifiers.None, PhysicalKey.None, null);
            });

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form 65,0", "B 66,1", "A 67,2", "press 100");
    }

    // Measured for an object's event and a form's (#8018): it lets go of what it listens to only once its Terminate is through.
    [AvaloniaFact]
    public async Task A_class_hears_the_control_in_its_own_Class_Terminate()
    {
        var run = await Run("""
            Set a = New Listener
            a.Label = "A"
            a.Watch Form1.Control1
            Set a = Nothing
            Form1.Control1.Text = "after"
            Unload Form1
            """, Form(Block("TextBox", "Control1")), Listener("TextBox", TextChange + "\n" + """
            Private Sub Class_Terminate()
                watched.Text = "bye"
                Debug.Print "ends"
            End Sub
            """));

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("A", "ends");
    }

    // From here on: oracle/extents, "The form unloaded meanwhile, menus, a UserControl, an ImageCombo, more keys, and a modal form".
    private const string ClickPair = "Private Sub watched_Click()\nDebug.Print Label\nIf Leaves = Label Then Unload Form1\nEnd Sub\n";

    [AvaloniaTheory]
    [InlineData("form")]
    [InlineData("B")]
    [InlineData("A")]
    public async Task Everybody_hears_the_Click_whose_handler_unloads_the_form(string leaves)
    {
        var run = await Run($"""
            {Pair}
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Leaves = "{leaves}"
            Form1.Show
            Form1.Control1.Value = True
            Debug.Print "loaded " & Forms.Count
            """, Form(Block("CommandButton", "Control1"), "Private Sub Control1_Click()\nDebug.Print \"form\"\nIf Leaves = \"form\" Then Unload Me\nEnd Sub\n"),
            Listener("CommandButton", ClickPair), module: "Public Leaves As String");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form", "B", "A", "loaded 0");
    }

    [AvaloniaTheory]
    [InlineData("form")]
    [InlineData("B")]
    [InlineData("A")]
    public async Task Everybody_goes_on_hearing_the_form_once_it_has_been_loaded_again(string leaves)
    {
        const string again = "Then\nLeaves = \"\"\nUnload Form1\nLoad Form1\nEnd If\nEnd Sub\n";
        var run = await Run($"""
            {Pair}
            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Leaves = "{leaves}"
            Form1.Show
            Form1.Control1.Value = True
            Debug.Print "again"
            Form1.Show
            Form1.Control1.Value = True
            Set b = Nothing
            Form1.Control1.Value = True
            a.Watch Nothing
            Form1.Control1.Value = True
            Unload Form1
            """, Form(Block("CommandButton", "Control1"), "Private Sub Control1_Click()\nDebug.Print \"form\"\nIf Leaves = \"form\" " + again),
            Listener("CommandButton", "Private Sub watched_Click()\nDebug.Print Label\nIf Leaves = Label " + again), module: "Public Leaves As String");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form", "B", "A", "again", "form", "B", "A", "form", "A", "form");
    }

    [AvaloniaFact]
    public async Task Everybody_hears_a_real_click_whose_handler_unloads_the_form()
    {
        var run = await Run(Pair + "\na.Watch Form1.Control1\nb.Watch Form1.Control1\nLeaves = \"form\"\nForm1.Show",
            Form(Block("CommandButton", "Control1"), "Private Sub Control1_Click()\nDebug.Print \"form\"\nIf Leaves = \"form\" Then Unload Me\nEnd Sub\n"),
            Listener("CommandButton", ClickPair), window => Click(window, window.GetVisualDescendants().OfType<VBCommandButton>().Single()),
            module: "Public Leaves As String");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form", "B", "A");
    }

    [AvaloniaFact]
    public async Task A_menu_is_heard_as_it_opens_and_when_an_item_is_chosen_also_by_its_shortcut()
    {
        const string menu = "Begin VB.Menu mnuFile\nCaption = \"&File\"\nBegin VB.Menu mnuOpen\nCaption = \"&Open\"\nShortcut = ^O\nEnd\nEnd\n";
        var run = await Run(Pair + """

            a.Watch Form1.mnuOpen
            b.Watch Form1.mnuOpen
            Set f = New Listener: f.Label = "F": f.Watch Form1.mnuFile
            Form1.Show
            """, Form(menu, "Private Sub mnuFile_Click()\nDebug.Print \"file\"\nEnd Sub\nPrivate Sub mnuOpen_Click()\nDebug.Print \"open\"\nEnd Sub\n"),
            Listener("Menu", "Private Sub watched_Click()\nDebug.Print Label\nEnd Sub\n"), window =>
            {
                window.KeyPress(Key.O, RawInputModifiers.Control, PhysicalKey.None, null);
                window.KeyRelease(Key.O, RawInputModifiers.Control, PhysicalKey.None, null);
                Dispatcher.UIThread.RunJobs();
            }, module: "Private f As Listener");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("file", "F", "open", "B", "A");
    }

    // The form's own first, and then in the order they were set: the other way round than for a control's event.
    [AvaloniaFact]
    public async Task What_a_UserControl_raises_itself_goes_round_in_the_order_the_listeners_were_set()
    {
        const string heard = "Private Sub watched_Ping(n As Long)\nn = n + 1\nDebug.Print Label & \" \" & n\nEnd Sub\nPrivate Sub watched_GotFocus()\nDebug.Print \"never\"\nEnd Sub\n";
        var run = await Run(Pair + """

            a.Watch Form1.Control1
            b.Watch Form1.Control1
            Load Form2
            Set Form2.Watched = Form1.Control1
            Form1.Control1.Raise
            a.Watch Nothing
            a.Watch Form1.Control1
            Form1.Control1.Raise
            Set b = Nothing
            Set Form2.Watched = Nothing
            Form1.Control1.Raise
            Unload Form2
            Unload Form1
            """, Form(Block("U1", "Control1", library: "P"), "Private Sub Control1_Ping(n As Long)\nn = n + 1\nDebug.Print \"form \" & n\nEnd Sub\n"),
            Listener("U1", heard),
            otherForm: "VERSION 5.00\nBegin VB.Form Form2\nEnd\nAttribute VB_Name = \"Form2\"\nPublic WithEvents Watched As U1\nPrivate Label As String\n"
                + "Private Sub Form_Load()\nLabel = \"other\"\nEnd Sub\n" + heard,
            userControl: "Public Event Ping(n As Long)\nPublic Sub Raise()\nDim n As Long\nRaiseEvent Ping(n)\nDebug.Print \"back \" & n\nEnd Sub\n");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("form 1", "A 2", "B 3", "other 4", "back 4", "form 1", "B 2", "other 3", "A 4", "back 4", "form 1", "A 2", "back 2");
    }

    [AvaloniaTheory]
    [InlineData("form")]
    [InlineData("A")]
    public async Task A_form_shown_modal_by_a_listener_belongs_to_the_controls_form_and_the_next_one_waits_for_it(string shows)
    {
        object? owner = null;
        VBFormRuntime? form1 = null;
        const string show = "Load Form2\nForm2.Show vbModal\nDebug.Print \"closed\"\n";
        var run = await Run(Pair + "\na.Watch Form1.Control1\nb.Watch Form1.Control1\nForm1.Show",
            Form(Block("CommandButton", "Control1"), "Private Sub Control1_Click()\nDebug.Print \"form\"\n" + (shows == "form" ? show : "") + "End Sub\n"),
            Listener("CommandButton", "Private Sub watched_Click()\nDebug.Print Label\n" + (shows == "form" ? "" : "If Label = \"A\" Then\n" + show + "End If\n") + "End Sub\n"),
            window =>
            {
                form1 = window;
                var frame = new DispatcherFrame();
                void Closed(string line)
                {
                    if (line == (shows == "form" ? "A" : "closed"))
                        frame.Continue = false;
                }
                VBDebugConsole.Output += Closed;
                try
                {
                    Click(window, window.GetVisualDescendants().OfType<VBCommandButton>().Single());
                    FinishFrame(frame);
                }
                finally { VBDebugConsole.Output -= Closed; }
            },
            otherForm: "VERSION 5.00\nBegin VB.Form Form2\nBegin VB.Timer Timer1\nInterval = 30\nEnd\nEnd\nAttribute VB_Name = \"Form2\"\nPrivate Sub Timer1_Timer()\nUnload Me\nEnd Sub\n",
            opened: window => window.Opened += (_, _) => owner = window.Owner);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(shows == "form" ? ["form", "closed", "B", "A"] : ["form", "B", "A", "closed"]);
        owner.Should().BeSameAs(form1);
    }

    private static string ChangeCancel(string changes) => string.Join("\n", new[] { "B", "A" }
        .Where(changes.Contains).Select(who => $"If Label = \"{who}\" Then Cancel = {(changes.Contains("form", StringComparison.Ordinal) ? "False" : "True")}"));

    private static void Click(VBFormRuntime window, Control control, Point? at = null)
    {
        var where = control.TranslatePoint(at ?? new Point(8, 8), window)!.Value;
        window.MouseDown(where, MouseButton.Left);
        window.MouseUp(where, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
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

    private static string Block(string kind, string name, int tab = 0, string extra = "", string library = "VB") => $"""
        Begin {library}.{kind} {name}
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

    private static async Task<Result> Run(string main, string form, string listener, Action<VBFormRuntime>? input = null, string module = "", string? otherForm = null, string? userControl = null, Action<VBFormRuntime>? opened = null)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        Dictionary<string, ComponentBaseClass>? controls = null;
        if (userControl is not null)
        {
            var definition = new FormDeserializer().Deserialize(project,
                "VERSION 5.00\r\nBegin VB.UserControl U1\r\nClientWidth = 600\r\nEnd\r\nAttribute VB_Name = \"U1\"\r\n", new Sink())!;
            var control = new ModuleDefinition(project, "U1", ModuleKind.UserControl);
            control.UpdateCode("Attribute VB_Name = \"U1\"\r\n" + userControl.ReplaceLineEndings("\r\n"));
            control.UpdateFormPart(definition);
            project.AddModule(control);
            controls = new() { ["P.U1"] = UserControlComponentClass.ForModule("P.U1", definition, new Dictionary<string, ComponentBaseClass>()) };
        }
        project.AddForm(new FormDeserializer().Deserialize(project, form.ReplaceLineEndings("\r\n"), new Sink(), extraComponents: controls)!);
        if (otherForm is not null)
            project.AddForm(new FormDeserializer().Deserialize(project, otherForm.ReplaceLineEndings("\r\n"), new Sink())!);
        AddModule("Listener", ModuleKind.ClassModule, listener);
        AddModule("Module1", ModuleKind.StandardModule, $"""
            Private a As Listener
            Private b As Listener
            {module}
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
            definition =>
            {
                var made = (VBFormRuntime)VBLoader.OpenWindow(definition);
                opened?.Invoke(made);
                return window = made;
            });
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
                    if (result.Errors.Count == 0)
                    {
                        window!.IsVisible.Should().BeTrue();
                        WaitForAFrame(window);
                        input(window);
                    }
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
