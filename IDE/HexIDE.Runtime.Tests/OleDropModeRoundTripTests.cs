using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Tests;

public class OleDropModeRoundTripTests
{
    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    // #9385. ListView's duplicate lines and the order of the OCX runs were measured in the control oracle pages.
    [Theory]
    [InlineData("VB.Form", "   OLEDropMode     =   1  'Manual")]
    [InlineData("VB.TextBox", "      OLEDropMode     =   1  'Manual")]
    [InlineData("VB.TextBox", "      OLEDropMode     =   2  'Automatic")]
    [InlineData("VB.ListBox", "      OLEDropMode     =   1  'Manual")]
    [InlineData("VB.PictureBox", "      OLEDropMode     =   1  'Manual")]
    [InlineData("VB.Label", "      OLEDropMode     =   1  'Manual")]
    [InlineData("VB.Image", "      OLEDropMode     =   1  'Manual")]
    [InlineData("VB.CommandButton", "      OLEDropMode     =   1  'Manual")]
    [InlineData("VB.Frame", "      OLEDropMode     =   1  'Manual")]
    [InlineData("VB.ComboBox", "      OLEDropMode     =   1  'Manual")]
    [InlineData("RichTextLib.RichTextBox", "      OLEDropMode     =   1")]
    [InlineData("MSComctlLib.ListView", "      OLEDropMode     =   1")]
    [InlineData("MSComctlLib.TreeView", "      OLEDropMode     =   1")]
    public void Saved_mode_is_a_designer_property_and_round_trips(string kind, string line)
    {
        var form = Read(kind, line);
        var component = form.Components.Last();
        component.BaseClass.PropertiesByName.TryGetValue("OLEDropMode", out var property).Should().BeTrue();
        component.TryGetBoxedProperty(property!, out var value).Should().BeTrue();
        Convert.ToInt32(value).Should().Be(line.EndsWith("Automatic", StringComparison.Ordinal) ? 2 : 1);
        var saved = new FormSerializer().Serialize(form, "Form1.frm").frmText.ReplaceLineEndings("\n");
        saved.Split('\n').Where(row => row.Contains("OLEDropMode")).Should().Equal(line);
    }

    [Theory]
    [InlineData("      OLEDropMode     =   &H1&")]
    [InlineData("      oledropmode     =   1")]
    [InlineData("      OLEDropMode     =   0")]
    public void A_ListViews_line_stays_as_it_was_spelled_until_the_value_changes(string line)
    {
        var form = Read("MSComctlLib.ListView", line);
        Lines(form).Should().Equal(line);

        var component = form.Components.Last();
        var property = component.BaseClass.PropertiesByName["OLEDropMode"];
        var other = line.EndsWith('0') ? 1 : 0;
        component.SetUntypedProperty(property, Enum.ToObject(property.PropertyType, other));
        Lines(form).Should().Equal(other == 0 ? [] : Enumerable.Repeat("      OLEDropMode     =   1", 2));

        static IEnumerable<string> Lines(FormDefinition form) => new FormSerializer().Serialize(form, "Form1.frm").frmText.ReplaceLineEndings("\n").Split('\n')
            .Where(row => row.Contains("OLEDropMode", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void An_omitted_form_mode_is_still_omitted()
    {
        var text = new FormSerializer().Serialize(Read("VB.Form", ""), "Form1.frm").frmText;
        text.Should().NotContain("OLEDropMode");
    }

    [Theory]
    [InlineData("VB.Form", "   OLEDropMode     =   1  'Manual", 1)]
    [InlineData("VB.TextBox", "      OLEDropMode     =   1  'Manual", 1)]
    [InlineData("MSComctlLib.ListView", "      OLEDropMode     =   1", 2)]
    public void Designer_changes_write_the_public_setting(string kind, string line, int copies)
    {
        var form = Read(kind, "");
        var component = form.Components.Last();
        component.BaseClass.PropertiesByName.TryGetValue("OLEDropMode", out var property).Should().BeTrue();
        component.SetUntypedProperty(property!, Enum.ToObject(property!.PropertyType, 1));
        var saved = new FormSerializer().Serialize(form, "Form1.frm").frmText.ReplaceLineEndings("\n");
        saved.Split('\n').Where(row => row.Contains("OLEDropMode")).Should().Equal(Enumerable.Repeat(line, copies));
    }

    private static FormDefinition Read(string kind, string line)
    {
        const string root = """
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3090
               ClientWidth = 4680
            """;
        var control = kind == "VB.Form" ? line : $"""
               Begin {kind} Target
                  Height = 450
                  Width = 1200
            {line}
               End
            """;
        return new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"),
            root + "\n" + control + "\nEnd\nAttribute VB_Name = \"Form1\"\n", new Sink())!;
    }
}
