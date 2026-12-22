using System.Globalization;
using System.Linq;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Tests;

public class SimpleComboNarrowestWidthTests
{
    private sealed class Sink : IDeserializeErrorSink
    {
        public List<string> Errors { get; } = new();
        public void LogError(string error) => Errors.Add(error);
    }

    // VB6 SP6 native and p-code readback in #6665, oracle PR #7663 (ms6665).
    [Theory]
    [InlineData(114, 390)]
    [InlineData(374, 390)]
    [InlineData(382, 390)]
    [InlineData(383, 383)]
    [InlineData(389, 389)]
    [InlineData(390, 390)]
    [InlineData(405, 405)]
    public void Default_3D_simple_combo_compares_loaded_width_in_rounded_pixels(int loaded, int expected)
    {
        CheckWidth($"Width = {loaded}", expected, "Style = 1");
    }

    // #6665, oracle PR #7682: VB6 SP6 reads the fractional widths in native and p-code alike.
    [Theory]
    [InlineData("114.5", 390)]
    [InlineData("382.4", 390)]
    [InlineData("382.6", 383)]
    public void Default_3D_simple_combo_rounds_fractional_width_before_applying_the_minimum(string loaded, int expected)
    {
        CheckWidth($"Width = {loaded}", expected, "Style = 1");
    }

    // #6665, oracle PR #7682: VB6 SP6's IDE saves 390 after refusing the trailing False.
    // The reader keeps the readable width in either order (#4317).
    [Theory]
    [InlineData("Width = 114.5\nWidth = False")]
    [InlineData("Width = False\nWidth = 114.5")]
    public void Default_3D_simple_combo_applies_the_minimum_to_the_readable_width(string widths)
    {
        CheckWidth(widths, 390, "Style = 1", refusedWidth: true);
    }

    [Theory]
    [InlineData("Style = 1\nBeginProperty Font\nName = \"Arial\"\nSize = 12\nWeight = 400\nItalic = 0\nEndProperty")]
    [InlineData("Style = 1\nAppearance = 0")]
    [InlineData("Style = 1", "Frame")]
    [InlineData("Style = 0")]
    [InlineData("Style = 2")]
    public void Excluded_combos_keep_the_saved_width(string properties, string? container = null)
    {
        CheckWidth("Width = 114", 114, properties, container);
    }

    private static void CheckWidth(string widthLines, int expected, string properties, string? container = null,
        bool refusedWidth = false)
    {
        const string header = "Begin VB.ComboBox Combo1";
        var combo = $"{header}\n{widthLines}\nHeight = 960\n{properties}\nEnd\n";
        var controls = container is null ? combo : $"Begin VB.{container} Container1\n{combo}End\n";
        var source = $"VERSION 5.00\nBegin VB.Form Form1\n{controls}End\nAttribute VB_Name = \"Form1\"\n";
        var sink = new Sink();
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"),
            source.ReplaceLineEndings("\r\n"), sink)!;
        sink.Errors.Should().Equal(refusedWidth ? ["Property Width in Combo1 had an invalid value."] : []);
        form.LoadedWithErrors.Should().Be(refusedWidth);
        form.CanSaveFaithfully.Should().BeTrue();
        var control = form.Components.Single(c => c.BaseClass is ComboBoxComponentClass);
        control.GetPropertyOrDefault(VBProperties.WidthProperty).Should().BeApproximately(expected / 15d, 1e-9);

        var saved = new FormSerializer().Serialize(form, "Form1.frm").frmText.ReplaceLineEndings("\n").Split('\n');
        var widths = saved.SkipWhile(line => line.Trim() != header)
            .TakeWhile(line => line.Trim() != "End")
            .Select(line => line.TrimStart())
            .Where(line => line.StartsWith("Width ", StringComparison.Ordinal))
            .Select(line => line.Split('=')[1].Trim());
        widths.Should().Equal(expected.ToString(CultureInfo.InvariantCulture));
    }
}
