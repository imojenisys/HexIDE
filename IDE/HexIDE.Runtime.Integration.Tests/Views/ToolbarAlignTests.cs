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
using HexIDE.Runtime.Serialization;
using static HexIDE.Runtime.Integration.Tests.Views.MDIChildRuntimeTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/9319.
public class ToolbarAlignTests
{
    private sealed class Sink : IDeserializeErrorSink { public void LogError(string _) { } }

    private static string Toolbar(string name = "Toolbar1", int align = 1, int top = 0,
        string properties = "", string? caption = "I", int appearance = 0) => $$"""
        Begin MSComctlLib.Toolbar {{name}}
           Align = {{align}}
           Left = 0
           Top = {{top}}
           Width = 7005
           Height = 630
           Appearance = {{appearance}}
           {{properties}}
           {{(caption is null ? "" : $$"""
           BeginProperty Buttons
              NumButtons = 2
              BeginProperty Button1
                 Caption = "{{caption}}"
              EndProperty
              BeginProperty Button2
                 Caption = "{{caption}}"
              EndProperty
           EndProperty
           """)}}
        End
        """;

    private static string Picture(int align) => $$"""
        Begin VB.PictureBox Other
           Align = {{align}}
           Left = 0
           Top = {{(align == 2 ? 5400 : 0)}}
           Width = {{(align == 3 ? 900 : 7005)}}
           Height = {{(align == 3 ? 6000 : 600)}}
        End
        """;

    private const string Status = """
        Begin MSComctlLib.StatusBar Other
           Align = 2
           Left = 0
           Top = 5625
           Width = 7005
           Height = 375
        End
        """;

    private static string Read(string bar = "Toolbar1") =>
        $"""Debug.Print "|" & .{bar}.Align & "|" & .{bar}.Left & "|" & .{bar}.Top & "|" & .{bar}.Width & "|" & .{bar}.Height""";

    private static string ReadButtons(string bar = "Toolbar1") => $"""
        With .{bar}
            Debug.Print "|buttons|" & Round(.Buttons(1).Left / 15) * 15 & "|" & Round(.Buttons(1).Top / 15) * 15 & "|" & Round(.Buttons(2).Left / 15) * 15 & "|" & Round(.Buttons(2).Top / 15) * 15
        End With
        """;

    private static Result RunOrdinary(string code, string blocks, double scaling = 1) => Run($"""
        Form1.Show
        With Form1
            {code}
        End With
        """, designerLines: blocks, ordinaryForm: true, clientWidth: 7005, clientHeight: 6000,
        scaling: scaling, errorSink: new Sink());

    private static IEnumerable<string> Reads(Result run)
    {
        run.Errors.Should().BeEmpty();
        return run.Log.Where(line => line.StartsWith('|'));
    }

    private static void ButtonsBesideEachOther(string read)
    {
        var fields = read.Split('|');
        fields[2].Should().Be("0");
        fields[3].Should().Be(fields[5]);
        int.Parse(fields[4], CultureInfo.InvariantCulture).Should().BePositive();
    }

    // #7817 distinguishes the 660-twip bar in the issue body from the later 630-twip rows by the saved Appearance.
    [AvaloniaTheory]
    [InlineData(1, "|1|0|0|7005|660", 1)]
    [InlineData(2, "|2|0|5340|7005|660", 1.5)]
    [InlineData(3, "|3|0|0|660|6000", 1)]
    public void Alignment_is_readable_in_the_next_statement(int edge, string expected, double scaling)
    {
        var run = RunOrdinary($"""
            .Toolbar1.Align = {edge}
            {Read()}
            {ReadButtons()}
            """, Toolbar(align: 0, appearance: 1), scaling);

        var reads = Reads(run).ToArray();
        reads[0].Should().Be(expected);
        if (edge == 3)
        {
            var fields = reads[1].Split('|');
            fields[2].Should().Be("0");
            fields[4].Should().Be("0");
            int.Parse(fields[5], CultureInfo.InvariantCulture).Should().BeGreaterThan(int.Parse(fields[3], CultureInfo.InvariantCulture));
        }
        else
            ButtonsBesideEachOther(reads[1]);
    }

