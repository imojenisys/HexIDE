using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code, at 15 twips per pixel: https://github.com/hexide-io/HexIDE/issues/9300.
public class ToolbarWithoutAlignTests
{
    private static string Toolbar(int? align, string properties = "", string? caption = "I", string name = "Toolbar1",
        string children = "", int savedHeight = 1000) => $$"""
        Begin MSComctlLib.Toolbar {{name}}
           {{(align is { } edge ? $"Align = {edge}" : "")}}
           Left = {{(align is 1 or 2 ? 0 : 300)}}
           Top = {{(align is 1 or 2 ? 0 : 450)}}
           Width = 3000
           Height = {{savedHeight}}
           {{properties}}
           {{(caption is null ? "" : $$"""
           BeginProperty Buttons
              NumButtons = 1
              BeginProperty Button1
                 Caption = "{{caption}}"
                 ToolTipText = "Button tip"
              EndProperty
           EndProperty
           """)}}
           {{children}}
        End
        """;

    private static IEnumerable<string> Reads(MDIChildRuntimeTests.Result run)
    {
        run.Errors.Should().BeEmpty();
        return run.Log.Where(line => line.StartsWith('|')).Select(line => line[1..]);
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(0)]
    public void Saved_position_and_width_survive_show_and_form_resize(int? align)
    {
        const string read = """Debug.Print "|" & .Align & "|" & .Left & "|" & .Top & "|" & .Width & "|" & .Height""";
        var bounds = new List<Rect>();
        var run = MDIChildRuntimeTests.Run($$"""
            With Form1.Toolbar1
                {{read}}
            End With
            Form1.Show
            With Form1.Toolbar1
                {{read}}
                Form1.Width = Form1.Width + 1500
                {{read}}
                .Left = 500
                .Top = 900
                {{read}}
                .Width = 5000
                {{read}}
                .Move 0, 0, 2000, 500
                {{read}}
            End With
            """, ordinaryForm: true, scaling: 1.5, clientWidth: 7005, clientHeight: 4500, designerLines: Toolbar(align),
            onOutput: (window, line) =>
            {
                if (!window.IsVisible || !line.StartsWith('|')) return;
                window.UpdateLayout();
                bounds.Add(window.GetVisualDescendants().OfType<VBToolbar>().Single().Bounds);
            });

        Reads(run).Should().Equal("0|300|450|3000|630", "0|300|450|3000|630", "0|300|450|3000|630",
            "0|500|900|3000|630", "0|500|900|5000|630", "0|0|0|1995|630");
        bounds.Should().HaveCount(5);
        bounds[0].Should().Be(new Rect(20, 30, 200, 42));
        bounds[^1].Position.Should().Be(new Point(0, 0));
        bounds[^1].Height.Should().Be(42);
        bounds[^1].Width.Should().BeApproximately(133, 0.34);
    }

    public static IEnumerable<TheoryDataRow<int?, int, int, int, string, int>> HeightRows()
    {
        foreach (int? align in new int?[] { null, 0, 1, 2 })
        foreach (var style in new[] { 0, 1 })
        foreach (var border in new[] { 0, 1 })
        foreach (var appearance in new[] { 0, 1 })
        foreach (var caption in new[] { "", "I", "One" })
        {
            var row = caption.Length == 0 ? 22 : 38;
            var edge = border == 1 || appearance == 1 && align is 1 or 2 ? 2 : 0;
            yield return new(align, style, border, appearance, caption, (row + (style == 0 ? 4 : 0) + edge) * 15);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(HeightRows))]
    public void A_populated_bar_has_the_buttons_height_and_its_edge(
        int? align, int style, int border, int appearance, string caption, int height)
    {
        var run = MDIChildRuntimeTests.Run("""
            Form1.Show
            With Form1.Toolbar1
                Debug.Print "|" & .Height
                .Height = 2000
                Debug.Print "|" & .Height
                .Height = 300
                Debug.Print "|" & .Height
            End With
            """, designerLines: Toolbar(align, $"Style = {style}\nBorderStyle = {border}\nAppearance = {appearance}", caption),
            ordinaryForm: true, clientWidth: 7005, clientHeight: 4500);
        var expected = height.ToString(CultureInfo.InvariantCulture);
        Reads(run).Should().Equal(expected, expected, expected);
    }

