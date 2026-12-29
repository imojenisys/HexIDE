using System.Text;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Tests;

// VB6 SP6's five saved orders in #9168. The surrounding values are from the in-box controls'
// saved-file probes (treeview, window, slider, sstab-resaved and msflexgrid in corpus/inbox-controls)
// and the ProgressBar Min probe in docs/vb6-fidelity-oracle/in-box-controls-the-progressbar.md.
public class InBoxPropertyOrderTests
{
    public static TheoryData<string> Controls => new("MSComctlLib.TreeView", "MSComctlLib.ProgressBar",
        "MSComctlLib.Slider", "TabDlg.SSTab", "MSFlexGridLib.MSFlexGrid");

    private static string Line(string name, string value) => $"      {name,-16}=   {value}\r\n";
    private static readonly string Enabled = Line("Enabled", "0   'False");
    private static readonly string MouseIcon = Line("MouseIcon", "\"Form1.frx\":0000");

    private static string Form(string type)
    {
        var own = type switch
        {
            "MSComctlLib.TreeView" =>
                Line("HideSelection", "0   'False") + Line("Indentation", "529") + Line("LabelEdit", "1")
                + Line("LineStyle", "1") + Line("PathSeparator", "\"/\"") + Line("Sorted", "-1  'True")
                + Line("Style", "5") + Line("Checkboxes", "-1  'True") + Line("FullRowSelect", "-1  'True")
                + Line("HotTracking", "-1  'True") + Line("Scroll", "0   'False") + Line("SingleSel", "-1  'True")
                + Line("BorderStyle", "1") + Line("Appearance", "0") + Line("MousePointer", "2")
                + Enabled + MouseIcon + Line("OLEDragMode", "1") + Line("OLEDropMode", "1"),
            "MSComctlLib.ProgressBar" =>
                Line("BorderStyle", "1") + Line("Appearance", "1") + Line("MousePointer", "99")
                + Enabled + MouseIcon + Line("OLEDropMode", "1") + Line("Min", "5e-4") + Line("Max", "50")
                + Line("Orientation", "1") + Line("Scrolling", "1"),
            "MSComctlLib.Slider" =>
                Line("BorderStyle", "1") + Line("MousePointer", "2") + Enabled + MouseIcon + Line("OLEDropMode", "1")
                + Line("Orientation", "1") + Line("LargeChange", "10") + Line("SmallChange", "2")
                + Line("Min", "-5") + Line("Max", "50") + Line("SelectRange", "-1  'True")
                + Line("SelStart", "3") + Line("SelLength", "12") + Line("TickStyle", "2")
                + Line("TickFrequency", "5") + Line("Value", "30") + Line("TextPosition", "1"),
            "TabDlg.SSTab" =>
                Line("TabOrientation", "1") + Line("Style", "1") + Line("MousePointer", "2") + Line("Tab", "1")
                + Line("TabHeight", "900") + Line("TabMaxWidth", "1500") + Line("WordWrap", "0   'False")
                + Line("ShowFocusRect", "0   'False") + Enabled + Line("OLEDropMode", "1") + MouseIcon
                + Line("TabCaption(0)", "\"Alpha\"") + Line("Tab(0).ControlCount", "0"),
            "MSFlexGridLib.MSFlexGrid" =>
                Line("RowHeightMin", "300") + Line("WordWrap", "-1  'True") + Line("Redraw", "0   'False")
                + Line("AllowBigSelection", "0   'False") + Line("ScrollTrack", "-1  'True") + Enabled
                + Line("TextStyle", "1") + Line("TextStyleFixed", "2") + Line("FocusRect", "2")
                + Line("HighLight", "2") + Line("FillStyle", "1") + Line("GridLines", "2")
                + Line("GridLinesFixed", "3") + Line("ScrollBars", "1") + Line("SelectionMode", "1")
                + Line("MergeCells", "3") + Line("AllowUserResizing", "3") + Line("PictureType", "1")
                + Line("BorderStyle", "0") + Line("Appearance", "0") + Line("MousePointer", "2")
                + Line("GridLineWidth", "2") + Line("FormatString", "\"<A|^B|>C|D\"") + MouseIcon + Line("OLEDropMode", "1"),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        return $"""
            VERSION 5.00
            Begin VB.Form Form1{" "}
               Caption         =   "Form1"
               ClientHeight    =   4500
               ClientLeft      =   60
               ClientTop       =   345
               ClientWidth     =   6000
               LinkTopic       =   "Form1"
               ScaleHeight     =   4500
               ScaleWidth      =   6000
               StartUpPosition =   3  'Windows Default
               Begin {type} Control1{" "}
                  Height          =   750
                  Left            =   120
                  TabIndex        =   0
                  Top             =   120
                  VendorSetting   =   "keep this line"
                  Width           =   1500
                  _ExtentX        =   2646
                  _ExtentY        =   1323
                  _Version        =   {(type == "MSComctlLib.TreeView" ? "393217" : "393216")}
            {own}   End
            End
            Attribute VB_Name = "Form1"

            """.ReplaceLineEndings("\r\n");
    }

    private static FormDefinition Load(string text, byte[]? companion)
    {
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "Probe"), text,
            Substitute.For<IDeserializeErrorSink>(), companion is null ? null : FrxDeserializer.Read(companion, text))!;
        form.CanSaveFaithfully.Should().BeTrue();
        return form;
    }

    private static void CheckSave(string source, byte[]? companion, string expected, byte[]? expectedCompanion)
    {
        var (text, bytes) = new FormSerializer().Serialize(Load(source, companion), "Form1.frm");
        Encoding.Latin1.GetBytes(text).Should().Equal(Encoding.Latin1.GetBytes(expected));
        if (expectedCompanion is null) bytes.Should().BeNull();
        else bytes.Should().Equal(expectedCompanion);
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void VB6_order_round_trips_byte_for_byte(string type)
    {
        var source = Form(type);
        var icon = RichTextBoxPersistenceTests.MouseIconRecord();
        CheckSave(source, icon, source, icon);
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void The_next_save_corrects_only_the_misplaced_lines(string type)
    {
        var expected = Form(type);
        var source = expected.Replace(MouseIcon, "").Replace("      TabIndex", MouseIcon + "      TabIndex");
        if (type == "MSComctlLib.ProgressBar")
            source = expected.Replace(Enabled + MouseIcon, MouseIcon + Enabled);
        else if (type is "TabDlg.SSTab" or "MSFlexGridLib.MSFlexGrid")
            source = source.Replace(Enabled, "").Replace("      Height", Enabled + "      Height");
        var icon = RichTextBoxPersistenceTests.MouseIconRecord();
        CheckSave(source, icon, expected, icon);
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void Absent_Enabled_and_MouseIcon_stay_absent(string type)
    {
        var source = Form(type).Replace(Enabled, "").Replace(MouseIcon, "");
        CheckSave(source, null, source, null);
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void Each_icon_follows_its_own_line_when_the_citations_swap(string type)
    {
        var mouse = RichTextBoxPersistenceTests.MouseIconRecord();
        var drag = RichTextBoxPersistenceTests.MouseIconRecord();
        drag[^16] = 0x11; // Change the first pixel row.
        var source = Form(type).Replace(MouseIcon, "").Replace("      Height",
            MouseIcon + Line("DragIcon", $"\"Form1.frx\":{mouse.Length:X4}") + "      Height");
        var expected = Form(type).Replace(MouseIcon, Line("MouseIcon", $"\"Form1.frx\":{drag.Length:X4}"))
            .Replace("      Height", Line("DragIcon", "\"Form1.frx\":0000") + "      Height");
        CheckSave(source, [.. mouse, .. drag], expected, [.. drag, .. mouse]);
    }

    // Only the 6.0 ProgressBar's place for MouseIcon is measured, so a 5.0 one's line isn't moved.
    [Fact]
    public void A_5_0_ProgressBars_MouseIcon_stays_after_its_MousePointer()
    {
        var source = Form("MSComctlLib.ProgressBar").Replace("MSComctlLib", "ComctlLib").Replace("393216", "327682")
            .Replace(Line("Orientation", "1") + Line("Scrolling", "1"), "").Replace(Enabled + MouseIcon, MouseIcon + Enabled);
        var icon = RichTextBoxPersistenceTests.MouseIconRecord();
        CheckSave(source, icon, source, icon);
    }

    [Fact]
    public void Moving_the_grids_carried_lines_keeps_both_citations_of_a_repeated_property()
    {
        var first = RichTextBoxPersistenceTests.MouseIconRecord();
        var second = RichTextBoxPersistenceTests.MouseIconRecord();
        second[^16] = 0x11;
        var icons = MouseIcon + Line("MouseIcon", $"\"Form1.frx\":{first.Length:X4}");
        var expected = Form("MSFlexGridLib.MSFlexGrid").Replace(MouseIcon, icons);
        var source = expected.Replace(icons, "").Replace("      TabIndex", icons + "      TabIndex");
        byte[] companion = [.. first, .. second];
        CheckSave(source, companion, expected, companion);
    }

    [Fact]
    public void SSTab_moves_a_carried_MouseIcon_line_verbatim_without_Enabled()
    {
        const string line = "   mouseIcon = \"Form1.frx\":0000\r\n";
        var expected = Form("TabDlg.SSTab").Replace(Enabled, "").Replace(MouseIcon, line);
        var source = expected.Replace(line, "").Replace("      TabIndex", line + "      TabIndex");
        var icon = RichTextBoxPersistenceTests.MouseIconRecord();
        CheckSave(source, icon, expected, icon);
    }

    [Fact]
    public void Slider_moves_both_lines_out_of_the_extender_run_even_without_MousePointer()
    {
        var expected = Form("MSComctlLib.Slider").Replace(Line("MousePointer", "2"), "");
        var source = expected.Replace(Enabled + MouseIcon, "").Replace("      Height", Enabled + "      Height")
            .Replace("      TabIndex", MouseIcon + "      TabIndex");
        var icon = RichTextBoxPersistenceTests.MouseIconRecord();
        CheckSave(source, icon, expected, icon);
    }

    [Fact]
    public void Slider_writes_Orientation_before_LargeChange_even_when_read_last()
    {
        var expected = Form("MSComctlLib.Slider").Replace(Enabled, "").Replace(MouseIcon, "");
        var orientation = Line("Orientation", "1");
        var source = expected.Replace(orientation, "").Replace("   End\r\n", orientation + "   End\r\n");
        CheckSave(source, null, expected, null);
    }

    [Fact]
    public void An_SSTab_Enabled_edit_writes_the_explicit_value_in_the_own_run()
    {
        var source = Form("TabDlg.SSTab").Replace(MouseIcon, "");
        var form = Load(source, null);
        form.Components.Single(c => c.BaseClass is SSTabComponentClass).SetProperty(VBProperties.EnabledProperty, true);
        var (text, _) = new FormSerializer().Serialize(form, "Form1.frm");
        text.Should().Be(source.Replace(Enabled, Line("Enabled", "-1  'True")));
    }
}
