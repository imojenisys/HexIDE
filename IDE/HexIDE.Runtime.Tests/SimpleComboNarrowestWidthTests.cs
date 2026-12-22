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
        public void LogError(string error) => throw new InvalidOperationException(error);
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
        CheckWidth(loaded, expected, "Style = 1");
    }

    [Theory]
    [InlineData("Style = 1\nBeginProperty Font\nName = \"Arial\"\nSize = 12\nWeight = 400\nItalic = 0\nEndProperty")]
    [InlineData("Style = 1\nAppearance = 0")]
    [InlineData("Style = 1", "Frame")]
    [InlineData("Style = 0")]
    [InlineData("Style = 2")]
    public void Excluded_combos_keep_the_saved_width(string properties, string? container = null)
    {
        CheckWidth(114, 114, properties, container);
    }

    private static void CheckWidth(int loaded, int expected, string properties, string? container = null)
    {
        const string header = "Begin VB.ComboBox Combo1";
        var combo = $"{header}\nWidth = {loaded}\nHeight = 960\n{properties}\nEnd\n";
        var controls = container is null ? combo : $"Begin VB.{container} Container1\n{combo}End\n";
        var source = $"VERSION 5.00\nBegin VB.Form Form1\n{controls}End\nAttribute VB_Name = \"Form1\"\n";
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"),
            source.ReplaceLineEndings("\r\n"), new Sink())!;
        form.LoadedWithErrors.Should().BeFalse();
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
