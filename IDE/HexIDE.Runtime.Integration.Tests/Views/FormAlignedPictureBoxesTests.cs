using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Platform;
using Avalonia.Threading;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code, as recorded in #7126 and oracle PR #7166.
public class FormAlignedPictureBoxesTests
{
    private const string Menu = """
           Begin VB.Menu mnuFile
              Caption = "&File"
              Begin VB.Menu mnuExit
                 Caption = "E&xit"
              End
           End
        """;

    private static string Picture(int number, int edge, int tabIndex, int width, int height,
        int top = 0, string extra = "", int left = 0) => $"""
           Begin VB.PictureBox Picture{number}
              Align = {edge}
              TabIndex = {tabIndex}
              Left = {left}
              Top = {top}
              Width = {width}
              Height = {height}
              {extra}
           End
        """;

    private static string Form1(bool savedAtLayout) => string.Join("\n",
        Picture(3, 3, 2, 900, savedAtLayout ? 2115 : 1000, 600),
        Picture(2, 2, 1, 4560, 300, 2715),
        Picture(1, 1, 0, savedAtLayout ? 4560 : 3000, 600));

    private static string Form2() => string.Join("\n",
        Picture(1, 1, 1, 4560, 600), Picture(3, 3, 0, 900, 2115, 600), Picture(2, 2, 2, 4560, 300, 2715));

    private const string ReadBoxes = """
        DoEvents
        Form1.ReadBoxes
        """;

    // #9117 and #9119: loading the saved picture and its fitted size raises neither event.
    [AvaloniaTheory]
    [InlineData("Load Form1")]
    [InlineData("Form1.Show")]
    public void A_saved_picture_and_size_raise_nothing(string main)
    {
        var run = Run(Picture(1, 0, 0, 1575, 1215, extra: """
            AutoSize = -1
            Picture = "Form1.frx":0000
            """), main, menu: false, boxes: 1, frx: PictureLimitTests.Record(PictureBoxAutoSizeTests.Bitmap32By16()), code: """
            Private Sub Picture1_Change()
                Debug.Print "change"
            End Sub
            """, load: """Debug.Print Picture1.Width & "|" & Picture1.Height""");
        run.Log.Should().Equal(main == "Load Form1" ? ["540|300"] : ["540|300", "Form Resize|4560|3015"]);
    }

    // #9117 counted both Resizes, without recording their order. #7168 measured the top and side dimensions.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Aligning_a_box_resizes_it_and_the_side_box(bool shown)
    {
        var blocks = string.Join("\n", Picture(1, 0, 0, 1575, 600), Picture(2, 3, 1, 900, 3015));
        const string assign = """
            Debug.Print "before"
            Picture1.Align = 1
            Debug.Print "after"
            """;
        var run = Run(blocks, shown ? "Form1.Show\nForm1.Assign" : "Load Form1", load: shown ? "" : assign,
            menu: false, boxes: 2, scaling: 1.5, code: $"Public Sub Assign()\n{assign}\nEnd Sub");
        var events = run.Log.SkipWhile(line => line != "before").ToArray();
        events.Should().HaveCount(4);
        events[1..3].Should().BeEquivalentTo(new[] { "P1 Resize|4560|600", "P2 Resize|900|2415" });
        events[3].Should().Be("after");
    }

    // #922, autosize-on-a-label-and-a-picturebox.md: one Resize inside a Pixel-scale PictureBox during Load.
    [AvaloniaFact]
    public void Fitting_a_nested_box_during_Load_raises_Resize_before_Change()
    {
        var blocks = Picture(1, 0, 0, 1575, 1215, extra: $"""
            ScaleMode = 3
            Picture = "Form1.frx":0000
            {Picture(2, 0, 1, 101, 61, extra: "AutoSize = -1")}
            """);
        var run = Run(blocks, "Load Form1", load: "Set Picture2.Picture = Picture1.Picture", menu: false, boxes: 2,
            frx: PictureLimitTests.Record(PictureBoxAutoSizeTests.Bitmap32By16()), code: """
            Private Sub Picture2_Change()
                Debug.Print "change"
            End Sub
            """);
        run.Log.Should().Equal("P2 Resize|36|20", "change");
    }

    // #922, autosize-on-a-label-and-a-picturebox.md: a fit during Load on a saved top box gives two Resizes.
    [AvaloniaFact]
    public void Fitting_a_top_box_during_Load_raises_both_Resizes_before_Change()
    {
        var blocks = string.Join("\n", Picture(1, 1, 0, 12015, 1215, extra: "AutoSize = -1"),
            Picture(2, 0, 1, 1575, 1215, extra: """Picture = "Form1.frx":0000"""));
        var run = Run(blocks, "Form1.Show", load: "Set Picture1.Picture = Picture2.Picture", menu: false, boxes: 2,
            clientWidth: 12000, frx: PictureLimitTests.Record(PictureBoxAutoSizeTests.Bitmap32By16()), code: """
            Private Sub Picture1_Change()
                Debug.Print "change"
            End Sub
            """);
        run.Log.Should().Equal("P1 Resize|12000|300", "P1 Resize|12000|300", "change", "Form Resize|12000|3015");
    }

    // #922, autosize-on-a-label-and-a-picturebox.md: a fitted box raises two Resizes per BorderStyle change.
    [AvaloniaFact]
    public void Changing_a_fitted_box_border_resizes_and_refits_it()
    {
        var run = Run(Picture(1, 0, 0, 1575, 1215, extra: """
            AutoSize = -1
            Picture = "Form1.frx":0000
            """), "Load Form1", menu: false, boxes: 1, frx: PictureLimitTests.Record(PictureBoxAutoSizeTests.Bitmap32By16()),
            load: """
                Picture1.BorderStyle = 0
                Debug.Print Picture1.Width & "|" & Picture1.Height
                Picture1.BorderStyle = 1
                Debug.Print Picture1.Width & "|" & Picture1.Height
                """);
        run.Log.Select(line => line.StartsWith("P1 Resize", StringComparison.Ordinal) ? "resize" : line)
            .Should().Equal("resize", "resize", "480|240", "resize", "resize", "540|300");
    }

    // #922, oracle PR #6663: the top box fits the picture's height and spans the form.
    [AvaloniaTheory]
    [InlineData("AutoSize = -1\n      Picture = \"Form1.frx\":0000", "")]
    [InlineData("Picture = \"Form1.frx\":0000", "Picture1.AutoSize = True")]
    [InlineData("AutoSize = -1", "Set Picture1.Picture = Picture2.Picture")]
    public void AutoSize_fits_the_top_box_height_and_moves_the_box_below(string properties, string assignment)
    {
        var blocks = string.Join("\n", Picture(1, 1, 0, 12015, 1215, extra: properties),
            Picture(2, 3, 1, 900, 1800, top: 1215, extra: """Picture = "Form1.frx":0000"""));
        var run = Run(blocks, "Form1.Show", load: $$"""
            {{assignment}}
            Debug.Print "fit|" & Picture1.Width & "|" & Picture1.Height & "|" & Picture1.ScaleWidth & "|" & Picture1.ScaleHeight & "|" & Picture2.Top
            """, menu: false, boxes: 2, clientWidth: 12000, frx: PictureLimitTests.Record(PictureBoxAutoSizeTests.Bitmap32By16()));

        run.Log.Should().ContainSingle(line => line.StartsWith("fit|", StringComparison.Ordinal))
            .Which.Should().Be("fit|12000|300|11940|240|300");
    }

    // A hidden box has its fitted height when it shows, and what's below it goes where that leaves it.
    [AvaloniaFact]
    public void AutoSize_fits_a_hidden_top_box_and_it_shows_at_that_height()
    {
        var blocks = string.Join("\n", Picture(1, 1, 0, 12015, 1215, extra: """
            Visible = 0
            Picture = "Form1.frx":0000
            """), Picture(2, 3, 1, 900, 1800, top: 1215));
        var run = Run(blocks, "Form1.Show", load: """
            Picture1.AutoSize = True
            Debug.Print "hidden|" & Picture1.Width & "|" & Picture1.Height
            Picture1.Visible = True
            Debug.Print "shown|" & Picture1.Width & "|" & Picture1.Height & "|" & Picture2.Top
            """, menu: false, boxes: 2, clientWidth: 12000, frx: PictureLimitTests.Record(PictureBoxAutoSizeTests.Bitmap32By16()));

        run.Log.Where(line => line.StartsWith("hidden|", StringComparison.Ordinal) || line.StartsWith("shown|", StringComparison.Ordinal))
            .Should().Equal("hidden|12000|300", "shown|12000|300|300");
    }

