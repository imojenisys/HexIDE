using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 real input in docs/vb6-fidelity-oracle/in-box-controls-the-dtpicker.md and #1094's 30 December rows.
public class DTPickerInputTests
{
    [AvaloniaTheory]
    [InlineData("MM/dd/yyyy", "2001-01-31 10:20:30", Key.Up, "2001-01-01 10:20:30")]
    [InlineData("dd", "2001-01-01 10:20:30", Key.Subtract, "2001-01-31 10:20:30")]
    [InlineData("dddd", "2001-02-03 10:20:30", Key.Home, "2001-02-01 10:20:30")]
    [InlineData("ddd", "2001-02-03 10:20:30", Key.End, "2001-02-28 10:20:30")]
    [InlineData("MM", "2001-12-03 10:20:30", Key.Add, "2001-01-03 10:20:30")]
    [InlineData("MMMM", "2001-01-31 10:20:30", Key.Up, "2001-02-28 10:20:30")]
    [InlineData("MMM", "2001-02-03 10:20:30", Key.Home, "2001-01-03 10:20:30")]
    [InlineData("M", "2001-02-03 10:20:30", Key.End, "2001-12-03 10:20:30")]
    [InlineData("yyyy", "2000-02-29 10:20:30", Key.Up, "2001-02-28 10:20:30")]
    [InlineData("yy", "2001-02-03 10:20:30", Key.Home, "1753-02-03 10:20:30")]
    [InlineData("yyyy", "2001-02-03 10:20:30", Key.End, "9999-02-03 10:20:30")]
    [InlineData("HH", "2001-02-03 23:20:30", Key.Up, "2001-02-03 00:20:30")]
    [InlineData("hh", "2001-02-03 00:20:30", Key.Down, "2001-02-03 23:20:30")]
    [InlineData("h", "2001-02-03 10:20:30", Key.Home, "2001-02-03 00:20:30")]
    [InlineData("H", "2001-02-03 10:20:30", Key.End, "2001-02-03 23:20:30")]
    [InlineData("mm", "2001-02-03 10:59:30", Key.Up, "2001-02-03 10:00:30")]
    [InlineData("m", "2001-02-03 10:20:30", Key.Home, "2001-02-03 10:00:30")]
    [InlineData("ss", "2001-02-03 10:20:00", Key.Down, "2001-02-03 10:20:59")]
    [InlineData("s", "2001-02-03 10:20:30", Key.End, "2001-02-03 10:20:59")]
    [InlineData("tt", "2001-02-03 10:20:30", Key.Up, "2001-02-03 22:20:30")]
    [InlineData("t", "2001-02-03 10:20:30", Key.Home, "2001-02-03 00:20:30")]
    [InlineData("tt", "2001-02-03 10:20:30", Key.End, "2001-02-03 23:20:30")]
    public void Field_steps_wrap_or_take_the_named_end(string format, string before, Key key, string after)
    {
        using var run = Start(format, before);
        run.Tab();
        if (!format.Contains('d') || format is "ddd" or "dddd")
            Send(run, Key.Right);
        Send(run, key);
        Date(Picker(run)).Should().Be(Parse(after));
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData("MM", "123", Key.Enter, "2001-12-03 10:20:30")]
    [InlineData("MM", "13", Key.Enter, "2001-02-03 10:20:30")]
    [InlineData("dd", "31", Key.Enter, "2001-02-03 10:20:30")]
    [InlineData("dd", "9", Key.Escape, "2001-02-03 10:20:30")]
    [InlineData("dd", "9", Key.Up, "2001-02-10 10:20:30")]
    [InlineData("dd", "9", Key.Down, "2001-02-08 10:20:30")]
    [InlineData("dd", "9", Key.Right, "2001-02-09 10:20:30")]
    [InlineData("dd", "9", Key.Left, "2001-02-09 10:20:30")]
    [InlineData("dd", "9", Key.Home, "2001-02-01 10:20:30")]
    [InlineData("dd", "9", Key.End, "2001-02-28 10:20:30")]
    [InlineData("dd", "9", Key.Tab, "2001-02-09 10:20:30")]
    [InlineData("MM", "1 ;q2", Key.Enter, "2001-12-03 10:20:30")]
    [InlineData("HH", "25", Key.Enter, "2001-02-03 10:20:30")]
    [InlineData("hh", "23", Key.Enter, "2001-02-03 23:20:30")]
    [InlineData("mm", "59", Key.Enter, "2001-02-03 10:59:30")]
    [InlineData("ss", "06", Key.Enter, "2001-02-03 10:20:06")]
    [InlineData("yyyy", "5", Key.Enter, "2005-02-03 10:20:30")]
    [InlineData("yyyy", "0", Key.Enter, "2000-02-03 10:20:30")]
    [InlineData("yyyy", "49", Key.Enter, "2049-02-03 10:20:30")]
    [InlineData("yyyy", "50", Key.Enter, "1950-02-03 10:20:30")]
    [InlineData("yyyy", "99", Key.Enter, "1999-02-03 10:20:30")]
    [InlineData("yyyy", "200", Key.Enter, "2001-02-03 10:20:30")]
    [InlineData("yyyy", "1600", Key.Enter, "2001-02-03 10:20:30")]
    [InlineData("yyyy", "20265", Key.Enter, "2026-02-03 10:20:30")]
    public void Digits_wait_and_only_a_valid_value_commits(string format, string digits, Key commit, string after)
    {
        using var run = Start(format);
        run.Tab();
        Picker(run).IsFocused.Should().BeTrue();
        if (!format.Contains('d'))
            Send(run, Key.Right);
        foreach (var digit in digits)
            run.Window.KeyTextInput(digit.ToString());
        OptionTabStopTests.Pump();
        Date(Picker(run)).Should().Be(Initial);
        Send(run, commit);
        Date(Picker(run)).Should().Be(Parse(after));
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData("2001-02-03 22:20:30", "hh", "5", "2001-02-03 17:20:30")]
    [InlineData("2001-02-03 12:20:30", "hh", "5", "2001-02-03 05:20:30")]
    [InlineData("2001-01-31 10:20:30", "MM", "2", "2001-02-28 10:20:30")]
    [InlineData("2001-02-03 10:20:30", "tt", "P", "2001-02-03 22:20:30")]
    [InlineData("2001-02-03 22:20:30", "t", "A", "2001-02-03 10:20:30")]
    public void Text_in_a_selected_field_uses_its_own_rule(string before, string format, string text, string after)
    {
        using var run = Start(format, before);
        run.Tab();
        Send(run, Key.Right);
        run.Window.KeyTextInput(text);
        Send(run, Key.Enter);
        Date(Picker(run)).Should().Be(Parse(after));
    }

