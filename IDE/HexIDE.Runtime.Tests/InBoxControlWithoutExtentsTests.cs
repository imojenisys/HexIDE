using System;
using System.Collections.Generic;
using System.Linq;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// A form written by hand, by a script or by an assistant often has no <c>_ExtentX</c> and <c>_ExtentY</c> for a control of VB6's
/// OCXs, which VB6 always writes. Such a form is read and written like any other (#9238).
/// </summary>
public class InBoxControlWithoutExtentsTests
{
    private sealed class Sink : IDeserializeErrorSink
    {
        public List<string> Errors { get; } = [];
        public void LogError(string error) => Errors.Add(error);
    }

    internal static string Form(string type, string own = "") =>
        "VERSION 5.00\r\nBegin VB.Form Form1 \r\n   Caption         =   \"Form1\"\r\n   ClientHeight    =   3195\r\n   ClientLeft      =   60\r\n"
        + "   ClientTop       =   345\r\n   ClientWidth     =   4680\r\n   ScaleHeight     =   3195\r\n   ScaleWidth      =   4680\r\n"
        + $"   Begin {type} Control1 \r\n      Height          =   375\r\n      Left            =   0\r\n      TabIndex        =   0\r\n"
        + $"      Top             =   2820\r\n      Width           =   4680\r\n{own}   End\r\nEnd\r\nAttribute VB_Name = \"Form1\"\r\n";

