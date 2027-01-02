using System.Collections.Generic;

namespace HexIDE.Runtime.Serialization;

public class VBSerializedComponent
{
    public int BeginLine { get; set; }
    internal int PropertiesEndLine { get; set; }
    internal int EndLine { get; set; }
    internal int IndexPropertyLine { get; set; }
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public Dictionary<string, object> Properties { get; } = new Dictionary<string, object>();
    // Assignments in source order, including duplicates (#4096). Properties remains the final-value bag.
    public List<KeyValuePair<string, object>> PropertyAssignments { get; } = new();
    // Scalar text before ParseValue, aligned with PropertyAssignments; null for property blocks (#4317).
    internal List<(string? Value, string? Line)> PropertyValueTexts { get; } = new();

    internal (string? Value, string? Line) GetPropertyText(string name)
    {
        var index = PropertyAssignments.FindLastIndex(assignment => assignment.Key == name);
        return index >= 0 && index < PropertyValueTexts.Count ? PropertyValueTexts[index] : default;
    }

    internal string? GetPropertyComment(string name) => VbFrmFormatDeserializer.ReadPropertyComment(GetPropertyText(name).Line);

    internal bool HasPictureCitation(string name) =>
        FormDeserializer.WholeCompanionCitation(GetPropertyText(name).Value) is { Start: 0 };

    /// <summary>Every <c>$"Form1.frx":0000</c> in the block, those in its groups included, in file order.</summary>
    internal List<CitedTexts.Citation> CitedTexts { get; } = new();

    public List<VBSerializedComponent> SubComponents { get; } = new List<VBSerializedComponent>();

    // Raw lines for each property entry, in file order.
    // Scalar: one entry with a single line. Block (BeginProperty...EndProperty): one entry with all lines.
    // Used to preserve unknown properties verbatim on save.
    public List<(string Name, List<string> RawLines)> OrderedRawProperties { get; } = new();
}