    [AvaloniaTheory]
    [InlineData("/", Key.OemQuestion)]
    [InlineData(".", Key.OemPeriod)]
    [InlineData("-", Key.OemMinus)]
    [InlineData(",", Key.OemComma)]
    [InlineData("/", Key.Divide)]
    [InlineData(".", Key.Decimal)]
    public void Separators_commit_and_advance(string text, Key key)
    {
        using var run = Start("dd/MM/yyyy");
        run.Tab();
        run.Window.KeyTextInput("1");
        Send(run, key, text);
        Date(Picker(run)).Should().Be(Parse("2001-02-01 10:20:30"));
        run.Window.KeyTextInput("1");
        Send(run, Key.Enter);
        Date(Picker(run)).Should().Be(Parse("2001-01-01 10:20:30"));
    }

    [AvaloniaFact]
    public async Task Digits_commit_on_the_dispatcher_after_two_seconds()
    {
        using var run = Start("dd");
        run.Tab();
        run.Window.KeyTextInput("1");
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        run.Window.KeyTextInput("2");
        await Task.Delay(1250, TestContext.Current.CancellationToken);
        Date(Picker(run)).Should().Be(Initial);
        await Task.Delay(950, TestContext.Current.CancellationToken);
        Date(Picker(run)).Should().Be(Parse("2001-02-12 10:20:30"));
    }