    // It was put at the form's very bottom then, over a Toolbar that stands there.
    [AvaloniaFact]
    public void A_StatusBar_keeps_its_place_above_a_Toolbar_when_its_height_changes()
    {
        var run = RunOrdinary($"""
            .Toolbar2.Align = 1
            .Other.Height = 600
            {Read("Other")}
            {Read()}
            """, Toolbar(align: 2, top: 5340, appearance: 1) + "\n" + Toolbar(name: "Toolbar2", align: 0, top: 900, appearance: 1) + "\n"
            + Status.Replace("Top = 5625", "Top = 4965"));

        Reads(run).Should().Equal("|2|0|4740|7005|600", "|2|0|5340|7005|660");
    }

    [AvaloniaTheory]
    [InlineData(null, "", 420)]
    [InlineData("", "", 420)]
    [InlineData("I", "Style = 1", 600)]
    public void Thickness_comes_from_the_buttons_and_style(string? caption, string properties, int thickness)
    {
        var run = RunOrdinary($"""
            .Toolbar1.Align = 2
            {Read()}
            .Toolbar1.Align = 3
            {Read()}
            """, Toolbar(properties: properties, caption: caption, appearance: 1));

        Reads(run).Should().Equal($"|2|0|{6000 - thickness}|7005|{thickness}", $"|3|0|0|{thickness}|6000");
    }

    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(3)]
    public void Round_trips_restore_the_first_layout_and_align_zero_freezes_it(int otherEdge)
    {
        var run = RunOrdinary($"""
            .Toolbar1.Align = 1
            {Read()}
            .Toolbar1.Align = {otherEdge}
            .Toolbar1.Align = 1
            {Read()}
            .Toolbar1.Align = 0
            {Read()}
            .Width = .Width + 900
            .Height = .Height + 600
            {Read()}
            """, Toolbar(align: 0, appearance: 1));

        Reads(run).Should().Equal("|1|0|0|7005|660", "|1|0|0|7005|660", "|0|0|0|7005|660", "|0|0|0|7005|660");
    }

    public static IEnumerable<TheoryDataRow<string, int, int, int, int>> SharedEdges()
    {
        foreach (var (neighbour, bottomTop, sideTop, sideHeight, left) in new[]
        {
            ("", 5370, 0, 6000, 0),
            ("status", 4995, 0, 5625, 0),
            ("bottom box", 4770, 0, 5400, 0),
            ("top box", 5370, 600, 5400, 0),
            ("left box", 5370, 0, 6000, 900),
            ("bottom toolbar", 4740, 0, 5370, 0),
            ("top toolbar", 5370, 630, 5370, 0),
        })
        {
            yield return new(neighbour, 2, 0, bottomTop, 630);
            yield return new(neighbour, 3, left, sideTop, sideHeight);
            // #9319's later comment, regular-toolbar table: Align = 4 starts at 6375.
            yield return new(neighbour, 4, 6375, sideTop, sideHeight);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(SharedEdges))]
    public void The_new_edge_is_joined_on_the_inside(string neighbour, int edge, int left, int top, int height)
    {
        var other = neighbour switch
        {
            "status" => Status,
            "bottom box" => Picture(2),
            "top box" => Picture(1),
            "left box" => Picture(3),
            "bottom toolbar" => Toolbar("Other", 2, 5370),
            "top toolbar" => Toolbar("Other", 1, 630),
            _ => "",
        };
        var run = RunOrdinary($"""
            .Toolbar1.Align = {edge}
            {Read()}
            {ReadButtons()}
            {(neighbour == "left box" && edge == 2 ? """Debug.Print "|box|" & .Other.Left & "|" & .Other.Top & "|" & .Other.Width & "|" & .Other.Height""" : "")}
            {(neighbour == "top toolbar" ? """Debug.Print "|other|" & .Other.Top""" : "")}
            """, Toolbar() + "\n" + other);

        var reads = Reads(run).ToArray();
        reads[0].Should().Be($"|{edge}|{left}|{top}|{(edge == 2 ? 7005 : 630)}|{height}");
        if (edge == 2)
            ButtonsBesideEachOther(reads[1]);
        else
            reads[1].Should().Be("|buttons|0|30|0|570");
        if (neighbour == "left box" && edge == 2)
            reads[2].Should().Be("|box|0|0|900|5370");
        if (neighbour == "top toolbar")
            reads[2].Should().Be("|other|0");
    }

    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_toolbar_returning_to_an_edge_goes_inside_the_other_bar(int through)
    {
        var run = RunOrdinary($"""
            .Toolbar1.Align = {through}
            .Toolbar1.Align = 1
            {Read()}
            {Read("Other")}
            """, Toolbar() + "\n" + Toolbar("Other", top: 630));

        Reads(run).Should().Equal("|1|0|630|7005|630", "|1|0|0|7005|630");
    }

    [AvaloniaFact]
    public void An_array_element_realigns_and_the_other_element_closes_the_gap()
    {
        var run = RunOrdinary($"""
            .Toolbar1(1).Align = 4
            {Read("Toolbar1(1)")}
            .Toolbar1(1).Align = 1
            .Toolbar1(0).Align = 0
            {Read("Toolbar1(0)")}
            {Read("Toolbar1(1)")}
            """, Toolbar(properties: "Index = 0") + "\n" + Toolbar(top: 630, properties: "Index = 1"));

        Reads(run).Should().Equal("|4|6375|630|630|5370", "|0|0|0|7005|630", "|1|0|0|7005|630");
    }

    [AvaloniaFact]
    public void A_hidden_bar_takes_its_new_place_when_shown_and_follows_the_new_edge()
    {
        var run = RunOrdinary($"""
            .Toolbar1.Visible = False
            .Toolbar1.Align = 4
            Debug.Print "|" & .Toolbar1.Align & "|" & .Toolbar1.Visible
            .Toolbar1.Visible = True
            {Read()}
            .Width = .Width + 900
            .Height = .Height + 600
            {Read()}
            .Toolbar1.Align = 2
            .Width = .Width + 900
            .Height = .Height + 600
            {Read()}
            """, Toolbar());

        Reads(run).Should().Equal("|4|False", "|4|6375|0|630|6000", "|4|7275|0|630|6600", "|2|0|6570|8805|630");
    }

    [AvaloniaTheory]
    [InlineData(2, "|2|0|4365|7005|630", "|scale|6945|4305")]
    [InlineData(3, "|3|0|0|630|4995", "|scale|6315|4935")]
    [InlineData(4, "|4|6375|0|630|4995", "|scale|6315|4935")]
    public void MDI_align_resizes_the_workspace_immediately_and_ignores_zero(int edge, string geometry, string scale)
    {
        var run = Run($"""
            MDIForm1.Show
            With MDIForm1
                .Toolbar1.Align = {edge}
                {Read()}
                Debug.Print "|scale|" & .ScaleWidth & "|" & .ScaleHeight
                .Toolbar1.Align = 0
                {Read()}
            End With
            """, mdiBlocks: Toolbar(), mdiClientWidth: 7005, mdiClientHeight: 4995, errorSink: new Sink());

        Reads(run).Should().Equal(geometry, scale, geometry);
        run.Log.Count(line => line == "MDIForm1 Resize").Should().Be(1);
    }

    [AvaloniaFact]
    public void An_MDI_toolbar_can_join_a_StatusBar_and_then_follow_the_right_edge()
    {
        var run = Run($"""
            MDIForm1.Show
            With MDIForm1
                .Toolbar1.Align = 2
                {Read()}
                {Read("Other")}
                .Toolbar1.Align = 4
                .Width = .Width + 900
                .Height = .Height + 600
                {Read()}
                {Read("Other")}
            End With
            """, mdiBlocks: Toolbar() + "\n" + Status.Replace("5625", "4620", StringComparison.Ordinal),
            mdiClientWidth: 7005, mdiClientHeight: 4995, errorSink: new Sink());

        // #9319's shared-edge rule also applies to the MDI client. The outer StatusBar keeps its thickness.
        Reads(run).Should().Equal("|2|0|3990|7005|630", "|2|0|4620|7005|375",
            "|4|7275|0|630|5220", "|2|0|5220|7905|375");
    }

    [AvaloniaTheory]
    [InlineData("Frame")]
    [InlineData("PictureBox")]
    public void Loading_a_toolbar_inside_an_unsupported_container_still_names_the_container(string type)
    {
        // The Toolbar oracle's container probe measures Align 0 there. The loader cannot yet create the bar.
        var run = Run("Form1.Show", designerLines: $"""
            Begin VB.{type} Box
               Width = 3000
               Height = 1500
            {Toolbar()}
            End
            """, ordinaryForm: true, errorSink: new Sink());

        run.Errors.Should().ContainSingle().Which.Message.Should().Contain($"cannot create Toolbar1, inside Box (VB.{type})");
    }

    [AvaloniaTheory]
    [InlineData("\"2\"", 0)]
    [InlineData("2.5", 0)]
    [InlineData("5", 380)]
    [InlineData("-1", 380)]
    [InlineData("\"x\"", 13)]
    public void Align_coerces_the_measured_values_and_errors_leave_geometry_intact(string value, int error)
    {
        var run = RunOrdinary($"""
            On Error Resume Next
            .Toolbar1.Align = {value}
            Debug.Print "|error|" & Err.Number
            {Read()}
            """, Toolbar());

        Reads(run).Should().Equal($"|error|{error}", error == 0 ? "|2|0|5370|7005|630" : "|1|0|0|7005|630");
    }

    [AvaloniaFact]
    public void Align_can_be_set_in_Form_Load()
    {
        var run = Run("Form1.Show", designerLines: Toolbar(), ordinaryForm: true, clientWidth: 7005, clientHeight: 6000,
            form1Load: $"""
            With Me
                .Toolbar1.Align = 2
                {Read()}
            End With
            """, errorSink: new Sink());

        Reads(run).Should().Equal("|2|0|5370|7005|630");
    }

    [AvaloniaFact]
    public void A_real_button_click_can_move_the_bar_during_its_own_handler()
    {
        var run = Run("Form1.Show", designerLines: Toolbar(), ordinaryForm: true, clientWidth: 7005, clientHeight: 6000,
            form1Events: $"""
            Private Sub Toolbar1_ButtonClick(ByVal Button As MSComctlLib.Button)
                With Me
                    .Toolbar1.Align = 4
                    {Read()}
                End With
            End Sub
            """, errorSink: new Sink(), scaling: 1.5, input: window =>
            {
                var bar = window.GetVisualDescendants().OfType<VBToolbar>().Single();
                var strip = bar.GetVisualDescendants().OfType<Canvas>().First();
                var button = strip.Children[0];
                var point = button.TranslatePoint(new Point(5, 5), window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                bar.Bounds.X.Should().BeApproximately(425, 1 / 1.5);
                Canvas.GetLeft(strip.Children[1]).Should().Be(0);
                Canvas.GetTop(strip.Children[1]).Should().Be(38);
            });

        Reads(run).Should().Equal("|4|6375|0|630|6000");
        run.Log.Count(line => line == "Form1 Resize").Should().Be(1);
    }

    [AvaloniaFact]
    public void A_realigning_toolbar_wraps_and_unwraps_at_the_form_width()
    {
        // #7817's Appearance = 1 control wraps at 1800 twips, then unwraps. The probe's exact row count uses its host font.
        var run = RunOrdinary($"""
            With .Toolbar1
                .Buttons.Add , , "Alpha"
                .Buttons.Add , , "Alpha"
                .Buttons.Add , , "Alpha"
                .Buttons.Add , , "Alpha"
                .Buttons.Add , , "Alpha"
            End With
            .Toolbar1.Align = 1
            {Read()}
            .Width = .Width - 5205
            {Read()}
            .Width = .Width + 4200
            {Read()}
            """, Toolbar(align: 0, caption: null, appearance: 1));

        var reads = Reads(run).ToArray();
        reads.Should().HaveCount(3);
        reads[0].Should().Be("|1|0|0|7005|660");
        reads[1].Should().StartWith("|1|0|0|1800|");
        int.Parse(reads[1].Split('|')[5], CultureInfo.InvariantCulture).Should().BeGreaterThan(660);
        reads[2].Should().Be("|1|0|0|6000|660");
    }
}