    private static FormDefinition Read(string source)
    {
        var sink = new Sink();
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source, sink);
        sink.Errors.Should().BeEmpty();
        return form!;
    }

    public static IEnumerable<TheoryDataRow<string>> TypeNames() => FormDeserializer.InBoxComponents
        .SelectMany(control => control.Libraries.Select(library => library.TypeName(control.ControlClassName)))
        .Append("MSComctlLib.TreeView").Distinct().Select(name => new TheoryDataRow<string>(name));

    [Theory]
    [MemberData(nameof(TypeNames))]
    public void Every_control_can_be_written(string type)
    {
        var form = Read(Form(type));

        var write = () => new FormSerializer().Serialize(form, "Form1.frm").frmText;

        write.Should().NotThrow().Which.Should().Contain($"Begin {type} Control1");
    }

    private const string Version = "      _Version        =   393216\r\n";

    private static string Extents(int x, int y) => $"      _ExtentX        =   {x}\r\n      _ExtentY        =   {y}\r\n";

    // VB6 SP6, 2026-12-29: it shows a control at its extents and not at its Width and Height, and one without the two lines, or with one of
    // them, at a small fixed size. With the size's own extents the form looks the same in both.
    [Theory]
    [InlineData("MSComctlLib.StatusBar", "", 8255, 661)]
    [InlineData("MSComctlLib.StatusBar", "      Align           =   2  'Align Bottom\r\n", 8255, 661)]
    [InlineData("MSComctlLib.TabStrip", "", 8255, 661)]
    [InlineData("TabDlg.SSTab", "", 8255, 661)]
    [InlineData("MSComctlLib.Slider", "", 8255, 661)]
    public void Missing_extents_are_written_from_the_size_and_nothing_else_changes(string type, string align, int x, int y)
    {
        var whole = Read(Form(type, align + Extents(5001, 688) + Version));
        whole.CanSaveFaithfully.Should().BeTrue();
        var (withThem, _) = new FormSerializer().Serialize(whole, "Form1.frm");
        withThem.Should().Contain(Extents(5001, 688));

        foreach (var lines in new[] { "", "      _ExtentX        =   5001\r\n" })
        {
            var form = Read(Form(type, align + lines + Version));

            form.CanSaveFaithfully.Should().BeTrue();
            var (written, _) = new FormSerializer().Serialize(form, "Form1.frm");
            written.Should().Be(withThem.Replace(Extents(5001, 688), Extents(x, y)));
            new FormSerializer().Serialize(Read(written), "Form1.frm").frmText.Should().Be(written);
        }
    }

    // #9241 and docs/vb6-fidelity-oracle/an-add-on-control-whose-form-has-no-extent-lines.md.
    // Use the saved size, including for the carried controls that have no designer size editor.
    public static TheoryData<string, int, int, int, int> SizedControls => new()
    {
        { "MSComctlLib.StatusBar", 4680, 375, 8255, 661 },
        { "MSComctlLib.TabStrip", 4680, 1500, 8255, 2646 },
        { "TabDlg.SSTab", 4680, 1500, 8255, 2646 },
        { "MSComctlLib.Slider", 4680, 675, 8255, 1191 },
        { "MSComctlLib.ListView", 4680, 1500, 8255, 2646 },
        { "MSComctlLib.TreeView", 4680, 1500, 8255, 2646 },
        { "MSComctlLib.ProgressBar", 4680, 375, 8255, 661 },
        { "MSComCtl2.FlatScrollBar", 4680, 255, 8255, 450 },
        { "MSFlexGridLib.MSFlexGrid", 4680, 1500, 8255, 2646 },
        { "MSComCtl2.DTPicker", 4680, 375, 8255, 661 },
        { "MSComCtl2.UpDown", 255, 1500, 450, 2646 },
        { "MSComctlLib.ImageCombo", 4680, 330, 8255, 582 },
        { "MSComCtl2.Animation", 4680, 1500, 8255, 2646 },
        { "RichTextLib.RichTextBox", 4680, 1500, 8255, 2646 },
    };

    private static (string Text, byte[]? Companion) Save(string source, byte[]? companion = null, string file = "Form1.frm")
    {
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source, new Sink(),
            companion is null ? null : FrxDeserializer.Read(companion, source));
        form.Should().NotBeNull();
        form!.CanSaveFaithfully.Should().BeTrue();
        return new FormSerializer().Serialize(form, file);
    }

    private static string VersionOf(string type) =>
        type is "MSComctlLib.ListView" or "MSComctlLib.TreeView" or "RichTextLib.RichTextBox"
            ? Version.Replace("393216", "393217") : Version;

    private static string SizedForm(string type, int width, int height, string extents) =>
        Form(type, extents + VersionOf(type)).Replace("      Height          =   375\r\n", $"      Height          =   {height}\r\n")
            .Replace("      Width           =   4680\r\n", $"      Width           =   {width}\r\n");

    [Theory]
    [MemberData(nameof(SizedControls))]
    public void Absent_or_partial_extents_are_the_only_lines_replaced(string type, int width, int height, int x, int y)
    {
        var pair = Extents(x, y);
        var (expected, records) = Save(SizedForm(type, width, height, pair));
        expected.Should().Contain(pair + VersionOf(type));

        foreach (var incomplete in new[] { "", "      _ExtentX = 5000\r\n", "      _ExtentY = 700\r\n" })
        {
            var written = Save(expected.Replace(pair, incomplete), records);
            written.Text.Should().Be(expected);
            var again = Save(written.Text, written.Companion);
            again.Text.Should().Be(written.Text);
            if (records is not null)
            {
                written.Companion.Should().Equal(records);
                again.Companion.Should().Equal(records);
            }
        }
    }

    [Theory]
    [MemberData(nameof(SizedControls))]
    public void A_complete_pair_keeps_its_exact_lines(string type, int width, int height, int x, int y)
    {
        var pair = Extents(x, y);
        var (canonical, records) = Save(SizedForm(type, width, height, pair));
        foreach (var saved in new[]
        {
            pair, "      _ExtentX = 5000\r\n      _ExtentY = 700\r\n",
            "      _ExtentX = \"keep me\"  'saved as text\r\n      _ExtentY = 4294967296\r\n",
        })
        {
            var source = canonical.Replace(pair, saved);
            Save(source, records).Text.Should().Be(source);
        }
    }

    [Theory]
    [InlineData("MSComctlLib.StatusBar")]
    [InlineData("MSComctlLib.TabStrip")]
    [InlineData("TabDlg.SSTab")]
    [InlineData("MSComctlLib.Slider")]
    [InlineData("MSComctlLib.ListView")]
    [InlineData("MSComctlLib.TreeView")]
    [InlineData("MSComctlLib.ProgressBar")]
    [InlineData("MSComCtl2.FlatScrollBar")]
    [InlineData("MSFlexGridLib.MSFlexGrid")]
    [InlineData("RichTextLib.RichTextBox")]
    public void Resizing_writes_the_new_size_in_the_same_place(string type)
    {
        var form = Read(SizedForm(type, 4680, 1500, Extents(5000, 700)));
        var control = form.Components.Single(c => c.GetPropertyOrDefault(VBProperties.NameProperty) == "Control1");
        control.SetProperty(VBProperties.WidthProperty, 177d);
        control.SetProperty(VBProperties.HeightProperty, 25d);

        var (written, records) = new FormSerializer().Serialize(form, "Form1.frm");
        written.Should().Contain(Extents(4683, 661) + VersionOf(type));
        written.Should().NotContain("5000").And.NotContain("_ExtentY        =   700");
        Save(written, records).Text.Should().Be(written);
    }

    [Theory]
    [InlineData("index", "MSComctlLib.ListView")]
    [InlineData("frame", "MSComCtl2.Animation")]
    [InlineData("usercontrol", "MSComCtl2.DTPicker")]
    [InlineData("sstab", "MSComctlLib.ProgressBar")]
    public void Missing_extents_follow_the_control_at_its_saved_depth(string placement, string type)
    {
        var pair = Extents(8255, 661);
        var file = "Form1.frm";
        var source = Form(type, pair + VersionOf(type));
        if (placement == "index")
            source = source.Replace("      Left", "      Index           =   0\r\n      Left");
        else if (placement == "usercontrol")
        {
            source = source.Replace("Begin VB.Form Form1", "Begin VB.UserControl Form1");
            file = "Form1.ctl";
        }
        else
        {
            var at = source.IndexOf("   Begin " + type, StringComparison.Ordinal);
            var end = source.IndexOf("\r\nEnd\r\n", at, StringComparison.Ordinal);
            var nested = "   " + source[at..end].Replace("\r\n", "\r\n   ");
            var container = placement == "frame" ? "VB.Frame" : "TabDlg.SSTab";
            var page = placement == "sstab"
                ? Extents(8255, 2646) + Version + "      Tab(0).Control(0)=   \"Control1\"\r\n      Tab(0).ControlCount=   1\r\n"
                : "";
            source = source[..at] + $"   Begin {container} Box \r\n      Height          =   1500\r\n      Width           =   4680\r\n"
                + page + nested + "\r\n   End" + source[end..];
            pair = "   " + pair.TrimEnd('\r', '\n').Replace("\r\n", "\r\n   ") + "\r\n";
        }
        var (expected, records) = Save(source, file: file);
        expected.Should().Contain(pair);
        var written = Save(expected.Replace(pair, ""), records, file);

        written.Text.Should().Be(expected);
        Save(written.Text, written.Companion, file).Text.Should().Be(expected);
    }

    [Fact]
    public void A_rich_text_box_without_size_does_not_get_zero_extents()
    {
        var written = Save(WithoutSize("RichTextLib.RichTextBox"));

        written.Text.Should().NotContain("_ExtentX").And.NotContain("_ExtentY");
        Save(written.Text, written.Companion).Text.Should().Be(written.Text);
    }

    private static string WithoutSize(string type) => SizedForm(type, 4680, 1500, "")
        .Replace("      Width           =   4680\r\n", "").Replace("      Height          =   1500\r\n", "");

    // These are the existing HexIDE writes when there is no size to use.
    [Theory]
    [InlineData("MSComctlLib.ListView", null, null)]
    [InlineData("MSComctlLib.TreeView", null, null)]
    [InlineData("MSComctlLib.ProgressBar", 2646, 1323)]
    [InlineData("MSComCtl2.FlatScrollBar", 2646, 450)]
    [InlineData("MSFlexGridLib.MSFlexGrid", 2646, 1323)]
    public void Other_controls_without_size_keep_their_existing_extents(string type, int? x, int? y)
    {
        var (text, _) = Save(WithoutSize(type));

        if (x is { } width && y is { } height)
            text.Should().Contain(Extents(width, height) + VersionOf(type));
        else
            text.Should().NotContain("_ExtentX").And.NotContain("_ExtentY");
    }
}
