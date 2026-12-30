using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class TabStripMouseTests
{
    [AvaloniaTheory]
    [InlineData(false, false, "Down1Before1Up2(1,0,1050,150)Click2")]
    [InlineData(true, false, "Down1Before1Up1(1,0,1050,150)Click1")]
    [InlineData(false, true, "Down1Up1(2,0,1050,150)Click1")]
    [InlineData(false, false, "Down1Before1Up2(1,0,1050,150)Click2", true)]
    [InlineData(true, false, "Down1Before1Up1(1,0,1050,150)Click1", true)]
    public void MouseUp_sees_selection_and_cancel_still_Clicks(bool cancel, bool right, string expected, bool array = false)
    {
        var window = TabStripForm.Open(cancel, mouse: true, array: array);
        try
        {
            Click(window, new Point(70, 10), right ? MouseButton.Right : MouseButton.Left);
            Text(window).Should().Be(expected);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Selected_tab_click_does_not_raise_BeforeClick()
    {
        var window = TabStripForm.Open(mouse: true);
        try
        {
            Click(window, new Point(10, 10));
            Text(window).Should().Be("Down1Up1(1,0,150,150)Click1");
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Client_area_raises_no_control_or_form_events()
    {
        var window = TabStripForm.Open(mouse: true);
        try
        {
            Click(window, new Point(70, 70));
            Text(window).Should().BeEmpty();
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, "Down1Up2(1,0,1050,150)Click2")]
    [InlineData(true, "Down1Up1(1,2,1050,150)Click1")]
    public void MultiSelect_clicks_skip_BeforeClick(bool control, string expected)
    {
        var window = TabStripForm.Open(mouse: true, multi: true);
        try
        {
            Click(window, new Point(70, 10), modifiers: control ? RawInputModifiers.Control : RawInputModifiers.None);
            Text(window).Should().Be(expected);
            var strip = window.GetVisualDescendants().OfType<VBTabStrip>().Single();
            strip.Model.Tabs[1].Selected.Should().BeTrue();
            strip.Model.Tabs[0].Selected.Should().Be(control);
            Click(window, new Point(110, 10));
            Text(window).Should().Be(expected + (control ? "Down1Up3(1,0,1650,150)Click3" : "Down2Up3(1,0,1650,150)Click3"));
            strip.Model.Tabs.Select(tab => tab.Selected).Should().Equal(false, false, true, false);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Double_click_has_a_second_MouseUp_and_Click_without_MouseDown()
    {
        var window = TabStripForm.Open(mouse: true);
        var platform = window.PlatformImpl!;
        var inputProperty = platform.GetType().GetProperty("Input")!;
        var input = (System.Action<RawInputEventArgs>)inputProperty.GetValue(platform)!;
        var timestampProperty = typeof(RawInputEventArgs).GetProperty("Timestamp")!;
        ulong timestamp = 100;
        inputProperty.SetValue(platform, (System.Action<RawInputEventArgs>)(e =>
        {
            if (e is RawPointerEventArgs)
                timestampProperty.SetValue(e, timestamp);
            input(e);
        }));
        try
        {
            Click(window, new Point(70, 10));
            timestamp += 100;
            Click(window, new Point(70, 10));
            Text(window).Should().Be("Down1Before1Up2(1,0,1050,150)Click2Up2(1,0,1050,150)Click2");
        }
        finally
        {
            inputProperty.SetValue(platform, input);
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Placement")]
    [InlineData("MultiRow")]
    [InlineData("TabWidthStyle")]
    [InlineData("TabFixedWidth")]
    [InlineData("TabFixedHeight")]
    public void Header_layouts_reserved_for_drawing_refuse_mouse_input(string property)
    {
        var window = TabStripForm.Open(mouse: true);
        Exception? fault = null;
        void Faulted(VBWindowContext context, Exception error)
        {
            if (ReferenceEquals(context, ((IFormView)window).Context))
                fault = error;
        }
        VBWindowContext.Faulted += Faulted;
        try
        {
            var strip = window.GetVisualDescendants().OfType<VBTabStrip>().Single();
            strip.Values[property] = property == "MultiRow" ? new Vb6Value(true)
                : property.StartsWith("TabFixed", StringComparison.Ordinal) ? new Vb6Value(100) : new Vb6Value(1L);
            Click(window, new Point(70, 10));
            fault.Should().BeOfType<NotImplementedException>().Which.Message.Should().Contain("mouse header layout");
        }
        finally
        {
            VBWindowContext.Faulted -= Faulted;
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(1, "")]
    [InlineData(2, "Down1Up1(1,0,30,150)Click1")]
    public void Flat_button_input_starts_two_pixels_from_the_left_edge(int x, string expected)
    {
        var window = TabStripForm.Open(mouse: true);
        try
        {
            var strip = window.GetVisualDescendants().OfType<VBTabStrip>().Single();
            strip.Values["Style"] = new Vb6Value(2L);
            Click(window, new Point(x, 10));
            Text(window).Should().Be(expected);
        }
        finally { window.Close(); }
    }

    // #9282, More tabs than fit: 40- and 46-pixel tabs, in a row of 333 or 80 pixels.
    [AvaloniaTheory]
    [InlineData(333, 9, 1)]
    [InlineData(80, 14, 1.5)]
    public void Arrows_scroll_to_both_ends_without_selecting_or_raising_events(int width, int lastFirst, double scaling)
    {
        using var run = OpenOverflow(width, "1", scaling);
        var strip = run.Window.GetVisualDescendants().OfType<VBTabStrip>().Single();
        for (var i = 0; i < 15; i++)
            Click(run.Window, new Point(width - 8, 10));
        FirstVisible(strip).Should().Be(lastFirst);
        Text(run.Window).Should().BeEmpty();
        strip.Model.SelectedItem!.Index.Should().Be(1);

        for (var i = 0; i < 15; i++)
            Click(run.Window, new Point(width - 26, 10));
        FirstVisible(strip).Should().Be(1);
        Text(run.Window).Should().BeEmpty();
        strip.Model.SelectedItem!.Index.Should().Be(1);
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void Code_and_keyboard_selection_reveal_the_selected_tab_and_the_arrow_area_does_not_hit_tabs()
    {
        using var run = OpenOverflow(333, "9", 1);
        var window = run.Window;
        var strip = window.GetVisualDescendants().OfType<VBTabStrip>().Single();
        FirstVisible(strip).Should().Be(3);
        run.Window.Title.Should().Be("-78");
        Click(window, new Point(304, 19)); // Under the arrows' column, still within the taller tab.
        Text(window).Should().BeEmpty();
        strip.Model.SelectedItem!.Index.Should().Be(9);
        Click(window, new Point(292, 10)); // The last visible sliver of tab 10.
        strip.Model.SelectedItem!.Index.Should().Be(10);
        FirstVisible(strip).Should().Be(4);
        run.Press(PhysicalKey.End);
        strip.Model.SelectedItem!.Index.Should().Be(14);
        FirstVisible(strip).Should().Be(9);
        run.Press(PhysicalKey.Home);
        FirstVisible(strip).Should().Be(1);
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void Code_selection_to_the_left_of_the_view_makes_that_tab_the_first()
    {
        using var run = OpenOverflow(333, "14", 1, "TabStrip1.Tabs(4).Selected = True");
        var strip = run.Window.GetVisualDescendants().OfType<VBTabStrip>().Single();
        strip.Model.SelectedItem!.Index.Should().Be(4);
        FirstVisible(strip).Should().Be(4);
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void A_row_that_fits_again_starts_at_the_first_tab()
    {
        using var run = OpenOverflow(333, "14", 1);
        var strip = run.Window.GetVisualDescendants().OfType<VBTabStrip>().Single();
        FirstVisible(strip).Should().Be(9);
        strip.Width = 700;
        Dispatcher.UIThread.RunJobs();
        FirstVisible(strip).Should().Be(1);
        run.Errors.Should().BeEmpty();
    }

    private static int FirstVisible(VBTabStrip strip)
    {
        for (var i = 0; i < strip.Model.Tabs.Count; i++)
        {
            var tab = strip.Tabs.Wrap(strip.Model.Tabs[i]);
            var left = tab.CallAsync("Left", []).GetAwaiter().GetResult();
            if (left?.Value is float twips && Math.Abs(twips - 30.04724f) < .001f)
                return i + 1;
        }
        return 0;
    }

    private static OptionTabStopTests.Run OpenOverflow(int width, string selection, double scaling, string next = "")
    {
        var run = OptionTabStopTests.Start($$"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 2000
               ClientWidth = 5500
               Begin MSComctlLib.TabStrip TabStrip1
                  Left = 0
                  Top = 120
                  Width = {{width * 15}}
                  Height = 1000
               End
               Begin MSComctlLib.ImageList Images
                  ImageWidth = 28
                  ImageHeight = 16
                  _ExtentX = 1005
                  _ExtentY = 1005
               End
               Begin VB.TextBox Text1
                  Top = 1200
                  Width = 1800
                  Height = 300
               End
            End
            Attribute VB_Name = "Form1"

            Private Sub Form_Load()
                Images.ListImages.Add , , {{PictureThroughAFormTests.PictureFile("x.ico")}}
                Set TabStrip1.ImageList = Images
                TabStrip1.TabMinWidth = 600
                Dim n As Integer
                For n = 2 To 14
                    TabStrip1.Tabs.Add
                    If n > 8 Then TabStrip1.Tabs(n).Image = 1
                Next n
                If {{selection}} > 1 Then TabStrip1.Tabs({{selection}}).Selected = True
                Caption = CStr(Round(TabStrip1.Tabs(1).Left / 15))
                {{next}}
                Text1.Text = ""
            End Sub
            Private Sub TabStrip1_Click()
                Text1.Text = "Click"
            End Sub
            Private Sub TabStrip1_MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)
                Text1.Text = "Down"
            End Sub
            """);
        try
        {
            run.Errors.Should().BeEmpty();
            if (scaling != 1)
                run.Window.SetRenderScaling(scaling);
            Dispatcher.UIThread.RunJobs();
            return run;
        }
        catch
        {
            run.Dispose();
            throw;
        }
    }

    private static string? Text(Window window) => window.GetVisualDescendants().OfType<VBTextBox>().Single().Text;

    private static void Click(Window window, Point local, MouseButton button = MouseButton.Left,
        RawInputModifiers modifiers = RawInputModifiers.None)
    {
        var strip = window.GetVisualDescendants().OfType<VBTabStrip>().Single();
        var point = strip.TranslatePoint(local, window)!.Value;
        window.MouseDown(point, button, modifiers);
        window.MouseUp(point, button, modifiers);
        Dispatcher.UIThread.RunJobs();
    }
}