    [AvaloniaTheory]
    [InlineData(null, "Buttons.Clear")]
    [InlineData(null, "Width = 3000")]
    [InlineData(null, "Height = 2000")]
    [InlineData(null, "Move 0, 0, 2000, 500")]
    [InlineData(null, "Appearance = 0")]
    [InlineData(0, "Buttons.Clear")]
    [InlineData(0, "Width = 3000")]
    [InlineData(0, "Height = 2000")]
    [InlineData(0, "Move 0, 0, 2000, 500")]
    [InlineData(0, "Appearance = 0")]
    public void An_untouched_empty_bar_keeps_its_saved_height_until_sized(int? align, string statement)
    {
        var run = MDIChildRuntimeTests.Run($$"""
            Form1.Show
            With Form1.Toolbar1
                Debug.Print "|" & .Height & "|" & .Appearance
                .{{statement}}
                Debug.Print "|" & .Height & "|" & Round(.ButtonWidth / 15) * 15 & "|" & Round(.ButtonHeight / 15) * 15
                .Buttons.Add , , "I"
                Debug.Print "|" & .Height
                .Buttons.Clear
                Debug.Print "|" & .Height
            End With
            """, designerLines: Toolbar(align, caption: null), ordinaryForm: true, clientWidth: 7005);
        Reads(run).Should().Equal("1000|0", "390|360|330", "630", "630");
    }

    // The toolbar oracle's #7432 table includes these empty saved-HIMETRIC cases.
    [AvaloniaTheory]
    [InlineData(null, 400, 1000)]
    [InlineData(null, 582, 1000)]
    [InlineData(null, 609, 405)]
    [InlineData(null, 1005, 630)]
    [InlineData(0, 400, 1000)]
    [InlineData(0, 582, 1000)]
    [InlineData(0, 609, 405)]
    [InlineData(0, 1005, 630)]
    public void An_empty_bar_respects_the_measured_saved_button_height(int? align, int savedButtonHeight, int height)
    {
        var run = MDIChildRuntimeTests.Run("""
            Form1.Show
            Debug.Print "|" & Form1.Toolbar1.Height
            """, designerLines: Toolbar(align, $"ButtonHeight = {savedButtonHeight}", caption: null), ordinaryForm: true);
        Reads(run).Should().Equal(height.ToString(CultureInfo.InvariantCulture));
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(0)]
    public void A_hidden_bar_can_show_at_its_buttons_height(int? align)
    {
        var run = MDIChildRuntimeTests.Run("""
            Form1.Show
            With Form1.Toolbar1
                Debug.Print "|" & .Visible & "|" & .Height
                .Visible = True
                Debug.Print "|" & .Visible & "|" & .Height
                .Visible = False
                Debug.Print "|" & .Visible & "|" & .Height
            End With
            """, designerLines: Toolbar(align, "Visible = 0\nButtonHeight = 582", savedHeight: 200),
            ordinaryForm: true, clientWidth: 7005);
        // #9300 lifts the loaded-geometry refusal. The #7432 saved-height table measures 630 for captioned buttons.
        Reads(run).Should().Equal("False|630", "True|630", "False|630");
    }

    public static IEnumerable<TheoryDataRow<int?, int, int, int, string, int, int>> ImageRows()
    {
        (int Width, int Height, int BelowWidth, int BesideWidth, int BelowCaptionHeight, int BesideCaptionHeight)[] sizes =
        [
            (8, 8, 225, 405, 450, 315),
            (16, 16, 345, 645, 570, 330),
            (24, 24, 465, 885, 690, 450),
            (32, 32, 585, 1125, 810, 570),
            (48, 48, 825, 1605, 1050, 810),
            (32, 16, 585, 1125, 570, 330),
            (16, 32, 345, 645, 810, 570),
        ];
        foreach (int? align in new int?[] { null, 0, 1, 2 })
        foreach (var (w, h, belowWidth, besideWidth, belowCaptionHeight, besideCaptionHeight) in sizes)
        {
            yield return new(align, w, h, 0, "", belowWidth, (h + 6) * 15);
            yield return new(align, w, h, 0, "I", belowWidth, belowCaptionHeight);
            yield return new(align, w, h, 1, "", besideWidth, (h + 6) * 15);
            yield return new(align, w, h, 1, "I", besideWidth, besideCaptionHeight);
        }
    }

    private const string ImageList = """
        Begin MSComctlLib.ImageList ImageList1
           ImageWidth = 16
           ImageHeight = 16
        End
        """;

