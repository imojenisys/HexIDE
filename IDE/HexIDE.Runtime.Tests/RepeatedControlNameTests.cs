using System.Collections.Generic;
using System.Linq;
using HexIDE.IDE;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Tests;

public class RepeatedControlNameTests
{
    private const string MissingIndex = "Line {0}: more than one control is named {1}, and they have no Index.";
    private const string Omitted = MissingIndex + " As in VB6, a running program has none of them. Rename them to use them.";

    private sealed class Sink : IDeserializeErrorSink
    {
        internal List<(string Key, string Fallback, object[] Arguments)> Errors { get; } = [];
        public void LogError(string error) => throw new System.InvalidOperationException(error);
        public void LogError(string key, string fallback, params object[] arguments) => Errors.Add((key, fallback, arguments));
    }

    private static FormDefinition Load(string controls, Sink sink) =>
        new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), Source(controls), sink)!;

    private static string Source(string controls) =>
        ("VERSION 5.00\nBegin VB.Form Form1\n   Caption = \"Form1\"\n" + controls
            + "End\nAttribute VB_Name = \"Form1\"\n").ReplaceLineEndings("\n");

    private const string Keep = "   Begin VB.CommandButton Keep\n   End\n";
    private const string First = "   Begin VB.CommandButton Data1\n   End\n";
    private const string Second = "   Begin VB.TextBox Data1\n   End\n";
    private const string Indexed = "   Begin VB.CommandButton Data1\n      Index = 0\n   End\n"
        + "   Begin VB.CommandButton Data1\n      Index = 1\n   End\n";
    private const string Command0 = "   Begin VB.CommandButton Command1\n      Caption = \"First\"\n      Index = 0\n   End\n";
    private const string Second0 = "   Begin VB.CommandButton Command1\n      Caption = \"Second\"\n      Index = 0\n   End\n";
    private const string Menu0 = "   Begin VB.Menu Menu1\n      Caption = \"Menu\"\n      Index = 0\n   End\n";
    private const string Frame = "   Begin VB.Frame Frame1\n";
    private const string End = "   End\n";

    // #8099 and docs/vb6-fidelity-oracle/control-arrays.md: the repeated Index line, not the Begin line.
    [Theory]
    [InlineData(Command0 + Second0, 10, "Command1")]
    [InlineData(Menu0 + Menu0, 10, "Menu1")]
    [InlineData(Frame + Command0 + End + Second0, 12, "Command1")]
    [InlineData(Command0 + "   Begin VB.CommandButton COMMAND1\n      iNdEx = 00 ' duplicate\n   End\n", 9, "COMMAND1")]
    // docs/vb6-fidelity-oracle/more-texts-a-frm-line-can-hold.md measures hexadecimal Index.
    [InlineData(Command0 + "   Begin VB.CommandButton Command1\n      Index = &H0&\n   End\n", 9, "Command1")]
    public void Repeated_index_reports_the_second_index_line_and_keeps_both_elements(string controls, int line, string name)
    {
        var sink = new Sink();

        var form = Load(controls, sink);

        form.LoadedWithErrors.Should().BeFalse();
        form.Components.Count(component => component.IsControlArrayElement).Should().Be(2);
        var error = sink.Errors.Should().ContainSingle().Subject;
        error.Key.Should().Be("Str.ProjectLoad.PropertyNotSet");
        string.Format(error.Fallback, error.Arguments).Should().Be($"Line {line}: Property Index in {name} could not be set.");
    }

    [Fact]
    public void Each_later_element_with_the_same_index_is_reported_in_file_order()
    {
        var sink = new Sink();

        Load(Command0 + Second0 + Second0, sink);

        sink.Errors.Select(error => error.Arguments[0]).Should().Equal(10, 14);
    }

    [Theory]
    [InlineData(Command0)]
    [InlineData(Command0 + "   Begin VB.CommandButton Command1\n      Index = 8\n   End\n")]
    [InlineData("   Begin VB.CommandButton Command1\n      Index = 8\n   End\n" + Frame + Command0 + End)]
    [InlineData("   Begin VB.CommandButton Command1\n      Index = 1\n   End\n"
        + "   Begin VB.CommandButton Command1\n      Index = 2\n   End\n"
        + "   Begin VB.CommandButton Command1\n      Index = 3\n   End\n"
        + "   Begin VB.CommandButton Command1\n      Index = 4\n   End\n")]
    public void Distinct_indexes_and_a_single_zero_are_accepted(string controls)
    {
        var sink = new Sink();

        Load(controls, sink);

        sink.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Rendering_a_repeated_index_keeps_both_elements_and_their_index_lines()
    {
        const string index = "      Index = 00 ' original spelling";
        var form = Load(Command0 + "   Begin VB.CommandButton Command1\n" + index + "\n   End\n", new Sink());

        var saved = new Vb6ProjectFileFormat().RenderForm(form, "Form1.frm");

        var lines = saved.Text.ReplaceLineEndings("\n").Split('\n');
        lines.Count(line => line.TrimEnd() == "   Begin VB.CommandButton Command1").Should().Be(2);
        lines.Should().Contain("      Index = 0").And.Contain(index);
    }

    // #8003 and docs/vb6-fidelity-oracle/two-controls-of-one-name.md: the second Begin supplies the line and spelling.
    [Theory]
    [InlineData(Keep + First + Second, 8, "Data1")]
    [InlineData(First + Keep + "   Begin VB.TextBox DATA1\n   End\n", 8, "DATA1")]
    [InlineData(First + Second + Second, 6, "Data1")]
    public void Load_reports_one_omission_per_name(string controls, int line, string name)
    {
        var sink = new Sink();

        Load(controls, sink).LoadedWithErrors.Should().BeFalse("the entire designer remains available for saving");

        var error = sink.Errors.Should().ContainSingle().Subject;
        error.Key.Should().Be("Str.ProjectLoad.RepeatedControlName");
        error.Fallback.Should().Be(Omitted);
        error.Arguments.Should().Equal(line, name);
    }

    [Theory]
    [InlineData(Keep + First)]
    [InlineData(Keep + Indexed)]
    [InlineData(First + "   Begin VB.CommandButton Data1\n      iNdEx = 1\n   End\n")]
    public void Load_accepts_unique_and_indexed_names_without_diagnostics(string controls)
    {
        var sink = new Sink();
        Load(controls, sink).Should().NotBeNull();
        sink.Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("   Begin VB.Menu DATA1\n      Caption = \"Menu\"\n   End\n")]
    [InlineData("   Begin VB.Frame DATA1\n      Begin VB.Label Child\n      End\n   End\n")]
    public void Load_warns_about_a_menu_or_container_without_promising_omission(string second)
    {
        var sink = new Sink();

        Load(First + second, sink).Should().NotBeNull();

        var error = sink.Errors.Should().ContainSingle().Subject;
        error.Key.Should().Be("Str.ProjectLoad.RepeatedControlNameWithMenuOrChildren");
        error.Fallback.Should().Be(MissingIndex);
        error.Arguments.Should().Equal(6, "DATA1");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_save_keeps_every_control_of_the_name(bool hasCompanion)
    {
        var record = hasCompanion ? new byte[] { 3, 0, 0, 0, 1, 10, 2 } : null;
        var citation = hasCompanion ? "      Payload = \"Form1.frx\":0000\n" : "";
        var source = Source(Keep + "   Begin VB.Data Data1\n" + citation + "   End\n" + Second).ReplaceLineEndings("\r\n");
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source,
            new Sink(), record is null ? null : new Dictionary<int, byte[]> { [0] = record })!;

        var saved = new Vb6ProjectFileFormat().RenderForm(form, "Form1.frm");

        var sink = new Sink();
        new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), saved.Text, sink);
        sink.Errors.Should().ContainSingle(error => error.Arguments.Contains("Data1"));
        saved.Text.Should().Contain("Begin VB.CommandButton Keep").And.Contain("Begin VB.Data Data1").And.Contain("Begin VB.TextBox Data1");
        saved.Text.Contains("\"Form1.frx\":0000").Should().Be(hasCompanion);
        if (record is not null)
            saved.Companion.Should().Equal(record);
        else
            saved.Companion.Should().BeNull();
    }

    [Fact]
    public void A_rename_is_saved_and_clears_the_warning()
    {
        var form = Load(First + Second, new Sink());
        form.Components.Last().SetProperty(VBProperties.NameProperty, "Text1");

        var (text, _) = new FormSerializer().Serialize(form, "Form1.frm");
        var sink = new Sink();
        var reopened = new FormDeserializer().Deserialize(form.Owner, text, sink);

        reopened!.Components.Select(c => c.GetPropertyOrDefault(VBProperties.NameProperty))
            .Should().Equal("Form1", "Data1", "Text1");
        sink.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Adding_code_to_a_form_that_ended_at_the_designer_end_keeps_the_whole_code()
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var reader = new FormDeserializer();
        var source = ("VERSION 5.00\nBegin VB.Form Form1\n" + First + Second + "End").ReplaceLineEndings("\n");
        var form = reader.Deserialize(project, source, new Sink())!;
        const string code = "Attribute VB_Name = \"Form1\"\r\nPrivate Sub Form_Load()\r\nEnd Sub\r\n";
        form.UpdateCode(code);

        var saved = new Vb6ProjectFileFormat().RenderForm(form, "Form1.frm");

        reader.Deserialize(project, saved.Text, new Sink())!.Code.ReplaceLineEndings("\r\n")
            .Should().Be(code.ReplaceLineEndings("\r\n"));
    }
}