    [AvaloniaFact]
    public void Clicking_a_field_focuses_between_the_mouse_events_and_keys_raise_change_between_down_and_up()
    {
        using var run = Start("dd/MM/yyyy");
        Click(run, new Point(6, 8));
        run.Printed.Should().Equal("MouseDown1", "GotFocus", "MouseUp1", "Click");
        run.Printed.Clear();
        Send(run, Key.Up);
        run.Printed.Should().Equal("Down38:0", "Change4", "Up38:0");
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void Range_keys_clamp_with_time_and_raise_change_at_the_bound()
    {
        using var run = Start("dd");
        run.Tab();
        var picker = Picker(run);
        SetDate(picker, "MaxDate", Parse("2001-02-05 09:20:30"));
        run.Printed.Clear();
        Send(run, Key.End);
        Send(run, Key.Up);
        Date(picker).Should().Be(Parse("2001-02-05 09:20:30"));
        run.Printed.Where(entry => entry.StartsWith("Change")).Should().Equal("Change5", "Change5");
    }

    [AvaloniaTheory]
    [InlineData(Key.Left, "2001-02-02 10:20:30")]
    [InlineData(Key.Right, "2001-02-04 10:20:30")]
    [InlineData(Key.Up, "2001-01-27 10:20:30")]
    [InlineData(Key.Down, "2001-02-10 10:20:30")]
    [InlineData(Key.PageUp, "2001-01-03 10:20:30")]
    [InlineData(Key.PageDown, "2001-03-03 10:20:30")]
    [InlineData(Key.Home, "2001-02-01 10:20:30")]
    [InlineData(Key.End, "2001-02-28 10:20:30")]
    public void Calendar_navigation_changes_immediately_and_escape_restores_without_change(Key key, string after)
    {
        using var run = Start("dd");
        run.Tab();
        run.Printed.Clear();
        Send(run, Key.F4);
        run.Printed.Should().Equal("Down115:0", "DropDown");
        run.Printed.Clear();
        Send(run, key);
        Date(Picker(run)).Should().Be(Parse(after));
        run.Printed.Should().ContainSingle().Which.Should().StartWith("Change");
        run.Printed.Clear();
        Send(run, Key.Escape);
        Date(Picker(run)).Should().Be(Initial);
        run.Printed.Should().Equal("CloseUp3", "Up27:0");
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData("dd/MM/yyyy", 0, false, "2001-02-04 10:20:30")]
    [InlineData("dd/MM/yyyy", 0, true, "2001-02-04 10:20:30")]
    [InlineData("dd/MM/yyyy", 1, false, "2001-03-03 10:20:30")]
    [InlineData("dd/MM/yyyy", 1, true, "2001-03-03 10:20:30")]
    [InlineData("dd/MM/yyyy", 2, false, "2002-02-03 10:20:30")]
    [InlineData("dd/MM/yyyy", 2, true, "2002-02-03 10:20:30")]
    [InlineData("HH:mm:ss", 0, false, "2001-02-03 11:20:30")]
    [InlineData("HH:mm:ss", 0, true, "2001-02-03 11:20:30")]
    [InlineData("HH:mm:ss", 1, false, "2001-02-03 10:21:30")]
    [InlineData("HH:mm:ss", 1, true, "2001-02-03 10:21:30")]
    [InlineData("HH:mm:ss", 2, false, "2001-02-03 10:20:31")]
    [InlineData("HH:mm:ss", 2, true, "2001-02-03 10:20:31")]
    [InlineData("dd dddd", 1, true, "2001-02-04 10:20:30")]
    public void The_first_and_last_pixel_of_each_field_select_it(string format, int index, bool last, string expected)
    {
        using var run = Start(format);
        run.Window.SetRenderScaling(1.5);
        OptionTabStopTests.Pump();
        var field = Picker(run).TextFields(VbLocale.Current, text => Math.Ceiling(CaptionWidths.Of(VBFont.Default, text)))
            .Where(item => item.Kind != VBDTPicker.FieldKind.Literal).ElementAt(index);
        Click(run, new Point(field.Left + (last ? field.Width - 1 : 0), 8));
        Send(run, Key.Up);
        Date(Picker(run)).Should().Be(Parse(expected));
    }

    [AvaloniaFact]
    public void A_leading_literal_leaves_selection_alone_and_the_trailing_space_belongs_to_the_last_field()
    {
        using var run = Start("'at 'MM,yyyy");
        Click(run, new Point(5, 10));
        Send(run, Key.Up);
        Date(Picker(run)).Should().Be(Initial);
        Click(run, new Point(180, 10));
        Send(run, Key.Up);
        Date(Picker(run)).Should().Be(Parse("2002-02-03 10:20:30"));
    }

    [AvaloniaTheory]
    [InlineData(Key.Right)]
    [InlineData(Key.Left)]
    public void A_custom_format_without_a_day_waits_for_navigation_and_remembers_the_selected_field(Key direction)
    {
        using var run = Start("HH:mm");
        run.Tab();
        Send(run, Key.Up);
        Send(run, Key.D1, "1");
        Date(Picker(run)).Should().Be(Initial);
        Send(run, direction);
        run.Tab();
        run.Tab(shift: true);
        SetDate(Picker(run), "Value", Initial);
        Send(run, Key.Up);
        Date(Picker(run)).Should().Be(direction == Key.Right ? Parse("2001-02-03 11:20:30") : Parse("2001-02-03 10:21:30"));
    }

    [AvaloniaFact]
    public void Changing_format_restarts_selection_and_recreates_the_focused_control_once()
    {
        using var run = Start("dd/MM/yyyy");
        run.Tab();
        Send(run, Key.Right);
        run.Printed.Clear();
        var picker = Picker(run);
        picker.TrySetProperty("Format", new Vb6Value(3));
        OptionTabStopTests.Pump();
        run.Printed.Should().BeEmpty();
        picker.TrySetProperty("Format", new Vb6Value(2));
        OptionTabStopTests.Pump();
        run.Printed.Should().Equal("LostFocus", "GotFocus");
        Send(run, Key.Up);
        Date(picker).Should().Be(Parse("2001-02-03 11:20:30"));
    }

    [AvaloniaFact]
    public void Unchecked_box_takes_space_but_leaves_the_date_and_mouse_events_in_order()
    {
        using var run = Start("dd", properties: "      CheckBox = -1");
        run.Tab();
        run.Printed.Clear();
        Click(run, new Point(18, 10));
        run.Printed.Should().Equal("MouseDown1", "ChangeNull", "MouseUp1", "Click");
        run.Printed.Clear();
        Send(run, Key.Up);
        run.Printed.Should().Equal("Down38:0", "Up38:0");
        Click(run, new Point(25, 10));
        Picker(run).TryGetProperty("Value", out var value);
        value.IsNull.Should().BeTrue();
        run.Printed.Clear();
        Send(run, Key.Space);
        run.Printed.Should().Equal("Down32:0", "Press32", "Change3", "Up32:0");
        Date(Picker(run)).Should().Be(Initial);
    }

    [AvaloniaFact]
    public void Spin_button_presses_only_raise_change()
    {
        using var run = Start("dd", properties: "      UpDown = -1");
        run.Tab();
        run.Printed.Clear();
        Click(run, new Point(255, 8));
        Date(Picker(run)).Should().Be(Parse("2001-02-04 10:20:30"));
        Click(run, new Point(255, 18));
        Date(Picker(run)).Should().Be(Initial);
        run.Printed.Should().Equal("Change4", "Change3");
    }

    [AvaloniaFact]
    public void Double_and_right_click_follow_the_mouse_event_table()
    {
        using var run = Start("dd");
        run.Tab();
        run.Printed.Clear();
        Click(run, new Point(6, 8));
        Click(run, new Point(6, 8));
        run.Printed.Should().Equal("MouseDown1", "MouseUp1", "Click", "DblClick");
        run.Printed.Clear();
        Click(run, new Point(6, 8), MouseButton.Right);
        run.Printed.Should().Equal("MouseDown2", "MouseUp2", "Click");
    }

    [AvaloniaFact]
    public void Canceling_a_keydown_stops_the_field_and_its_typed_character()
    {
        using var run = Start("dd", extraCode: """
            Private Sub Form_KeyDown(KeyCode As Integer, Shift As Integer)
                Debug.Print "preview" & KeyCode
                If KeyCode = 49 Then KeyCode = 0
            End Sub
            """, formProperties: "   KeyPreview = -1", keyDownCode: "If KeyCode = 38 Then KeyCode = 0");
        run.Tab();
        Picker(run).IsFocused.Should().BeTrue();
        run.Printed.Clear();
        Send(run, Key.D1, "1");
        Send(run, Key.Up);
        Send(run, Key.Enter);
        Date(Picker(run)).Should().Be(Initial);
        run.Printed.Should().ContainInOrder("preview49", "Down38:0").And.NotContain("Press49");
    }

    [AvaloniaFact]
    public void Keydown_can_admit_another_key_through_doevents_without_reordering_the_field_changes()
    {
        using var run = Start("dd", keyDownCode: """
            If KeyCode = 38 Or KeyCode = 40 Then
                Debug.Print "start" & Picker.Day
                DoEvents
                Debug.Print "end" & Picker.Day
            End If
            """);
        run.Tab();
        run.Printed.Clear();
        void PostSecond(string line)
        {
            if (line == "start3")
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Send(run, Key.Down));
        }
        VBDebugConsole.Output += PostSecond;
        try
        {
            Send(run, Key.Up);
        }
        finally { VBDebugConsole.Output -= PostSecond; }
        run.Printed.Where(line => !line.StartsWith("Up")).Should()
            .Equal("Down38:0", "start3", "end3", "Change4", "Down40:0", "start4", "end4", "Change3");
    }