    [AvaloniaTheory]
    [MemberData(nameof(ImageRows))]
    public void Binding_a_list_sizes_buttons_before_they_select_a_picture(
        int? align, int width, int height, int textAlignment, string caption, int buttonWidth, int buttonHeight)
    {
        const string read = """
            Debug.Print "|" & Round(.ButtonWidth / 15) * 15 & "|" & Round(.ButtonHeight / 15) * 15 & "|" & .Height & "|" & .Buttons(1).Image
            """;
        Size? imageSize = null;
        var run = MDIChildRuntimeTests.Run($$"""
            Form1.Show
            With Form1
                .ImageList1.ImageWidth = {{width}}
                .ImageList1.ImageHeight = {{height}}
                .ImageList1.ListImages.Add , , {{PictureThroughAFormTests.PictureFile("x.ico")}}
                With .Toolbar1
                    Set .ImageList = Form1.ImageList1
                    {{read}}
                    .Buttons(1).Image = 1
                    {{read}}
                    .Buttons.Clear
                    .Buttons.Add , , "{{caption}}"
                    {{read}}
                    Set .ImageList = Nothing
                    {{read}}
                End With
            End With
            """, designerLines: Toolbar(align, $"Appearance = 1\nTextAlignment = {textAlignment}", caption) + "\n" + ImageList,
            ordinaryForm: true, clientWidth: 7005, onOutput: (window, line) =>
            {
                if (width == height || !line.StartsWith('|') || !line.EndsWith("|1", StringComparison.Ordinal)) return;
                window.UpdateLayout();
                imageSize = window.GetVisualDescendants().OfType<ToolbarImage>().Single().ImageBounds.Size;
            });
        var padding = align is 1 or 2 ? 90 : 60;
        var originalHeight = textAlignment == 0 && caption != "" ? 570 : 330;
        var originalWidth = textAlignment == 0 ? 345 : 645;
        var bound = $"{buttonWidth}|{buttonHeight}|{buttonHeight + padding}";
        Reads(run).Should().Equal($"{bound}|0", $"{bound}|1", $"{bound}|0",
            $"{originalWidth}|{originalHeight}|{originalHeight + padding}|0");
        if (width != height)
            imageSize.Should().Be(new Size(width, height));
    }