    // Placing the box below raises its Resize while the top box is still being given its picture.
    // Fitting the box raises Resize, whose handler here has the last word on the picture. The box is 210 twips high for a
    // picture 10 pixels high, and only then does the handler act.
    [AvaloniaTheory]
    [InlineData("Set Picture1.Picture = LoadPicture()", "Picture1.Picture.Type", "0")]
    [InlineData("Set Picture2.Picture = LoadPicture(@x.jpg@)\nSet Picture1.Picture = Picture2.Picture", "Picture1.Picture Is Picture2.Picture", "True")]
    public void A_picture_a_Resize_handler_gives_or_clears_stays(string handler, string read, string expected)
    {
        static string Files(string code) => System.Text.RegularExpressions.Regex.Replace(code, "@(.*?)@", name => LoadPictureFileTests.Literal(
            Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "SavePicture", name.Groups[1].Value)));
        var blocks = string.Join("\n", Picture(1, 1, 0, 12015, 1215, extra: "AutoSize = -1"), Picture(2, 3, 1, 900, 1800, top: 1215));
        var run = Run(blocks, """
            Form1.Show
            Form1.Assign
            """, menu: false, boxes: 2, clientWidth: 12000, code: Files($"""
            Public Sub Assign()
                Set Picture1.Picture = LoadPicture(@x24.bmp@)
                Debug.Print "after|" & ({read}) & "|" & Picture1.Height
            End Sub
            """), picture2Resize: Files($"""
            If Picture1.Height = 210 Then
                {handler}
                Debug.Print "inside|" & ({read})
            End If
            """));