    [AvaloniaFact]
    public void Calendar_press_opens_and_clicking_outside_closes_without_picker_mouseup()
    {
        using var run = Start("dd");
        run.Tab();
        run.Printed.Clear();
        Click(run, new Point(255, 8));
        run.Printed.Should().Equal("MouseDown1", "DropDown");
        var face = OpenFace(run);
        face.Bounds.Size.Should().Be(new Size(176, 153));
        face.PointToScreen(default).Should().Be(Picker(run).PointToScreen(new Point(4, 25)));
        run.Printed.Clear();
        Click(run, new Point(285, 10));
        run.Printed.Should().Equal("CloseUp3");
    }

    [AvaloniaTheory]
    [InlineData("day")]
    [InlineData("same day")]
    [InlineData("trailing day")]
    [InlineData("today")]
    [InlineData("next month")]
    [InlineData("title")]
    [InlineData("weekday")]
    public void Calendar_pointer_targets_preserve_time_and_use_the_measured_event_order(string target)
    {
        using var run = Start("dd");
        run.Tab();
        Send(run, Key.F4);
        var face = OpenFace(run);
        var february = new DateTime(2001, 2, 1);
        var start = (7 + (int)february.DayOfWeek - (int)VbLocale.Current.DateTimeFormat.FirstDayOfWeek) % 7;
        Point Cell(int offset) => new((offset % 7 + .5) * 176 / 7, (2.5 + offset / 7) * 17);
        var (point, day, close) = target switch
        {
            "day" => (Cell(start + 3), february.AddDays(3), true),
            "same day" => (Cell(start + 2), Initial.Date, true),
            "trailing day" => (Cell(start + 28), new DateTime(2001, 3, 1), true),
            "today" => (new Point(50, 145), DateTime.Today, true),
            "next month" => (new Point(167, 8), new DateTime(2001, 3, 3), false),
            "title" => (new Point(80, 8), Initial.Date, false),
            _ => (new Point(80, 26), Initial.Date, false),
        };
        run.Printed.Clear();
        var popupRoot = TopLevel.GetTopLevel(face)!;
        var at = face.TranslatePoint(point, popupRoot)!.Value;
        popupRoot.MouseDown(at, MouseButton.Left);
        OptionTabStopTests.Pump();
        if (TopLevel.GetTopLevel(face) is not null)
            popupRoot.MouseUp(at, MouseButton.Left);
        OptionTabStopTests.Pump();
        Date(Picker(run)).Should().Be(day + Initial.TimeOfDay);
        Popup(run).IsOpen.Should().Be(!close);
        var events = new List<string>();
        if (day != Initial.Date) events.Add("Change" + day.Day);
        if (close) events.Add("CloseUp" + day.Day);
        run.Printed.Should().Equal(events);
    }