    // With "One"/"Two" beside the image, the 8- and 16-pixel rows differ by 120 twips (#9300).
    // Comparing the difference lets the host's text extent vary as on the other caption tests.
    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(0)]
    public void A_caption_beside_an_image_adds_the_image_width_to_its_text_extent(int? align)
    {
        var run = MDIChildRuntimeTests.Run($$"""
            Form1.Show
            With Form1
                .ImageList1.ImageWidth = 8
                .ImageList1.ImageHeight = 8
                .ImageList1.ListImages.Add , , {{PictureThroughAFormTests.PictureFile("x.ico")}}
                With .Toolbar1
                    .Buttons.Add , , "Two"
                    Dim original As Single
                    original = .ButtonWidth
                    Set .ImageList = Form1.ImageList1
                    Debug.Print "|" & Round((original - .ButtonWidth) / 15) * 15 & "|" & .Height
                End With
            End With
            """, designerLines: Toolbar(align, "TextAlignment = 1", "One") + "\n" + ImageList,
            ordinaryForm: true, clientWidth: 7005);
        Reads(run).Should().Equal("120|375");
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(0)]
    public void Row_count_follows_width_visibility_captions_and_collection_edits(int? align)
    {
        var run = MDIChildRuntimeTests.Run("""
            Form1.Show
            With Form1.Toolbar1
                .Width = 1755
                Dim i As Integer
                For i = 2 To 6
                    .Buttons.Add , , "I"
                Next
                Debug.Print "|" & .Height
                .Width = 700
                Debug.Print "|" & .Height
                .Width = 345
                Debug.Print "|" & .Height
                .Buttons(2).Visible = False
                Debug.Print "|" & .Height
                .Buttons(2).Visible = True
                .Buttons.Remove 6
                Debug.Print "|" & .Height
                .Wrappable = False
                Debug.Print "|" & .Height & "|" & (Round(.Buttons(5).Left / 15) * 15)
                .Width = 5000
                .Wrappable = True
                .Style = 1
                Debug.Print "|" & .Height
                .Style = 0
                .TextAlignment = 1
                Debug.Print "|" & .Height
                .TextAlignment = 0
                For i = 1 To 5
                    .Buttons(i).Caption = ""
                Next
                Debug.Print "|" & .Height
                .ButtonWidth = 2000
                .ButtonHeight = 2000
                Debug.Print "|" & .Height & "|" & Round(.ButtonWidth / 15) * 15 & "|" & Round(.ButtonHeight / 15) * 15
            End With
            """, designerLines: Toolbar(align), ordinaryForm: true, clientWidth: 7005);
        Reads(run).Should().Equal("1200", "1770", "3480", "2910", "2910", "630|1380",
            "570", "390", "390", "390|345|330");
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(0)]
    public void A_widened_placeholder_can_push_the_next_button_onto_a_second_row(int? align)
    {
        const string read = """Debug.Print "|" & .Height & "|" & Round(.Buttons(2).Top / 15) * 15""";
        var run = MDIChildRuntimeTests.Run($$"""
            Form1.Show
            With Form1.Toolbar1
                {{read}}
                .Buttons(1).Width = 4300
                {{read}}
                .Buttons(1).Style = 3
                {{read}}
                .Buttons(2).Caption = "I"
                {{read}}
            End With
            """, designerLines: ToolbarRuntimeTests.HoldingControlsToolbar().Replace("Align = 1",
                align is null ? "" : "Align = 0", StringComparison.Ordinal),
            ordinaryForm: true, clientWidth: 4560);

        // #7378 h0 supplies the initial saved-height row. #9300 sections 4 and 5 govern the layout after edits.
        Reads(run).Should().Equal("420|30", "720|360", "390|30", "630|30");
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(0)]
    public void A_narrow_saved_bar_wraps_before_the_form_is_shown(int? align)
    {
        var run = MDIChildRuntimeTests.Run("""
            With Form1.Toolbar1
                Debug.Print "|" & .Width & "|" & .Height & "|" & Round(.Buttons(2).Top / 15) * 15
            End With
            """, designerLines: ToolbarRuntimeTests.HoldingControlsToolbar()
                .Replace("Align = 1", align is null ? "" : "Align = 0", StringComparison.Ordinal)
                .Replace("Width = 4560", "Width = 1700", StringComparison.Ordinal),
            ordinaryForm: true, clientWidth: 4560);

        // The saved 1500-twip placeholder leaves too little room for the 23 px button (#9300 section 4).
        Reads(run).Should().Equal("1700|720|360");
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(0)]
    public void An_unaligned_bar_beside_a_top_bar_keeps_its_controls_and_routes_pointer_input(int? align)
    {
        const string held = """
            Begin VB.TextBox Text1
               Left = 1500
               Top = 30
               Width = 900
               Height = 285
               TabIndex = 2
            End
            """;
        var run = MDIChildRuntimeTests.Run("""
            Form1.Show
            DoEvents
            Debug.Print "|" & Form1.TopBar.Align & "|" & Form1.TopBar.Width & "|" & Form1.TopBar.Height
            Debug.Print "|" & Form1.Toolbar1.Align & "|" & Form1.Toolbar1.Width & "|" & Form1.Toolbar1.TabIndex
            Debug.Print "|" & Form1.Text1.Container.Name & "|" & Form1.Text1.Left & "|" & Form1.Text1.Top
            """, designerLines: Toolbar(1, "Appearance = 1\nTabIndex = 0", name: "TopBar")
                + "\n" + Toolbar(align, "TabIndex = 1", children: held), ordinaryForm: true, scaling: 1.5,
            clientWidth: 7005, clientHeight: 4500, form1Events: """
                Private Sub Toolbar1_ButtonClick(ByVal Button As MSComctlLib.Button)
                    Debug.Print "|" & Button.Caption
                End Sub
                """, input: window =>
                {
                    window.UpdateLayout();
                    var toolbar = window.GetVisualDescendants().OfType<VBToolbar>().Single(bar => Canvas.GetTop(bar) == 30);
                    var button = toolbar.GetVisualDescendants().OfType<Button>().Single();
                    ToolTip.GetTip(button).Should().Be("Button tip");
                    var point = button.TranslatePoint(new Point(5, 21), window)!.Value;
                    window.MouseDown(point, MouseButton.Left);
                    window.MouseUp(point, MouseButton.Left);
                    Dispatcher.UIThread.RunJobs();
                });

        Reads(run).Should().Equal("1|7005|660", "0|3000|1", "Toolbar1|1500|30", "I");
    }
}
