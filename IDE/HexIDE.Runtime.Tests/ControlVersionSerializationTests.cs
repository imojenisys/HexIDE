using System;
using System.Collections.Generic;
using System.Linq;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Tests;

public class ControlVersionSerializationTests
{
    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string error) { }
    }

    // VB6 SP6 saves in #9248 and docs/vb6-fidelity-oracle/an-add-on-control-whose-form-has-no-extent-lines.md.
    [Theory]
    [InlineData("MSWinsockLib.Winsock", "327681")]
    [InlineData("MSWinsockLib.Winsock", "327680")]
    [InlineData("MSWinsockLib.Winsock", "327682")]
    [InlineData("MSWinsockLib.Winsock", "393215")]
    [InlineData("MSWinsockLib.Winsock", "393217")]
    [InlineData("MSWinsockLib.Winsock", "65536")]
    [InlineData("MSWinsockLib.Winsock", "0")]
    [InlineData("MSComDlg.CommonDialog", "327681")]
    [InlineData("MSComDlg.CommonDialog", "327680")]
    [InlineData("MSComctlLib.ImageList", "327682")]
    [InlineData("MSWinsockLib.Winsock", null)]
    [InlineData("MSComDlg.CommonDialog", null)]
    [InlineData("MSComctlLib.ImageList", null)]
    public void Versions_from_the_measured_forms(string type, string? saved)
    {
        var source = Form(type, saved is null ? "" : VersionLine(saved));

        VersionLines(Save(source)).Should().Equal(VersionLine("393216").TrimEnd('\r', '\n'));
    }

    // #9248, the in-box control oracle pages (including the 5.0 common controls), and the library defaults.
    public static IEnumerable<TheoryDataRow<string, string>> ControlVersions() => ControlLibraries.All
        .SelectMany(library => library.Controls.Keys.Select(name => library.TypeName(name)))
        .Select(type => new TheoryDataRow<string, string>(type, type switch
        {
            "MSComctlLib.ListView" or "MSComctlLib.TreeView" or "RichTextLib.RichTextBox" => "393217",
            _ when type.StartsWith("ComctlLib.", StringComparison.Ordinal) => "327682",
            _ => "393216",
        }));

    [Theory]
    [MemberData(nameof(ControlVersions))]
    public void An_old_version_is_rewritten_in_place(string type, string version)
    {
        var (canonical, companion) = Render(Form(type, VersionLine(version)));
        var line = VersionLine(version);
        canonical.Should().Contain(line);

        var source = canonical.Replace(line, "      _version = 65536  'old    \r\n");

        Render(source, companion).frmText.Should().Be(canonical);
    }

    [Theory]
    [MemberData(nameof(ControlVersions))]
    public void The_current_number_keeps_its_spelling(string type, string version)
    {
        var line = $"      _version   = {version}   'keep this    \r\n";
        var source = Form(type, line);

        VersionLines(Save(source)).Should().Equal(line.TrimEnd('\r', '\n'));
    }

    [Theory]
    [MemberData(nameof(ControlVersions))]
    public void A_missing_version_is_written_once(string type, string version)
    {
        var source = Form(type, "");

        VersionLines(Save(source)).Should().Equal(VersionLine(version).TrimEnd('\r', '\n'));
    }

    [Fact]
    public void A_missing_list_view_version_precedes_the_colours()
    {
        const string own = "      HideSelection   =   -1  'True\r\n      ForeColor       =   -2147483640\r\n";

        var saved = Save(Form("MSComctlLib.ListView", own));

        saved.Should().Contain(own.Replace("      ForeColor", VersionLine("393217") + "      ForeColor"));
    }

    [Theory]
    [InlineData("      _Version = 327681 'old\r\n")]
    [InlineData("")]
    public void A_carried_toolbar_writes_its_version_before_border_style(string savedVersion)
    {
        var source = Form("MSComctlLib.Toolbar", "      ButtonWidth = 609\r\n" + savedVersion + "      BorderStyle = 1\r\n");

        var saved = Save(source);

        saved.Should().Contain("      ButtonWidth = 609\r\n" + VersionLine("393216") + "      BorderStyle = 1\r\n");
    }

    [Theory]
    [InlineData("Unregistered.Control")]
    [InlineData("MSComctlLib.Unregistered")]
    public void An_unknown_control_keeps_its_own_lines(string type)
    {
        const string line = "      _Version = 327681  'unmeasured control    ";

        VersionLines(Save(Form(type, line + "\r\n"))).Should().Equal(line);
        VersionLines(Save(Form(type, ""))).Should().BeEmpty();
    }

    [Fact]
    public void Unreadable_versions_keep_the_existing_save_behaviour()
    {
        const string unreadable = "      _Version = \"unreadable\"\r\n";

        VersionLines(Save(Form("MSWinsockLib.Winsock", unreadable))).Should().Equal(unreadable.TrimEnd('\r', '\n'));
        VersionLines(Save(Form("MSComctlLib.Toolbar", unreadable))).Should().Equal(unreadable.TrimEnd('\r', '\n'));
        VersionLines(Save(Form("RichTextLib.RichTextBox", unreadable))).Should().Equal(VersionLine("393217").TrimEnd('\r', '\n'));
    }

    [Fact]
    public void A_carried_mdi_header_keeps_its_line_endings()
    {
        var source = Form("MSComctlLib.Toolbar", "      Align = 1\r\n      ' keep this line\r\n" + VersionLine("327681"))
            .Replace("Begin VB.Form ", "Begin VB.MDIForm ").ReplaceLineEndings("\n")
            .Replace("Attribute VB_Name = \"Form1\"\n", "Attribute VB_Name = \"Form1\"\r\n");

        Save(source).Should().Be(source.Replace("327681", "393216"));
    }

    private static string Form(string type, string own) => InBoxControlWithoutExtentsTests.Form(type,
        "      _ExtentX        =   8255\r\n      _ExtentY        =   661\r\n" + own
        + (type == "MSComctlLib.TabStrip" ? Tabs : ""));

    private const string Tabs = "      BeginProperty Tabs {1EFB6598-857C-11D1-B16A-00C0F0283628}\r\n"
        + "         NumTabs         =   1\r\n         BeginProperty Tab1 {1EFB659A-857C-11D1-B16A-00C0F0283628}\r\n"
        + "            ImageVarType    =   2\r\n         EndProperty\r\n      EndProperty\r\n";

    private static string VersionLine(string version) => $"      _Version        =   {version}\r\n";

    private static IEnumerable<string> VersionLines(string written) => written.ReplaceLineEndings("\n").Split('\n')
        .Where(line => line.TrimStart().StartsWith("_Version", StringComparison.OrdinalIgnoreCase));

    private static string Save(string source) => Render(source).frmText;

    private static (string frmText, byte[]? frxContent) Render(string source, byte[]? companion = null)
    {
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source,
            new Sink(), companion is null ? null : FrxDeserializer.Read(companion, source));
        form.Should().NotBeNull();
        return new FormSerializer().Serialize(form!, "Form1.frm");
    }
}