    [AvaloniaFact]
    public void Return_keys_reach_the_form_buttons_only_when_the_picker_has_no_edit_or_calendar()
    {
        var buttons = """
            Begin VB.CommandButton Accept
               Default = -1
               TabIndex = 3
               Top = 4200
               Width = 1000
               Height = 375
            End
            Begin VB.CommandButton Cancel
               Cancel = -1
               TabIndex = 4
               Top = 4650
               Width = 1000
               Height = 375
            End
            """;
        using var run = Start("dd", extraCode: """
            Private Sub Accept_Click()
                Debug.Print "default"
            End Sub
            Private Sub Cancel_Click()
                Debug.Print "cancel"
            End Sub
            """, extraControls: buttons);
        run.Tab();
        run.Window.KeyTextInput("4");
        Send(run, Key.Enter);
        Date(Picker(run)).Should().Be(Parse("2001-02-04 10:20:30"));
        run.Printed.Should().NotContain("default");
        run.Printed.Clear();
        Send(run, Key.Enter);
        Send(run, Key.Escape);
        run.Printed.Should().Equal("default", "cancel");
        Send(run, Key.F4);
        Send(run, Key.Right);
        run.Printed.Clear();
        Send(run, Key.Enter);
        run.Printed.Should().Equal("CloseUp5", "Up13:0");
    }