        run.Log.Where(line => line.StartsWith("inside|", StringComparison.Ordinal) || line.StartsWith("after|", StringComparison.Ordinal))
            .Should().Equal("inside|" + expected, $"after|{expected}|210");
    }

    // Only a box that isn't aligned, or is at the top, was measured (#922).
    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Clearing_the_picture_of_a_box_at_another_edge_is_refused(int align)
    {
        var run = Run(Picture(1, align, 0, 900, 900, extra: """
            AutoSize = -1
            Picture = "Form1.frx":0000
            """), "Form1.Show", load: "Set Picture1.Picture = Nothing", menu: false, boxes: 1, expectRefusal: true,
            frx: PictureLimitTests.Record(PictureBoxAutoSizeTests.Bitmap32By16()));

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>();
    }

    [AvaloniaTheory]
    [InlineData(1, 1, "480|240")]
    [InlineData(1, 3, "32|16")]
    [InlineData(1.5, 1, "480|240")]
    [InlineData(1.5, 3, "32|16")]
    public void Unaligned_autosize_fits_both_sides_and_preserves_scale_units(double scaling, int scaleMode, string scale)
    {
        var run = Run(Picture(1, 0, 0, 1575, 1215, extra: $"""
            Picture = "Form1.frx":0000
            ScaleMode = {scaleMode}
            """), "Form1.Show", load: """
            Picture1.AutoSize = True
            Debug.Print "fit|" & Picture1.Width & "|" & Picture1.Height & "|" & Picture1.ScaleWidth & "|" & Picture1.ScaleHeight
            """, scaling: scaling, menu: false, boxes: 1, frx: PictureLimitTests.Record(PictureBoxAutoSizeTests.Bitmap32By16()));

        run.Log.Should().ContainSingle(line => line.StartsWith("fit|", StringComparison.Ordinal))
            .Which.Should().Be("fit|540|300|" + scale);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Resizing_and_assigning_picture_boxes_under_a_menu(double scaling)
    {
        var run = Run(Form1(savedAtLayout: false), $$"""
            Form1.Show
            Debug.Print "Show returned"
            {{ReadBoxes}}
            Form1.Picture1.Height = 1200
            {{ReadBoxes}}
            Form1.Picture2.Visible = False
            {{ReadBoxes}}
            Form1.Width = Form1.Width + 1500
            {{ReadBoxes}}
            Form1.Height = Form1.Height + 600
            {{ReadBoxes}}
            Form1.Picture3.Width = 1500
            {{ReadBoxes}}
            Form1.Picture2.Visible = True
            {{ReadBoxes}}
            """, scaling: scaling, logActivation: true);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            "Show returned", "Activate",
            "4560|3015", "True|0|0|4560|600", "True|0|2715|4560|300", "True|0|600|900|2115",
            "P3 Resize|900|1515", "P1 Resize|4560|1200",
            "4560|3015", "True|0|0|4560|1200", "True|0|2715|4560|300", "True|0|1200|900|1515",
            "P3 Resize|900|1815",
            "4560|3015", "True|0|0|4560|1200", "False|0|2715|4560|300", "True|0|1200|900|1815",
            "Form Resize|6060|3015", "P1 Resize|6060|1200", "P2 Resize|6060|300",
            "6060|3015", "True|0|0|6060|1200", "False|0|2715|6060|300", "True|0|1200|900|1815",
            "Form Resize|6060|3615", "P3 Resize|900|2415",
            "6060|3615", "True|0|0|6060|1200", "False|0|2715|6060|300", "True|0|1200|900|2415",
            "P3 Resize|1500|2415",
            "6060|3615", "True|0|0|6060|1200", "False|0|2715|6060|300", "True|0|1200|1500|2415",
            "P3 Resize|1500|2115",
            "6060|3615", "True|0|0|6060|1200", "True|0|3315|6060|300", "True|0|1200|1500|2115");
    }

    [AvaloniaFact]
    public void Events_follow_the_edges_with_names_file_order_and_TabIndex_permuted()
    {
        var run = Run(string.Join("\n", Picture(1, 3, 1, 900, 2115, 600),
            Picture(3, 1, 0, 4560, 600), Picture(2, 2, 2, 4560, 300, 2715)), """
            Form1.Show
            DoEvents
            Form1.Width = Form1.Width + 1500
            DoEvents
            Form1.Picture3.Height = 1200
            DoEvents
            Form1.Picture2.Height = 600
            DoEvents
            Debug.Print Form1.Picture2.Left & "|" & Form1.Picture2.Top
            """);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P3 Resize|4560|600", "P2 Resize|4560|300", "P1 Resize|900|2115",
            "Form Resize|6060|3015", "P3 Resize|6060|600", "P2 Resize|6060|300",
            "P1 Resize|900|1515", "P3 Resize|6060|1200",
            "P1 Resize|900|1215", "P2 Resize|6060|600", "0|2415");
    }

    [AvaloniaFact]
    public void Without_a_menu_increasing_height_moves_the_bottom_box_without_raising_its_Resize()
    {
        var run = Run(Form1(savedAtLayout: false), $$"""
            Form1.Show
            DoEvents
            Form1.Width = Form1.Width + 1500
            DoEvents
            Form1.Height = Form1.Height + 600
            {{ReadBoxes}}
            """, menu: false);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            "Form Resize|6060|3015", "P1 Resize|6060|600", "P2 Resize|6060|300",
            "Form Resize|6060|3615", "P3 Resize|900|2715",
            "6060|3615", "True|0|0|6060|600", "True|0|3315|6060|300", "True|0|600|900|2715");
    }

    private const string Form5Steps = $$"""
        Form1.Show
        DoEvents
        Form1.Picture1.Visible = False
        {{ReadBoxes}}
        Form1.Width = Form1.Width + 1500
        {{ReadBoxes}}
        Form1.Height = Form1.Height + 600
        {{ReadBoxes}}
        Form1.Picture1.Visible = True
        {{ReadBoxes}}
        Form1.Picture3.Visible = False
        {{ReadBoxes}}
        Form1.Picture1.Height = 900
        {{ReadBoxes}}
        Form1.Height = Form1.Height + 600
        {{ReadBoxes}}
        Form1.Picture3.Visible = True
        {{ReadBoxes}}
        """;

    [AvaloniaFact]
    public void Hidden_top_and_left_boxes_resize_along_their_edges()
    {
        var run = Run(Form1(savedAtLayout: true), Form5Steps);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            "P3 Resize|900|2715",
            "4560|3015", "False|0|0|4560|600", "True|0|2715|4560|300", "True|0|0|900|2715",
            "Form Resize|6060|3015", "P1 Resize|6060|600", "P2 Resize|6060|300",
            "6060|3015", "False|0|0|6060|600", "True|0|2715|6060|300", "True|0|0|900|2715",
            "Form Resize|6060|3615", "P3 Resize|900|3315",
            "6060|3615", "False|0|0|6060|600", "True|0|3315|6060|300", "True|0|0|900|3315",
            "P3 Resize|900|2715",
            "6060|3615", "True|0|0|6060|600", "True|0|3315|6060|300", "True|0|600|900|2715",
            "6060|3615", "True|0|0|6060|600", "True|0|3315|6060|300", "False|0|600|900|2715",
            "P3 Resize|900|2415", "P1 Resize|6060|900",
            "6060|3615", "True|0|0|6060|900", "True|0|3315|6060|300", "False|0|900|900|2415",
            "Form Resize|6060|4215", "P3 Resize|900|3015",
            "6060|4215", "True|0|0|6060|900", "True|0|3915|6060|300", "False|0|900|900|3015",
            "6060|4215", "True|0|0|6060|900", "True|0|3915|6060|300", "True|0|900|900|3015");
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Native_resize_dispatches_form_Resize_before_picture_box_Resizes(double scaling)
    {
        // The window size below counts the 20-DIP menu bar inside the window. On macOS a running form's menu is the system
        // menu bar (FormNativeMenu.UseSystemMenuBar), so the same size gives the client 300 twips more (#7459). Pin the
        // in-window bar; what the macOS path should read is #7463.
        var systemMenuBar = FormNativeMenu.UseSystemMenuBar;
        FormNativeMenu.UseSystemMenuBar = false;
        MDIChildRuntimeTests.Result run;
        try
        {
            run = Run(Form1(savedAtLayout: true), Form5Steps + "\nDebug.Print \"before native resize\"", scaling: scaling, input: window =>
            {
                // Form5 step 10, with 41 DIPs of height growth so 342 DIPs including the menu is whole at either scale.
                typeof(IWindowImpl).GetMethod("Resize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                    .Invoke(window.PlatformImpl, [new Size(504, 342), WindowResizeReason.User]);
                Dispatcher.UIThread.RunJobs();
                window.ExecuteSub("ReadBoxes");
            });
        }
        finally
        {
            FormNativeMenu.UseSystemMenuBar = systemMenuBar;
        }

        var beforeResize = run.Log.IndexOf("before native resize");
        beforeResize.Should().BeGreaterThanOrEqualTo(0);
        run.Log.GetRange(beforeResize, run.Log.Count - beforeResize).Should().Equal(
            "before native resize",
            "Form Resize|7560|4830", "P1 Resize|7560|900", "P2 Resize|7560|300", "P3 Resize|900|3630",
            "7560|4830", "True|0|0|7560|900", "True|0|4530|7560|300", "True|0|900|900|3630");
    }

    [AvaloniaFact]
    public void Assigning_Height_in_Form_Load_raises_the_first_layout_events_before_Show()
    {
        var run = Run(Form1(savedAtLayout: true), """
            Form1.Show
            Debug.Print "Show returned"
            DoEvents
            """, load: """
            Debug.Print "before assignment"
            Picture1.Height = 1200
            Debug.Print "after assignment"
            """);

        run.Log.Should().Equal("before assignment",
            "P1 Resize|4560|1200", "P2 Resize|4560|300", "P3 Resize|900|1515", "P1 Resize|4560|1200",
            "after assignment", "Form Resize|4560|3015", "Show returned");
    }

    // #7168, FormW and FormV: docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md.
    [AvaloniaFact]
    public void Resizing_the_form_in_Form_Load_raises_the_form_Resize_then_the_boxes_before_Show()
    {
        var run = Run(Form2(), """
            Form1.Show
            Debug.Print "Show returned"
            """, load: """
            Width = Width + 1500
            Debug.Print "assignment returned"
            ReadBoxes
            """, menu: false);

        run.Log.Should().Equal(
            "Form Resize|6060|3015", "P1 Resize|6060|600", "P2 Resize|6060|300", "P3 Resize|900|2115",
            "assignment returned",
            "6060|3015", "False|0|0|6060|600", "False|0|2715|6060|300", "False|0|600|900|2115",
            "Form Resize|6060|3015", "Show returned");
    }

    [AvaloniaFact]
    public void Hiding_a_box_in_Form_Load_raises_the_boxes_Resize_before_Show()
    {
        var run = Run(Form2(), """
            Form1.Show
            Debug.Print "Show returned"
            """, load: """
            Picture2.Visible = False
            Debug.Print "assignment returned"
            ReadBoxes
            """, menu: false);

        run.Log.Should().Equal(
            "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2415",
            "assignment returned",
            "4560|3015", "False|0|0|4560|600", "False|0|2715|4560|300", "False|0|600|900|2415",
            "Form Resize|4560|3015", "Show returned");
    }

    // #7168, FormA, FormB and FormN: docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md.
    [AvaloniaTheory]
    [InlineData("Picture1.Width = 3000", 387, "Width")]
    [InlineData("Picture2.Width = 3000", 387)]
    [InlineData("Picture1.Left = 300", 387, "Left")]
    [InlineData("Picture2.Left = 300", 387, "Left")]
    [InlineData("Picture3.Height = 1000", 387, "Height")]
    [InlineData("Picture3.Top = 300", 387)]
    [InlineData("Picture1.Width = Form1.Picture1.Width", 387, "Width")]
    [InlineData("Picture1.Top = 300", 0)]
    [InlineData("Picture2.Top = 300", 0)]
    [InlineData("Picture3.Left = 300", 0)]
    [InlineData("Picture3.Move 120, 120", 0)]
    [InlineData("Picture1.Move 0, 0, 3000", 0)]
    [InlineData("Picture1.Move 300", 0)]
    public void Aligned_box_assignments_that_do_not_set_thickness_leave_the_layout_unchanged(
        string statement, int number, string? member = null)
    {
        var run = Run(Form2(), $"""
            Form1.Show
            DoEvents
            {ReadError("Form1." + statement, member)}
            Form1.ReadBoxes
            """, menu: false);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            ExpectedError(number, member),
            "4560|3015", "True|0|0|4560|600", "True|0|2715|4560|300", "True|0|600|900|2115");
    }

    [AvaloniaFact]
    public void Refusing_Width_in_Form_Load_leaves_the_first_box_Resizes_for_Show()
    {
        var run = Run(Form2(), """
            Form1.Show
            Debug.Print "Show returned"
            """, load: $"""
            {ReadError("Picture1.Width = 3000", "Width")}
            ReadBoxes
            """, menu: false);

        run.Log.Should().Equal(
            ExpectedError(387, "Width"),
            "4560|3015", "False|0|0|4560|600", "False|0|2715|4560|300", "False|0|600|900|2115",
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            "Show returned");
    }

    [AvaloniaFact]
    public void Refusing_Width_on_a_loaded_form_does_not_change_the_layout()
    {
        var run = Run(Form2(), $"""
            Load Form1
            {ReadError("Form1.Picture1.Width = 3000", "Width")}
            Form1.ReadBoxes
            """, menu: false);

        run.Log.Should().Equal(
            ExpectedError(387, "Width"),
            "4560|3015", "False|0|0|4560|600", "False|0|2715|4560|300", "False|0|600|900|2115");
    }

    [AvaloniaFact]
    public void Refusing_Width_on_a_hidden_box_does_not_change_the_layout()
    {
        var run = Run(Form2(), $"""
            Form1.Show
            DoEvents
            Form1.Picture1.Visible = False
            {ReadError("Form1.Picture1.Width = 3000", "Width")}
            Form1.ReadBoxes
            """, menu: false);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            "P3 Resize|900|2715", ExpectedError(387, "Width"),
            "4560|3015", "False|0|0|4560|600", "True|0|2715|4560|300", "True|0|0|900|2715");
    }

    [AvaloniaFact]
    public void Moving_the_top_box_sets_only_its_Height_and_raises_the_left_Resize_first()
    {
        var run = Run(Form2(), $"""
            Form1.Show
            DoEvents
            {ReadError("Form1.Picture1.Move 0, 0, 4560, 900")}
            Form1.ReadBoxes
            """, menu: false);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            "P3 Resize|900|1815", "P1 Resize|4560|900", "0",
            "4560|3015", "True|0|0|4560|900", "True|0|2715|4560|300", "True|0|900|900|1815");
    }

    [AvaloniaFact]
    public void Moving_the_left_box_sets_only_its_Width()
    {
        var run = Run(Form2(), $"""
            Form1.Show
            DoEvents
            Form1.Picture1.Height = 900
            {ReadError("Form1.Picture3.Move 0, 600, 1500")}
            Form1.ReadBoxes
            """, menu: false);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            "P3 Resize|900|1815", "P1 Resize|4560|900",
            "P3 Resize|1500|1815", "0",
            "4560|3015", "True|0|0|4560|900", "True|0|2715|4560|300", "True|0|900|1500|1815");
    }

    private static string ReadError(string statement, string? member = null) => $"""
        On Error Resume Next
        {statement}
        Debug.Print CStr(Err.Number){(member is null ? "" : """ & "|" & Err.Description""")}
        On Error GoTo 0
        """;

    private static string ExpectedError(int number, string? member) =>
        member is null ? number.ToString() : $"{number}|'{member}' property can't be set on this control";

    [AvaloniaFact]
    public void Form_Load_reads_the_saved_dimensions_when_the_boxes_are_already_at_layout()
    {
        var run = Run(Form2(), "Load Form1", load: "ReadBoxes");
        run.Log.Should().Equal("4560|3015", "False|0|0|4560|600", "False|0|2715|4560|300", "False|0|600|900|2115");
    }

    [AvaloniaFact]
    public void Boxes_saved_at_layout_raise_Resize_in_edge_order_on_Show_and_after_a_Height_assignment()
    {
        var run = Run(Form2(), """
            Form1.Show
            DoEvents
            Form1.Picture1.Height = 1200
            DoEvents
            Form1.ReadBoxes
            """);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115",
            "P3 Resize|900|1515", "P1 Resize|4560|1200",
            "4560|3015", "True|0|0|4560|1200", "True|0|2715|4560|300", "True|0|1200|900|1515");
    }

    // A box that gets longer or thicker is painted, after its Resize and after the form. VB6 also paints one on the bottom or the right again when the form gets smaller there,
    // which isn't done here. docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md, s151.
    [AvaloniaTheory]
    [InlineData(1, "Height", "wider form box, narrower, higher form, lower, both form box, thicker box, hidden form, larger form, shown box")]
    [InlineData(2, "Height", "wider form box, narrower, higher form, lower, both form box, thicker box, hidden form, larger form, shown box")]
    [InlineData(3, "Width", "wider form, narrower, higher form box, lower, both form box, thicker box, hidden form, larger form, shown box")]
    [InlineData(4, "Width", "wider form, narrower, higher form box, lower, both form box, thicker box, hidden form, larger form, shown box")]
    public void A_box_that_grows_is_painted(int edge, string thickness, string expected)
    {
        var steps = new (string Name, string Code)[]
        {
            ("wider", "Form1.Width = Form1.Width + 600"), ("narrower", "Form1.Width = Form1.Width - 900"),
            ("higher", "Form1.Height = Form1.Height + 600"), ("lower", "Form1.Height = Form1.Height - 900"),
            ("both", "Form1.Move Form1.Left, Form1.Top, Form1.Width + 300, Form1.Height + 300"),
            ("thicker", $"Form1.Picture1.{thickness} = Form1.Picture1.{thickness} + 200"),
            ("hidden", "Form1.Picture1.Visible = False"),
            ("larger", "Form1.Move Form1.Left, Form1.Top, Form1.Width + 300, Form1.Height + 300"),
            ("shown", "Form1.Picture1.Visible = True"),
        };
        var run = Run(Picture(1, edge, 0, edge > 2 ? 900 : 4560, edge > 2 ? 3015 : 600),
            "Form1.Show\nDoEvents\n" + string.Concat(steps.Select(step => $"Debug.Print \"{step.Name}\"\n{step.Code}\nDoEvents\n")), menu: false, boxes: 1,
            code: "Private Sub Form_Paint()\nDebug.Print \"form\"\nEnd Sub\nPrivate Sub Picture1_Paint()\nDebug.Print \"box\"\nEnd Sub\n");

        var seen = run.Log.Where(line => !line.Contains("Resize")).ToList();
        seen.Take(2).Should().Equal("form", "box");
        string.Join(" ", seen.Skip(2)).Should().Be(expected.Replace(",", ""));
    }

    // With the form it's painted once: as it shows, also where the box was saved shorter than the form is, and minimised and back.
    [AvaloniaTheory]
    [InlineData(4560)]
    [InlineData(3000)]
    public void A_box_is_painted_once_with_its_form(int width)
    {
        var run = Run(Picture(1, 1, 0, width, 600), "Form1.Show\nDoEvents\nForm1.WindowState = 1\nDoEvents\nDebug.Print \"back\"\nForm1.WindowState = 0\nDoEvents\n", menu: false, boxes: 1,
            code: "Private Sub Form_Paint()\nDebug.Print \"form\"\nEnd Sub\nPrivate Sub Picture1_Paint()\nDebug.Print \"box\"\nEnd Sub\n");
        run.Log.Where(line => !line.Contains("Resize")).Should().Equal("form", "box", "back", "form", "box");
    }

    private static string FormR() => string.Join("\n",
        Picture(3, 3, 3, 1200, 2115, 600), Picture(1, 4, 1, 900, 2115, 600, left: 3660),
        Picture(4, 2, 0, 4560, 300, 2715), Picture(2, 1, 2, 4560, 600));

    // #7168, FormR: docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void The_right_box_follows_both_dimensions_and_resizes_last_in_edge_order(double scaling)
    {
        var run = Run(FormR(), $$"""
            Form1.Show
            {{ReadBoxes}}
            Form1.Picture2.Height = 1200
            {{ReadBoxes}}
            Form1.Picture1.Width = 1500
            {{ReadBoxes}}
            Form1.Width = Form1.Width + 1500
            {{ReadBoxes}}
            Form1.Height = Form1.Height + 600
            {{ReadBoxes}}
            """, scaling: scaling, menu: false, boxes: 4);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P2 Resize|4560|600", "P4 Resize|4560|300", "P3 Resize|1200|2115", "P1 Resize|900|2115",
            "4560|3015", "True|3660|600|900|2115", "True|0|0|4560|600", "True|0|600|1200|2115", "True|0|2715|4560|300",
            "P3 Resize|1200|1515", "P1 Resize|900|1515", "P2 Resize|4560|1200",
            "4560|3015", "True|3660|1200|900|1515", "True|0|0|4560|1200", "True|0|1200|1200|1515", "True|0|2715|4560|300",
            "P1 Resize|1500|1515",
            "4560|3015", "True|3060|1200|1500|1515", "True|0|0|4560|1200", "True|0|1200|1200|1515", "True|0|2715|4560|300",
            "Form Resize|6060|3015", "P2 Resize|6060|1200", "P4 Resize|6060|300",
            "6060|3015", "True|4560|1200|1500|1515", "True|0|0|6060|1200", "True|0|1200|1200|1515", "True|0|2715|6060|300",
            "Form Resize|6060|3615", "P3 Resize|1200|2115", "P1 Resize|1500|2115",
            "6060|3615", "True|4560|1200|1500|2115", "True|0|0|6060|1200", "True|0|1200|1200|2115", "True|0|3315|6060|300");
    }

    // #7168, FormB: docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md.
    [AvaloniaTheory]
    [InlineData("Height = 1000", 387)]
    [InlineData("Top = 300", 387, "Top")]
    [InlineData("Left = 300", 0)]
    public void Right_box_assignments_leave_its_position_and_size_unchanged(string statement, int number, string? member = null)
    {
        var run = Run(FormR(), $"""
            Form1.Show
            DoEvents
            Debug.Print "assigning"
            {ReadError("Form1.Picture1." + statement, member)}
            Form1.ReadBoxes
            """, menu: false, boxes: 4);

        var assigning = run.Log.IndexOf("assigning");
        assigning.Should().BeGreaterThanOrEqualTo(0);
        run.Log.GetRange(assigning, run.Log.Count - assigning).Should().Equal(
            "assigning", ExpectedError(number, member),
            "4560|3015", "True|3660|600|900|2115", "True|0|0|4560|600", "True|0|600|1200|2115", "True|0|2715|4560|300");
    }

    [AvaloniaFact]
    public void Align_reads_the_saved_edge_on_each_box_directly_on_the_form()
    {
        var run = Run(FormR(), """
            Form1.Show
            DoEvents
            Debug.Print Form1.Picture2.Align & "|" & Form1.Picture4.Align & "|" & Form1.Picture3.Align & "|" & Form1.Picture1.Align
            """, menu: false, boxes: 4);

        run.Log[^1].Should().Be("1|2|3|4");
    }

    // #7168, FormH: docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md.
    private static string FormH() => string.Join("\n",
        Picture(1, 1, 1, 4560, 600, extra: "Visible = 0"), Picture(3, 3, 0, 900, 2115, 600),
        Picture(2, 2, 2, 4560, 300, 2715));

    [AvaloniaFact]
    public void A_box_hidden_at_load_resizes_on_Show_and_reserves_space_only_when_made_visible()
    {
        var run = Run(FormH(), $$"""
            Form1.Show
            {{ReadBoxes}}
            Form1.Picture1.Visible = True
            {{ReadBoxes}}
            """, menu: false);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2715",
            "4560|3015", "False|0|0|4560|600", "True|0|2715|4560|300", "True|0|0|900|2715",
            "P3 Resize|900|2115",
            "4560|3015", "True|0|0|4560|600", "True|0|2715|4560|300", "True|0|600|900|2115");
    }

    // Inferred in #7168 by applying FormV's measured first-layout rule to FormH.
    [AvaloniaFact]
    public void Showing_a_box_hidden_at_load_raises_the_first_box_Resizes_before_Form_Load_returns()
    {
        var run = Run(FormH(), """
            Form1.Show
            Debug.Print "Show returned"
            """, load: """
            Picture1.Visible = True
            Debug.Print "assignment returned"
            """, menu: false);

        run.Log.Should().Equal(
            "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|2115", "assignment returned",
            "Form Resize|4560|3015", "Show returned");
    }

    private static string FormC() => $"""
           Begin VB.Frame Frame1
              Left = 0
              Top = 0
              Width = 3600
              Height = 1800
              TabIndex = 0
        {Picture(1, 1, 0, 2760, 600, 240, left: 120)}
        {Picture(2, 0, 1, 1200, 450, 1020, left: 300)}
           End
        """;

    // #7168, FormC: docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md.
    [AvaloniaFact]
    public void Pictures_in_a_Frame_read_Align_zero_and_keep_their_saved_positions_after_form_resize()
    {
        var run = Run(FormC(), $$"""
            Form1.Show
            DoEvents
            Debug.Print Form1.Picture1.Align & "|" & Form1.Picture2.Align
            {{ReadBoxes}}
            Form1.Width = Form1.Width + 1500
            {{ReadBoxes}}
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "0|0",
            "4560|3015", "True|120|240|2760|600", "True|300|1020|1200|450",
            "Form Resize|6060|3015",
            "6060|3015", "True|120|240|2760|600", "True|300|1020|1200|450");
    }

    [AvaloniaTheory]
    [InlineData("1")]
    [InlineData("vbAlignTop")]
    public void Assigning_Align_inside_a_Frame_has_no_error_or_effect(string top)
    {
        var run = Run(FormC(), $"""
            Form1.Show
            DoEvents
            {ReadError("Form1.Picture2.Align = " + top)}
            Debug.Print CStr(Form1.Picture2.Align)
            """, menu: false, boxes: 2);

        run.Log.Should().Equal("Form Resize|4560|3015", "0", "0");
    }

    // Inferred in #7168: the Frame's box is unaligned, so it does not take part in the form's layout.
    [AvaloniaFact]
    public void A_picture_in_a_Frame_does_not_stop_a_top_box_from_following_its_form()
    {
        var run = Run(FormC() + "\n" + Picture(3, 1, 1, 4560, 600), $$"""
            Form1.Show
            {{ReadBoxes}}
            Form1.Width = Form1.Width + 1500
            {{ReadBoxes}}
            """, menu: false);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P3 Resize|4560|600",
            "4560|3015", "True|120|240|2760|600", "True|300|1020|1200|450", "True|0|0|4560|600",
            "Form Resize|6060|3015", "P3 Resize|6060|600",
            "6060|3015", "True|120|240|2760|600", "True|300|1020|1200|450", "True|0|0|6060|600");
    }

    private static string FormE(string middleBoxExtra = "") => string.Join("\n",
        Picture(2, 1, 2, 4560, 450, 600, extra: middleBoxExtra),
        Picture(3, 1, 0, 4560, 600),
        Picture(1, 1, 1, 4560, 300, 1050),
        Picture(4, 3, 3, 900, 1665, 1350));

    private static string FormS() => string.Join("\n",
        Picture(1, 1, 2, 4560, 600, 300),
        Picture(3, 1, 0, 4560, 450, 900),
        Picture(2, 1, 1, 4560, 300),
        Picture(5, 2, 3, 4560, 450, 2265),
        Picture(4, 2, 4, 4560, 300, 2715),
        Picture(7, 3, 5, 900, 915, 1350, left: 600),
        Picture(6, 3, 6, 600, 915, 1350));

    private static readonly string[] FormSShow =
    [
        "Form Resize|4560|3015", "P2 Resize|4560|300", "P1 Resize|4560|600", "P3 Resize|4560|450",
        "P4 Resize|4560|300", "P5 Resize|4560|450", "P6 Resize|600|915", "P7 Resize|900|915",
    ];

    // #7168, FormE and FormS: docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md, "Several boxes on one edge".
    [AvaloniaFact]
    public void Shared_top_boxes_stack_by_saved_position_and_close_the_gap_when_one_is_hidden()
    {
        var run = Run(FormE(), $$"""
            Form1.Show
            {{ReadBoxes}}
            Form1.Picture2.Visible = False
            {{ReadBoxes}}
            Form1.Picture1.Height = 900
            {{ReadBoxes}}
            """, menu: false, boxes: 4);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P3 Resize|4560|600", "P2 Resize|4560|450", "P1 Resize|4560|300", "P4 Resize|900|1665",
            "4560|3015", "True|0|1050|4560|300", "True|0|600|4560|450", "True|0|0|4560|600", "True|0|1350|900|1665",
            "P4 Resize|900|2115",
            "4560|3015", "True|0|600|4560|300", "False|0|600|4560|450", "True|0|0|4560|600", "True|0|900|900|2115",
            "P4 Resize|900|1515", "P1 Resize|4560|900",
            "4560|3015", "True|0|600|4560|900", "False|0|600|4560|450", "True|0|0|4560|600", "True|0|1500|900|1515");
    }

    // FormE's re-show row, in the #7168 ordinary-form oracle.
    [AvaloniaFact]
    public void Showing_a_hidden_box_on_a_shared_top_edge_puts_it_back_at_its_position()
    {
        var run = Run(FormE(), $"""
            Form1.Show
            Form1.Picture2.Visible = False
            Form1.Picture1.Height = 900
            Debug.Print "before show"
            Form1.Picture2.Visible = True
            {ReadBar("Picture1")}
            {ReadBar("Picture2")}
            {ReadBar("Picture4")}
            """, menu: false, boxes: 4);

        run.Log.SkipWhile(line => line != "before show").Should().Equal(
            "before show", "P4 Resize|900|1065", "0|1050|4560|900", "0|600|4560|450", "0|1950|900|1065");
    }

    // Inferred in #7168: Visible = True on a box already showing re-shows nothing, so it neither refuses nor moves a box.
    [AvaloniaFact]
    public void Showing_a_visible_box_on_a_shared_edge_changes_nothing()
    {
        var run = Run(FormE(), $$"""
            Form1.Show
            DoEvents
            Debug.Print "assigning"
            Form1.Picture2.Visible = True
            {{ReadBoxes}}
            """, menu: false, boxes: 4);

        var assigning = run.Log.IndexOf("assigning");
        assigning.Should().BeGreaterThanOrEqualTo(0);
        run.Log.GetRange(assigning, run.Log.Count - assigning).Should().Equal(
            "assigning",
            "4560|3015", "True|0|1050|4560|300", "True|0|600|4560|450", "True|0|0|4560|600", "True|0|1350|900|1665");
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Shared_top_bottom_and_left_edges_stack_by_saved_position_on_show_and_resize(double scaling)
    {
        var run = Run(FormS(), $$"""
            Form1.Show
            {{ReadBoxes}}
            Form1.Height = Form1.Height + 600
            {{ReadBoxes}}
            Form1.Picture1.Visible = False
            {{ReadBoxes}}
            """, menu: false, boxes: 7, scaling: scaling);

        run.Log.Should().Equal([
            .. FormSShow,
            "4560|3015", "True|0|300|4560|600", "True|0|0|4560|300", "True|0|900|4560|450",
            "True|0|2715|4560|300", "True|0|2265|4560|450", "True|0|1350|600|915", "True|600|1350|900|915",
            "Form Resize|4560|3615", "P6 Resize|600|1515", "P7 Resize|900|1515",
            "4560|3615", "True|0|300|4560|600", "True|0|0|4560|300", "True|0|900|4560|450",
            "True|0|3315|4560|300", "True|0|2865|4560|450", "True|0|1350|600|1515", "True|600|1350|900|1515",
            "P6 Resize|600|2115", "P7 Resize|900|2115",
            "4560|3615", "False|0|300|4560|600", "True|0|0|4560|300", "True|0|300|4560|450",
            "True|0|3315|4560|300", "True|0|2865|4560|450", "True|0|750|600|2115", "True|600|750|900|2115"]);
    }

    // FormS's later run, in the #7168 ordinary-form oracle.
    [AvaloniaFact]
    public void A_hidden_outer_left_box_resizes_after_the_visible_box_and_returns_to_the_edge()
    {
        var run = Run(FormS(), """
            Form1.Show
            DoEvents
            Form1.Picture6.Visible = False
            Debug.Print Form1.Picture6.Left & "|" & Form1.Picture6.Top & "|" & Form1.Picture7.Left
            Form1.Height = Form1.Height + 600
            DoEvents
            Debug.Print Form1.Picture4.Top & "|" & Form1.Picture5.Top
            Form1.Picture6.Visible = True
            Debug.Print Form1.Picture6.Left & "|" & Form1.Picture7.Left
            """, menu: false, boxes: 7);

        run.Log.Should().Equal([
            .. FormSShow, "0|1350|0", "Form Resize|4560|3615", "P7 Resize|900|1515", "P6 Resize|600|1515", "3315|2865",
            "0|600"]);
    }

    // FormS's later run, in the #7168 ordinary-form oracle.
    [AvaloniaFact]
    public void Hiding_then_showing_an_outer_bottom_box_brings_it_back_inside()
    {
        var run = Run(FormS(), """
            Form1.Show
            DoEvents
            Form1.Height = Form1.Height + 600
            DoEvents
            Form1.Picture4.Visible = False
            Debug.Print Form1.Picture4.Top & "|" & Form1.Picture5.Top
            Form1.Picture4.Visible = True
            Debug.Print Form1.Picture4.Top & "|" & Form1.Picture5.Top
            """, menu: false, boxes: 7);

        run.Log.Should().Equal([
            .. FormSShow, "Form Resize|4560|3615", "P6 Resize|600|1515", "P7 Resize|900|1515",
            "P6 Resize|600|1815", "P7 Resize|900|1815", "3315|3165",
            "P6 Resize|600|1515", "P7 Resize|900|1515", "2865|3165"]);
    }

    // FormS's later run, in the #7168 ordinary-form oracle.
    [AvaloniaTheory]
    [InlineData("Picture3.Top = 0", "", "0|450|750|0|600")]
    [InlineData("Picture7.Left = 0", "", "900|0|300|900|0")]
    [InlineData("Picture3.Move 0, 0", "Form1.Picture3.Top = 0", "0|450|750|0|600")]
    public void Moving_a_box_across_a_shared_edge_takes_effect_at_the_statement(string statement, string setup, string positions)
    {
        var run = Run(FormS(), $"""
            Form1.Show
            {setup}
            Form1.{statement}
            With Form1
                Debug.Print .Picture3.Top & "|" & .Picture2.Top & "|" & .Picture1.Top & "|" & .Picture6.Left & "|" & .Picture7.Left
            End With
            """, menu: false, boxes: 7);

        run.Log.Should().Equal([.. FormSShow, positions]);
    }

    [AvaloniaTheory]
    [InlineData("Picture7.Move 0", "", "Move")]
    [InlineData("Picture3.Move 0, 0, 3000", "", "Move")]
    [InlineData("Picture3.Top = 0", "Form1.Picture3.Visible = False", "Top")]
    public void Unmeasured_shared_edge_changes_still_refuse_at_the_statement(string statement, string setup, string member)
    {
        var run = Run(FormS(), $"""
            Form1.Show
            {setup}
            Debug.Print "before"
            Form1.{statement}
            Debug.Print "after"
            """, menu: false, boxes: 7, expectRefusal: true);

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
            .Which.Message.Should().Be($"PictureBox.{member} (Align, #9362)");
        run.Log.Should().EndWith("before");
    }

    // The #7168 ordinary-form oracle leaves showing a box on a shared edge before Show unmeasured.
    [AvaloniaFact]
    public void A_box_saved_hidden_on_a_shared_edge_still_refuses_to_show_in_Form_Load()
    {
        var run = Run(FormE(middleBoxExtra: "Visible = 0"), "Form1.Show",
            load: "Picture2.Visible = True", menu: false, boxes: 4, expectRefusal: true);

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
            .Which.Message.Should().StartWith("PictureBox.Visible = True (Align,");
    }

    // Inferred in #7168 from the Width assignment on a top box alone at its edge.
    [AvaloniaFact]
    public void Setting_width_on_a_shared_top_edge_raises_387()
    {
        var run = Run(FormS(), $"""
            Form1.Show
            DoEvents
            {ReadError("Form1.Picture1.Width = 3000", "Width")}
            Debug.Print CStr(Form1.Picture1.Width)
            """, menu: false, boxes: 7);

        run.Log.Should().Equal([.. FormSShow, ExpectedError(387, "Width"), "4560"]);
    }

    // Inferred in #7168 from #7267's MDI rows and the measured box hidden at load in FormH.
    [AvaloniaFact]
    public void A_box_saved_hidden_on_a_shared_edge_takes_no_space()
    {
        var run = Run(FormE(middleBoxExtra: "Visible = 0"), $$"""
            Form1.Show
            {{ReadBoxes}}
            """, menu: false, boxes: 4);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P3 Resize|4560|600", "P1 Resize|4560|300", "P2 Resize|4560|450", "P4 Resize|900|2115",
            "4560|3015", "True|0|600|4560|300", "False|0|600|4560|450", "True|0|0|4560|600", "True|0|900|900|2115");
    }

    // Inferred in #7168 by mirroring FormS's measured left pair.
    [AvaloniaFact]
    public void Shared_right_boxes_stack_from_the_right_edge()
    {
        var run = Run(string.Join("\n",
            Picture(1, 4, 0, 900, 3015, left: 3060), Picture(2, 4, 1, 600, 3015, left: 3960)), $$"""
            Form1.Show
            {{ReadBoxes}}
            Form1.Width = Form1.Width + 1500
            {{ReadBoxes}}
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P2 Resize|600|3015", "P1 Resize|900|3015",
            "4560|3015", "True|3060|0|900|3015", "True|3960|0|600|3015",
            "Form Resize|6060|3015",
            "6060|3015", "True|4560|0|900|3015", "True|5460|0|600|3015");
    }

    // #7168's FormS reads each PictureBox's Align along with its bounds.
    [AvaloniaFact]
    public void Boxes_on_shared_edges_read_their_saved_Align()
    {
        var run = Run(FormS(), """
            Form1.Show
            DoEvents
            With Form1
                Debug.Print .Picture1.Align & "|" & .Picture2.Align & "|" & .Picture3.Align & "|" & .Picture4.Align & "|" & .Picture5.Align & "|" & .Picture6.Align & "|" & .Picture7.Align
            End With
            """, menu: false, boxes: 7);

        run.Log.Should().EndWith("1|1|1|2|2|3|3");
    }

    // #7168 leaves ties at their saved placement.
    [AvaloniaFact]
    public void Two_boxes_tied_at_the_same_saved_edge_keep_their_placement()
    {
        var run = Run(string.Join("\n",
            Picture(1, 2, 0, 900, 301, 2714), Picture(2, 2, 1, 1200, 600, 2415)), $$"""
            Form1.Show
            {{ReadBoxes}}
            Form1.Height = Form1.Height + 600
            {{ReadBoxes}}
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "4560|3015", "True|0|2714|900|301", "True|0|2415|1200|600",
            "Form Resize|4560|3615", "4560|3615", "True|0|2714|900|301", "True|0|2415|1200|600");
    }

    private const string Toolbar = """
        Begin MSComctlLib.Toolbar Toolbar1
           Align = 1
           Left = 0
           Top = 0
           Width = 4560
           Height = 420
           Appearance = 1
           ButtonHeight = 582
        End
        """;

    private const string StatusBar = """
        Begin MSComctlLib.StatusBar StatusBar1
           Align = 2
           Left = 0
           Top = 2640
           Width = 4560
           Height = 375
        End
        """;

    private static string FormT(bool toolbar = true, bool statusBar = true) => string.Join("\n",
        toolbar ? Toolbar : "", Picture(1, 1, 0, 4560, 600, toolbar ? 420 : 0),
        Picture(2, 3, 1, 900, 3015 - 600 - (toolbar ? 420 : 0) - (statusBar ? 375 : 0), toolbar ? 1020 : 600),
        statusBar ? StatusBar : "");

    private static string ReadBar(string name) => $"""
        With Form1.{name}
            Debug.Print .Left & "|" & .Top & "|" & .Width & "|" & .Height
        End With
        """;

    private static string FormWithSharedBars(bool pictureFirst) => string.Join("\n",
        Toolbar.Replace("Top = 0", $"Top = {(pictureFirst ? 600 : 0)}")
            .Replace("Height = 420", "Height = 630").Replace("ButtonHeight = 582", "ButtonHeight = 952"),
        Picture(1, 1, 0, 7005, 600, pictureFirst ? 0 : 630),
        Picture(2, pictureFirst ? 4 : 3, 1, 900, pictureFirst ? 3945 : 4395, 1230, left: pictureFirst ? 6105 : 0),
        pictureFirst ? Picture(3, 2, 2, 7005, 450, 5175) : "",
        StatusBar.Replace("Top = 2640", "Top = 5625"));

    // #9362's SP6 tables, native and p-code: https://github.com/hexide-io/HexIDE/issues/9362.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Moving_a_top_box_with_four_arguments_passes_the_Toolbar_and_raises_Resize_in_order(double scaling)
    {
        var run = Run(FormWithSharedBars(pictureFirst: false), $"""
            Form1.Show
            Debug.Print "move"
            Form1.Picture1.Move 0, 0, 3000, 900
            {ReadBar("Picture1")}
            {ReadBar("Toolbar1")}
            {ReadBar("Picture2")}
            """, menu: false, boxes: 2, scaling: scaling, clientWidth: 7005, clientHeight: 6000);

        run.Log.SkipWhile(line => line != "move").Should().Equal(
            "move", "P2 Resize|900|4095", "P1 Resize|7005|900", "0|0|7005|900", "0|900|7005|630", "0|1530|900|4095");
    }

    // #9362's SP6 hide/show rows, read again after each assignment.
    [AvaloniaTheory]
    [InlineData(false, "Picture1", 4995, 4395, 630, 0, 5625)]
    [InlineData(false, "Toolbar1", 5025, 4395, 630, 0, 5625)]
    [InlineData(true, "Picture1", 4545, 3945, 0, 600, 5625)]
    [InlineData(true, "StatusBar1", 4320, 3945, 0, 600, 5175)]
    public void Showing_a_shared_edge_control_orders_it_by_its_last_position(bool pictureFirst, string name,
        int hiddenHeight, int shownHeight, int pictureTop, int toolbarTop, int statusTop)
    {
        var run = Run(FormWithSharedBars(pictureFirst), $"""
            Form1.Show
            Debug.Print "hide"
            Form1.{name}.Visible = False
            Debug.Print "show"
            Form1.{name}.Visible = True
            {ReadBar("Picture1")}
            {ReadBar("Toolbar1")}
            {ReadBar("StatusBar1")}
            {(pictureFirst ? ReadBar("Picture3") : "")}
            """, menu: false, boxes: pictureFirst ? 3 : 2, clientWidth: 7005, clientHeight: 6000);

        string[] expected = [
            "hide", $"P2 Resize|900|{hiddenHeight}", "show", $"P2 Resize|900|{shownHeight}",
            $"0|{pictureTop}|7005|600", $"0|{toolbarTop}|7005|630", $"0|{statusTop}|7005|375",
            .. (pictureFirst ? new[] { $"0|{(name == "StatusBar1" ? 5550 : 5175)}|7005|450" } : [])];
        run.Log.SkipWhile(line => line != "hide").Should().Equal(expected);
    }

    // Apply the position and thickness rules in #9362 and the #7168 FormS rows.
    [AvaloniaTheory]
    [InlineData(1, "Top = 0", 600, 300, false)]
    [InlineData(1, "Move 120, 0", 600, 300, false)]
    [InlineData(1, "Move 120, 0, 1500, 750", 750, 300, true)]
    [InlineData(2, "Top = 2700", 600, 300, false)]
    [InlineData(2, "Move 120, 2700", 600, 300, false)]
    [InlineData(2, "Move 120, 2700, 1500, 750", 750, 300, true)]
    [InlineData(3, "Left = 0", 600, 300, false)]
    [InlineData(3, "Move 0, 120", 600, 300, false)]
    [InlineData(3, "Move 0, 120, 750, 1500", 750, 300, true)]
    public void An_inner_box_can_move_outside_its_neighbour(int edge, string statement, int thickness,
        int outerThickness, bool resize) =>
        CheckReorderedPair(edge, statement, thickness, outerThickness, resize);

    // #9362 asks for the left edge's rule mirrored at the right. The right-edge reorder itself is unmeasured.
    [AvaloniaTheory]
    [InlineData("Left = 3960", 600, false)]
    [InlineData("Move 3960, 120", 600, false)]
    [InlineData("Move 3960, 120, 750, 1500", 750, true)]
    public void An_inner_right_box_can_move_outside_its_neighbour_mirroring_the_left_edge(string statement,
        int thickness, bool resize) =>
        CheckReorderedPair(4, statement, thickness, 300, resize);

    private static void CheckReorderedPair(int edge, string statement, int thickness, int outerThickness, bool resize)
    {
        var horizontal = edge is 1 or 2;
        var run = Run(string.Join("\n",
            Picture(1, edge, 0, horizontal ? 4560 : outerThickness, horizontal ? outerThickness : 3015,
                top: edge == 2 ? 3015 - outerThickness : 0, left: edge == 4 ? 4560 - outerThickness : 0),
            Picture(2, edge, 1, horizontal ? 4560 : 600, horizontal ? 600 : 3015,
                top: edge == 1 ? outerThickness : edge == 2 ? 3015 - outerThickness - 600 : 0,
                left: edge == 3 ? outerThickness : edge == 4 ? 4560 - outerThickness - 600 : 0)), $"""
            Form1.Show
            Debug.Print "assign"
            Form1.Picture2.{statement}
            {ReadBar("Picture2")}
            {ReadBar("Picture1")}
            """, menu: false, boxes: 2);

        var expected = new List<string> { "assign" };
        if (resize)
            expected.Add(horizontal ? $"P2 Resize|4560|{thickness}" : $"P2 Resize|{thickness}|3015");
        expected.Add(edge switch
        {
            1 => $"0|0|4560|{thickness}",
            2 => $"0|{3015 - thickness}|4560|{thickness}",
            3 => $"0|0|{thickness}|3015",
            _ => $"{4560 - thickness}|0|{thickness}|3015",
        });
        expected.Add(edge switch
        {
            1 => $"0|{thickness}|4560|{outerThickness}",
            2 => $"0|{3015 - thickness - outerThickness}|4560|{outerThickness}",
            3 => $"{thickness}|0|{outerThickness}|3015",
            _ => $"{4560 - thickness - outerThickness}|0|{outerThickness}|3015",
        });
        run.Log.SkipWhile(line => line != "assign").Should().Equal(expected);
    }

    [AvaloniaFact]
    public void A_side_box_Resize_handler_can_hide_the_picture_that_just_moved()
    {
        var run = Run(FormWithSharedBars(pictureFirst: false), $"""
            Form1.Show
            Debug.Print "move"
            Form1.Picture1.Move 0, 0, 3000, 900
            {ReadBar("Toolbar1")}
            {ReadBar("Picture2")}
            Debug.Print Form1.Picture1.Visible
            Form1.Picture1.Visible = True
            {ReadBar("Picture1")}
            {ReadBar("Toolbar1")}
            """, menu: false, boxes: 2, clientWidth: 7005, clientHeight: 6000, picture2Resize: """
                If Picture2.Height = 4095 And Not HidPicture Then
                    HidPicture = True
                    Picture1.Visible = False
                End If
            """, code: "Private HidPicture As Boolean");

        run.Log.SkipWhile(line => line != "move").Should().Equal(
            "move", "P2 Resize|900|4095", "P2 Resize|900|4995", "P1 Resize|7005|900",
            "0|0|7005|630", "0|630|900|4995", "False", "P2 Resize|900|4095", "0|0|7005|900", "0|900|7005|630");
    }

    // Exercise #9362's ordering rule against the actual form after each statement.
    [AvaloniaFact]
    public void Two_hundred_shared_edge_changes_keep_the_stacks_in_order_and_the_middle_clear()
    {
        var random = new Random(9362);
        var main = new List<string> { "Form1.Show" };
        var expected = new List<string>();
        int[] heights = [300, 450, 600];
        int[] tops = [0, 300, 750];
        bool[] visible = [true, true, true];
        int[] order = [0, 1, 2];
        var width = 4560;
        var height = 3015;
        int[] sizes = [300, 450, 600, 750];
        for (var step = 0; step < 200; step++)
        {
            var box = random.Next(3);
            var target = $"Form1.Picture{box + 1}";
            var preferred = -1;
            switch (random.Next(5))
            {
                case 0:
                    visible[box] = false;
                    main.Add($"{target}.Visible = False");
                    break;
                case 1:
                    if (!visible[box])
                        preferred = box;
                    visible[box] = true;
                    main.Add($"{target}.Visible = True");
                    break;
                case 2 when visible[box]:
                    heights[box] = sizes[random.Next(sizes.Length)];
                    main.Add($"{target}.Height = {heights[box]}");
                    break;
                case 3 when visible[box]:
                    preferred = box;
                    tops[box] = sizes[random.Next(sizes.Length)] - 450;
                    heights[box] = sizes[random.Next(sizes.Length)];
                    main.Add($"{target}.Move 0, {tops[box]}, 3000, {heights[box]}");
                    break;
                case 4 when random.Next(2) == 0:
                    width = 4500 + sizes[random.Next(sizes.Length)];
                    main.Add($"Form1.Width = Form1.Width + {width} - Form1.ScaleWidth");
                    break;
                default:
                    height = 3000 + sizes[random.Next(sizes.Length)];
                    main.Add($"Form1.Height = Form1.Height + {height} - Form1.ScaleHeight");
                    break;
            }

            order = order.OrderBy(i => tops[i]).ThenBy(i => i != preferred).ToArray();
            var middleTop = 0;
            foreach (var i in order.Where(i => visible[i]))
            {
                tops[i] = middleTop;
                middleTop += heights[i];
            }
            main.Add($"Debug.Print \"step {step}\"");
            main.Add(ReadBoxes);
            expected.Add($"step {step}");
            expected.Add($"{width}|{height}");
            for (var i = 0; i < 3; i++)
                expected.Add($"{visible[i]}|0|{tops[i]}|{width}|{heights[i]}");
            expected.Add($"True|0|{middleTop}|900|{height - middleTop}");
        }

        var run = Run(string.Join("\n", Picture(1, 1, 0, 4560, 300), Picture(2, 1, 1, 4560, 450, 300),
            Picture(3, 1, 2, 4560, 600, 750), Picture(4, 3, 3, 900, 1665, 1350)),
            string.Join("\n", main), menu: false, boxes: 4);
        run.Log.Where(line => !line.Contains(" Resize|", StringComparison.Ordinal)).Should().Equal(expected);
    }

    // #7168, FormT: docs/vb6-fidelity-oracle/aligned-pictureboxes-on-an-ordinary-form.md.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Aligned_boxes_share_the_form_with_a_Toolbar_and_a_StatusBar(double scaling)
    {
        var run = Run(FormT(), $"""
            Form1.Show
            {ReadBar("Toolbar1")}
            {ReadBar("Picture1")}
            {ReadBar("Picture2")}
            {ReadBar("StatusBar1")}
            Form1.Toolbar1.Visible = False
            {ReadBar("Picture1")}
            {ReadBar("Picture2")}
            Form1.Width = Form1.Width + 1500
            Debug.Print Form1.StatusBar1.Width & "|" & Form1.Toolbar1.Width
            Form1.StatusBar1.Visible = False
            {ReadBar("StatusBar1")}
            """, menu: false, boxes: 2, scaling: scaling);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|900|1620",
            "0|0|4560|420", "0|420|4560|600", "0|1020|900|1620", "0|2640|4560|375",
            "P2 Resize|900|2040", "0|0|4560|600", "0|600|900|2040",
            "Form Resize|6060|3015", "P1 Resize|6060|600", "6060|6060",
            "P2 Resize|900|2415", "0|2640|6060|375");
    }

    // Worked out from FormT (#7168) with one bar removed.
    [AvaloniaTheory]
    [InlineData(true, 420, 1020, 1995)]
    [InlineData(false, 0, 600, 2040)]
    public void Aligned_boxes_share_the_form_with_one_bar(bool toolbar, int boxTop, int sideTop, int sideHeight)
    {
        var bar = toolbar ? "Toolbar1" : "StatusBar1";
        var barTop = toolbar ? 0 : 2640;
        var barHeight = toolbar ? 420 : 375;
        var run = Run(FormT(toolbar, statusBar: !toolbar), $"""
            Form1.Show
            {ReadBar(bar)}
            {ReadBar("Picture1")}
            {ReadBar("Picture2")}
            Form1.Width = Form1.Width + 1500
            {ReadBar(bar)}
            Form1.{bar}.Visible = False
            {ReadBar("Picture1")}
            {ReadBar("Picture2")}
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", $"P2 Resize|900|{sideHeight}",
            $"0|{barTop}|4560|{barHeight}", $"0|{boxTop}|4560|600", $"0|{sideTop}|900|{sideHeight}",
            "Form Resize|6060|3015", "P1 Resize|6060|600", $"0|{barTop}|6060|{barHeight}",
            "P2 Resize|900|2415", "0|0|6060|600", "0|600|900|2415");
    }

    // #9319 measures a Toolbar going inside the controls on its new edge. The expected Resize follows FormT (#7168).
    [AvaloniaFact]
    public void Moving_the_Toolbar_to_the_left_then_hiding_it_raises_only_the_size_changes()
    {
        var run = Run(FormT(), $"""
            Form1.Show
            Form1.Toolbar1.Align = 3
            {ReadBar("Picture2")}
            Form1.Toolbar1.Visible = False
            {ReadBar("Picture2")}
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|900|1620",
            "P2 Resize|900|2040", "0|600|900|2040", "0|600|900|2040");
    }

    // Preserve #9319's inside placement when an Align assignment precedes the re-show.
    [AvaloniaFact]
    public void A_hidden_Toolbar_assigned_to_an_occupied_edge_joins_its_inside_when_shown()
    {
        var run = Run(FormWithSharedBars(pictureFirst: false), $"""
            Form1.Show
            Form1.Toolbar1.Visible = False
            Form1.Toolbar1.Align = 0
            Form1.Toolbar1.Align = 1
            Debug.Print "show"
            Form1.Toolbar1.Visible = True
            {ReadBar("Picture1")}
            {ReadBar("Toolbar1")}
            """, menu: false, boxes: 2, clientWidth: 7005, clientHeight: 6000);

        run.Log.SkipWhile(line => line != "show").Should().Equal(
            "show", "P2 Resize|900|4395", "0|0|7005|600", "0|600|7005|630");
    }

    // #9319's "1, then 0" row measures a 660-twip populated bar. The PictureBox result follows FormT (#7168).
    [AvaloniaFact]
    public void Adding_buttons_to_the_Toolbar_resizes_the_left_box_at_the_statement()
    {
        var run = Run(FormT(), $"""
            Form1.Show
            Form1.Toolbar1.Buttons.Add , , "One"
            Form1.Toolbar1.Buttons.Add , , "Two"
            {ReadBar("Toolbar1")}
            {ReadBar("Picture1")}
            {ReadBar("Picture2")}
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|900|1620",
            "P2 Resize|900|1380", "0|0|4560|660", "0|660|4560|600", "0|1260|900|1380");
    }

    // #9319 and #7817 measure wrapping at 1800 twips and unwrapping at 6000. The host font determines the row count.
    [AvaloniaFact]
    public void A_wrapped_Toolbar_resizes_the_boxes_after_the_form_Resize()
    {
        var run = Run(FormT(), """
            Form1.Show
            With Form1.Toolbar1
                .Buttons.Add , , "Alpha"
                .Buttons.Add , , "Alpha"
                .Buttons.Add , , "Alpha"
                .Buttons.Add , , "Alpha"
                .Buttons.Add , , "Alpha"
            End With
            Debug.Print "narrow"
            Form1.Width = Form1.Width - 5205
            Debug.Print CStr(Form1.Toolbar1.Height)
            Form1.Width = Form1.Width + 4200
            """, menu: false, boxes: 2, clientWidth: 7005);

        var afterNarrow = run.Log.SkipWhile(line => line != "narrow").Skip(1).ToArray();
        afterNarrow.Should().HaveCount(7);
        var wrapped = int.Parse(afterNarrow[3], System.Globalization.CultureInfo.InvariantCulture);
        wrapped.Should().BeGreaterThan(660);
        afterNarrow.Should().Equal(
            "Form Resize|1800|3015", "P1 Resize|1800|600", $"P2 Resize|900|{Math.Max(0, 2040 - wrapped)}",
            wrapped.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "Form Resize|6000|3015", "P1 Resize|6000|600", "P2 Resize|900|1380");
    }

    // A PictureBox handler can change another bar using the same FormT layout (#7168).
    [AvaloniaFact]
    public void A_box_Resize_handler_can_start_another_bar_layout()
    {
        var run = Run(FormT(), """
            Form1.Show
            Form1.Toolbar1.Buttons.Add , , "One"
            Debug.Print "assignment returned"
            """, menu: false, boxes: 2, picture2Resize: """
            If Picture2.Height = 1380 Then StatusBar1.Height = 600
            """);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|900|1620",
            "P2 Resize|900|1380", "P2 Resize|900|1155", "assignment returned");
    }

    // Worked out from the aligned StatusBar Height and Align rows (#7861) and FormT (#7168).
    [AvaloniaFact]
    public void Changing_StatusBar_height_and_alignment_resizes_the_left_box_at_each_statement()
    {
        var run = Run(FormT(toolbar: false), $"""
            Form1.Show
            Form1.StatusBar1.Height = 600
            {ReadBar("StatusBar1")}
            Form1.StatusBar1.Align = 0
            {ReadBar("StatusBar1")}
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|900|2040",
            "P2 Resize|900|1815", "0|2415|4560|600", "P2 Resize|900|2415", "0|2415|4560|600");
    }

    // #7168 combines FormA's error 387 rule with FormT's layout.
    [AvaloniaFact]
    public void A_Toolbar_beside_a_top_box_does_not_relax_the_Width_assignment_rule()
    {
        var run = Run(FormT(statusBar: false), $"""
            Form1.Show
            {ReadError("Form1.Picture1.Width = 3000", "Width")}
            {ReadBar("Picture1")}
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|4560|3015", "P1 Resize|4560|600", "P2 Resize|900|1995",
            ExpectedError(387, "Width"), "0|420|4560|600");
    }

    // #7168 combines FormW's pre-Show resize order with FormT's layout.
    [AvaloniaFact]
    public void A_form_resize_in_Load_raises_the_boxes_Resize_beside_bars_before_Show()
    {
        var run = Run(FormT(), """
            Form1.Show
            Debug.Print "Show returned"
            """, load: """
            Me.Width = Me.Width + 1500
            Debug.Print "assignment returned"
            """, menu: false, boxes: 2);

        run.Log.Should().Equal(
            "Form Resize|6060|3015", "P1 Resize|6060|600", "P2 Resize|900|1620",
            "assignment returned", "Form Resize|6060|3015", "Show returned");
    }

    private static MDIChildRuntimeTests.Result Run(string blocks, string main, string load = "", double scaling = 1,
        bool menu = true, bool logActivation = false, int boxes = 3, Action<VBFormRuntime>? input = null,
        bool expectRefusal = false, int clientWidth = 4560, byte[]? frx = null, string code = "", string picture2Resize = "",
        int clientHeight = 3015)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        var handlers = new List<string> { code };
        var reads = new List<string>();
        for (var i = 1; i <= boxes; i++)
        {
            handlers.Add($"""
                Private Sub Picture{i}_Resize()
                    Debug.Print "P{i} Resize|" & Picture{i}.Width & "|" & Picture{i}.Height
                    {(i == 2 ? picture2Resize : "")}
                End Sub
                """);
            reads.Add($"""
                Debug.Print Picture{i}.Visible & "|" & Picture{i}.Left & "|" & Picture{i}.Top & "|" & Picture{i}.Width & "|" & Picture{i}.Height
                """);
        }
        var source = $"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientWidth = {clientWidth}
               ClientHeight = {clientHeight}
            {blocks}
            {(menu ? Menu : "")}
            End
            Attribute VB_Name = "Form1"

            Private Sub Form_Load()
                {load}
            End Sub

            Private Sub Form_Resize()
                Debug.Print "Form Resize|" & ScaleWidth & "|" & ScaleHeight
            End Sub

            Private Sub Form_Activate()
                {(logActivation ? """Debug.Print "Activate" """ : "")}
            End Sub

            Public Sub ReadBoxes()
                Debug.Print ScaleWidth & "|" & ScaleHeight
                {string.Join("\n", reads)}
            End Sub

            {string.Join("\n", handlers)}
            """;
        source = source.ReplaceLineEndings("\r\n");
        project.AddForm(new FormDeserializer().Deserialize(project, source, new Sink(),
            frxBlobs: frx is null ? null : FrxDeserializer.Read(frx, source))!);
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode(("Sub Main()\n" + main + "\nEnd Sub\n").ReplaceLineEndings("\r\n"));
        project.AddModule(module);

        var run = new MDIChildRuntimeTests.Result([], []);
        var owner = new Window();
        VBFormRuntime? window = null;
        var program = new VBProgram(project, new VBWindowContext(new StandaloneStandardLib(owner, "")), null, definition =>
        {
            window = (VBFormRuntime)VBLoader.OpenWindow(definition);
            window.SetRenderScaling(scaling);
            return window;
        });
        void Faulted(VBWindowContext _, Exception error) => run.Errors.Add(error);
        void RuntimeError(VBWindowContext _, VBRunTimeException error) => run.Errors.Add(error);
        void CompileError(VBWindowContext _, VBCompileErrorException error) => run.Errors.Add(error);
        VBDebugConsole.Output += run.Log.Add;
        VBWindowContext.Faulted += Faulted;
        VBWindowContext.RunTimeError += RuntimeError;
        VBWindowContext.CompileError += CompileError;
        try
        {
            var task = program.RunMainAsync();
            Dispatcher.UIThread.RunJobs();
            task.IsCompleted.Should().BeTrue("the dispatcher has completed Sub Main");
            task.GetAwaiter().GetResult();
            if (!expectRefusal)
                run.Errors.Should().BeEmpty();
            if (input is not null)
            {
                window.Should().NotBeNull();
                window!.UpdateLayout();
                input(window);
                run.Errors.Should().BeEmpty();
            }
        }
        catch (NotImplementedException error) when (expectRefusal)
        {
            run.Errors.Add(error);
        }
        finally
        {
            program.Abandon();
            owner.Close();
            Dispatcher.UIThread.RunJobs();
            VBDebugConsole.Output -= run.Log.Add;
            VBWindowContext.Faulted -= Faulted;
            VBWindowContext.RunTimeError -= RuntimeError;
            VBWindowContext.CompileError -= CompileError;
        }

        return run;
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }
}