    [AvaloniaTheory]
    [InlineData("DropDown", "Picker.Enabled = False")]
    [InlineData("Change", "Picker.Enabled = False")]
    [InlineData("DropDown", "Unload Me")]
    [InlineData("Change", "Unload Me")]
    [InlineData("CloseUp", "Unload Me")]
    public void Disabling_or_unloading_in_a_handler_stops_calendar_input(string handler, string statement)
    {
        using var run = Start("dd", calendarHandler: handler, calendarHandlerCode: statement);
        run.Tab();
        run.Printed.Clear();
        Send(run, Key.F4);
        if (handler != "DropDown")
            Send(run, handler == "Change" ? Key.Right : Key.Enter);
        run.Printed.Where(line => line != "LostFocus").Should().Equal(handler switch
        {
            "DropDown" => ["Down115:0", "DropDown"],
            "Change" => ["Down115:0", "DropDown", "Change4"],
            _ => ["Down115:0", "DropDown", "CloseUp3"],
        });
        run.Window.GetVisualDescendants().OfType<VBDTPicker>()
            .SelectMany(picker => picker.GetLogicalChildren().OfType<Popup>()).Should().NotContain(popup => popup.IsOpen);
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public void The_selected_cell_draws_highlight_only_while_focused(double scaling)
    {
        using var run = Start("dd/MM/yyyy");
        run.Window.SetRenderScaling(scaling);
        run.Tab();
        var origin = Picker(run).TranslatePoint(default, run.Window)!.Value;
        Color AtField()
        {
            using var frame = run.Window.CaptureRenderedFrame()!;
            using var buffer = frame.Lock();
            var offset = (int)((origin.Y + 5) * scaling) * buffer.RowBytes + (int)((origin.X + 6) * scaling) * 4;
            byte At(int index) => Marshal.ReadByte(buffer.Address, offset + index);
            return buffer.Format == Avalonia.Platform.PixelFormat.Bgra8888
                ? Color.FromArgb(At(3), At(2), At(1), At(0))
                : Color.FromArgb(At(3), At(0), At(1), At(2));
        }
        AtField().Should().Be(((ISolidColorBrush)VBColor.FromSystemColor(VbSystemColor.Highlight).ToBrush()).Color);
        run.Tab();
        AtField().Should().Be(((ISolidColorBrush)VBColor.FromSystemColor(VbSystemColor.Window).ToBrush()).Color);
    }

    [AvaloniaFact]
    public void Field_navigation_wraps_and_ignored_keys_leave_the_value_alone()
    {
        using var run = Start("dd,MM");
        run.Tab();
        Send(run, Key.Left);
        foreach (var key in new[] { Key.PageUp, Key.PageDown, Key.Delete, Key.Back, Key.Space })
            Send(run, key);
        Send(run, Key.J, "j");
        Send(run, Key.OemPlus, "+");
        Send(run, Key.OemMinus, "-");
        Date(Picker(run)).Should().Be(Initial);
        Send(run, Key.Up);
        Date(Picker(run)).Should().Be(Parse("2001-03-03 10:20:30"));
        Send(run, Key.Right);
        Send(run, Key.Up);
        Date(Picker(run)).Should().Be(Parse("2001-03-04 10:20:30"));
    }

    [AvaloniaFact]
    public void F6_commits_digits_and_a_typed_date_outside_the_bounds_is_dropped()
    {
        using var run = Start("dd");
        run.Tab();
        SetDate(Picker(run), "MaxDate", Parse("2001-02-05 09:20:30"));
        run.Window.KeyTextInput("9");
        Send(run, Key.Enter);
        Date(Picker(run)).Should().Be(Initial);
        run.Window.KeyTextInput("4");
        Send(run, Key.F6);
        Date(Picker(run)).Should().Be(Parse("2001-02-04 10:20:30"));
    }

    [AvaloniaFact]
    public async Task The_digit_timeout_leaves_a_paused_program_alone()
    {
        var debugger = new HexIDE.Runtime.Debugging.DebugController();
        debugger.Reset();
        using var run = Start("dd", debugger: debugger, extraCode: """
            Public Sub PauseHere()
                Stop
            End Sub
            """);
        run.Tab();
        run.Window.KeyTextInput("9");
        OptionTabStopTests.Pump();
        run.Call("PauseHere");
        debugger.State.Should().Be(HexIDE.Runtime.Debugging.DebugState.Paused);
        await Task.Delay(2200, TestContext.Current.CancellationToken);
        Date(Picker(run)).Should().Be(Initial);
        run.Printed.Should().NotContain("Change9");
        debugger.Continue();
        OptionTabStopTests.Pump();
        Send(run, Key.Enter);
        Date(Picker(run)).Should().Be(Parse("2001-02-09 10:20:30"));
    }

    [AvaloniaFact]
    public void Alt_down_opens_the_calendar_and_tab_space_and_F4_leave_it_open()
    {
        using var run = Start("dd");
        run.Tab();
        run.Printed.Clear();
        run.Window.KeyPress(Key.LeftAlt, RawInputModifiers.Alt, PhysicalKey.None, null);
        Send(run, Key.Down, modifiers: RawInputModifiers.Alt);
        run.Window.KeyRelease(Key.LeftAlt, 0, PhysicalKey.None, null);
        run.Printed.Should().Equal("Down18:4", "Down40:4", "DropDown");
        run.Printed.Clear();
        Send(run, Key.Tab);
        Send(run, Key.Space);
        Send(run, Key.F4);
        run.Printed.Should().BeEmpty();
        Popup(run).IsOpen.Should().BeTrue();
        Click(run, new Point(255, 8));
        run.Printed.Should().Equal("CloseUp3");
    }

    [AvaloniaTheory]
    [InlineData("DropDown")]
    [InlineData("Change")]
    [InlineData("CloseUp")]
    public void A_message_box_in_the_handler_ends_the_popup_and_its_input(string handler)
    {
        using var run = Start("dd", calendarHandler: handler, calendarHandlerCode: "MsgBox \"Picker event\"");
        var boxes = new List<Window>();
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window.Content is Dialogs.MessageBox)
                boxes.Add(window);
        });
        run.Tab();
        Send(run, Key.F4);
        if (handler != "DropDown")
            Send(run, handler == "Change" ? Key.Right : Key.Enter);
        var box = boxes.Should().ContainSingle().Which;
        try
        {
            Popup(run).IsOpen.Should().BeFalse();
            run.Printed.Should().NotContain("Up13:0");
        }
        finally
        {
            box.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            OptionTabStopTests.Pump();
            if (box.IsVisible)
                box.Close();
        }
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void The_open_calendar_draws_at_the_end_of_year_9999()
    {
        using var run = Start("dd", "9999-12-31 00:00:00");
        run.Tab();
        Send(run, Key.F4);
        var face = OpenFace(run);
        var root = TopLevel.GetTopLevel(face)!;
        using var frame = root.CaptureRenderedFrame();
        frame.Should().NotBeNull();
        Date(Picker(run)).Should().Be(Parse("9999-12-31 00:00:00"));
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void The_open_calendar_redraws_when_its_Font_changes()
    {
        // #9381 requires the existing drawing to follow the live Font. Compare frames, not VB6 pixel metrics.
        using var run = Start("dd", extraCode: """
            Private Sub ChangeFont()
                Picker.Font.Size = 12
                Debug.Print CStr(Picker.Font.Size)
            End Sub
            """);
        run.Tab();
        Send(run, Key.F4);
        var face = OpenFace(run);
        var root = TopLevel.GetTopLevel(face)!;
        var before = Pixels();
        run.Call("ChangeFont");
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Contain("12");
        OpenFace(run).Should().BeSameAs(face);
        Pixels().Should().NotEqual(before);

        byte[] Pixels()
        {
            using var frame = root.CaptureRenderedFrame()!;
            using var buffer = frame.Lock();
            var pixels = new byte[buffer.RowBytes * buffer.Size.Height];
            Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);
            return pixels;
        }
    }

    [AvaloniaFact]
    public void The_open_calendar_is_found_among_the_windows_popups()
    {
        using var run = Start("dd");
        run.Tab();
        Send(run, Key.F4);
        TopLevel.GetTopLevel(Picker(run))!.GetVisualDescendants().OfType<Popup>().Should().ContainSingle(popup => popup.IsOpen)
            .Which.Child.Should().BeSameAs(OpenFace(run));
        Send(run, Key.Escape);
        run.Errors.Should().BeEmpty();
    }

    // Reasoned, not asked of VB6: in the month's own field it was (31 January goes to 28 February). Nobody's program may end over a click.
    [AvaloniaTheory]
    [InlineData("2001-01-31 10:20:30", Key.PageDown, "2001-02-28 10:20:30")]
    [InlineData("2000-03-31 10:20:30", Key.PageUp, "2000-02-29 10:20:30")]
    [InlineData("2001-05-31 10:20:30", Key.PageDown, "2001-06-30 10:20:30")]
    public void A_month_without_that_day_takes_its_last_one(string before, Key key, string after)
    {
        using var run = Start("dd", before);
        run.Tab();
        Send(run, Key.F4);
        OpenFace(run).Bounds.Size.Should().Be(new Size(176, 153));
        Send(run, key);
        Date(Picker(run)).Should().Be(Parse(after));
        Popup(run).IsOpen.Should().BeTrue();
        run.Errors.Should().BeEmpty();
    }

    private static Popup Popup(OptionTabStopTests.Run run) => Picker(run).GetLogicalChildren().OfType<Popup>().Single();
    private static Control OpenFace(OptionTabStopTests.Run run) => Popup(run).Child.Should().BeAssignableTo<Control>().Which;

    private static readonly DateTime Initial = new(2001, 2, 3, 10, 20, 30);

    private static OptionTabStopTests.Run Start(string format, string? before = null, string extraCode = "",
        string properties = "", string formProperties = "", string keyDownCode = "", string extraControls = "",
        string calendarHandler = "", string calendarHandlerCode = "", HexIDE.Runtime.Debugging.IDebugGate? debugger = null)
    {
        var run = OptionTabStopTests.Start($$"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 6000
               ClientWidth = 6000
            {{formProperties}}
               Begin VB.TextBox First
                  Left = 120
                  Top = 120
                  Width = 1200
                  Height = 375
                  TabIndex = 0
               End
               Begin MSComCtl2.DTPicker Picker
                  Left = 120
                  Top = 540
                  Width = 4005
                  Height = 375
                  TabIndex = 1
                  Format = 3
                  CustomFormat = "{{format}}"
            {{properties}}
               End
               Begin VB.TextBox Last
                  Left = 120
                  Top = 3300
                  Width = 1200
                  Height = 375
                  TabIndex = 2
               End
            {{extraControls}}
            End
            Attribute VB_Name = "Form1"
            Private Sub Picker_GotFocus()
                Debug.Print "GotFocus"
            End Sub
            Private Sub Picker_LostFocus()
                Debug.Print "LostFocus"
            End Sub
            Private Sub Picker_MouseDown(Button As Integer, Shift As Integer, x As Single, y As Single)
                Debug.Print "MouseDown" & Button
            End Sub
            Private Sub Picker_MouseUp(Button As Integer, Shift As Integer, x As Single, y As Single)
                Debug.Print "MouseUp" & Button
            End Sub
            Private Sub Picker_Click()
                Debug.Print "Click"
            End Sub
            Private Sub Picker_DblClick()
                Debug.Print "DblClick"
            End Sub
            Private Sub Picker_Change()
                If IsNull(Picker.Value) Then
                    Debug.Print "ChangeNull"
                Else
                    Debug.Print "Change" & Picker.Day
                End If
                {{HandlerCode("Change")}}
            End Sub
            Private Sub Picker_DropDown()
                Debug.Print "DropDown"
                {{HandlerCode("DropDown")}}
            End Sub
            Private Sub Picker_CloseUp()
                Debug.Print "CloseUp" & Picker.Day
                {{HandlerCode("CloseUp")}}
            End Sub
            Private Sub Picker_KeyDown(KeyCode As Integer, Shift As Integer)
                Debug.Print "Down" & KeyCode & ":" & Shift
                {{keyDownCode}}
            End Sub
            Private Sub Picker_KeyPress(KeyAscii As Integer)
                Debug.Print "Press" & KeyAscii
            End Sub
            Private Sub Picker_KeyUp(KeyCode As Integer, Shift As Integer)
                Debug.Print "Up" & KeyCode & ":" & Shift
            End Sub
            {{extraCode}}
            """, debugger);
        run.Window.UpdateLayout();
        OptionTabStopTests.Pump();
        SetDate(Picker(run), "Value", before is null ? Initial : Parse(before));
        run.Printed.Clear();
        return run;

        string HandlerCode(string name) => calendarHandler == name ? calendarHandlerCode : "";
    }

    private static VBDTPicker Picker(OptionTabStopTests.Run run) => run.Window.GetVisualDescendants().OfType<VBDTPicker>().Single();
    private static DateTime Parse(string value) => DateTime.ParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    private static void SetDate(VBDTPicker picker, string property, DateTime value) =>
        picker.TrySetProperty(property, new Vb6Value(VbDate.FromDateTime(value)));

    private static DateTime Date(VBDTPicker picker)
    {
        picker.TryGetProperty("Value", out var value);
        return ((VbDate)value.Value!).Instant;
    }

    private static void Send(OptionTabStopTests.Run run, Key key, string? text = null, RawInputModifiers modifiers = 0)
    {
        run.Window.KeyPress(key, modifiers, PhysicalKey.None, text);
        if (run.Window.IsVisible && text is not null)
            run.Window.KeyTextInput(text);
        if (run.Window.IsVisible)
            run.Window.KeyRelease(key, modifiers, PhysicalKey.None, text);
        OptionTabStopTests.Pump();
    }

    private static void Click(OptionTabStopTests.Run run, Point point, MouseButton button = MouseButton.Left)
    {
        var at = Picker(run).TranslatePoint(point, run.Window)!.Value;
        run.Window.MouseDown(at, button);
        OptionTabStopTests.Pump();
        run.Window.MouseUp(at, button);
        OptionTabStopTests.Pump();
    }
}
