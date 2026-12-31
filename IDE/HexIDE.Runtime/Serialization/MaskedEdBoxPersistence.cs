using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;

namespace HexIDE.Runtime.Serialization;

// The saved-file table in the MaskedEdBox oracle (#1098). These are carried properties, not designer editors.
internal static class MaskedEdBoxPersistence
{
    internal static readonly PropertyClass<VBSerializedComponent?> SavedProperty =
        new("(MaskEdBoxSaved)", "", PropertyCategory.Internal);

    private static readonly (string Name, object Default)[] Scalars =
    [
        ("BorderStyle", 1), ("ClipMode", 0), ("MousePointer", 0), ("Appearance", 1),
        ("BackColor", -2147483643), ("ForeColor", -2147483640),
        ("PromptInclude", true), ("AllowPrompt", false), ("AutoTab", false),
        ("HideSelection", true), ("Enabled", true), ("MaxLength", 64),
        ("OLEDragMode", 0), ("OLEDropMode", 0),
    ];

    internal static bool OwnLine(string name) => Scalars.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        || new[] { "Font", "MouseIcon", "Format", "Mask", "PromptChar", "Text" }.Contains(name, StringComparer.OrdinalIgnoreCase);

    internal static bool CanWrite(VBSerializedComponent saved) => saved.Properties.Keys.All(name =>
        name.Equals("MouseIcon", StringComparison.OrdinalIgnoreCase)
            ? saved.HasPictureCitation(name)
            : MaskedEdBoxComponentClass.Instance.Member(name) is not { IsFrmProperty: true } || OwnLine(name));

    internal static void Loaded(ComponentInstance instance, VBSerializedComponent saved)
    {
        instance.SetProperty(SavedProperty, saved);
        if (!saved.Properties.ContainsKey("Width")) instance.SetProperty(VBProperties.WidthProperty, 200);
        if (!saved.Properties.ContainsKey("Height")) instance.SetProperty(VBProperties.HeightProperty, 75);
    }

    internal static void Load(ComponentInstance instance)
    {
        var saved = instance.GetPropertyOrDefault(SavedProperty);
        // Saved properties are a later slice; none may disappear silently at F5.
        foreach (var property in instance.UnknownRawProperties)
        {
            if (property.Name is "_ExtentX" or "_ExtentY" or "_Version" || ExtenderMembers.IsNotOwn(property.Name)) continue;
            var value = saved?.Properties.GetValueOrDefault(property.Name);
            // The form reader already normalizes the extender's saved TabIndex into the component.
            if (property.Name.Equals("TabIndex", StringComparison.OrdinalIgnoreCase) && instance.TryGetProperty(VBProperties.TabIndexProperty, out _)) continue;
            if (property.Name == "PromptChar" && value is "_") continue;
            if (property.Name.Equals("MouseIcon", StringComparison.OrdinalIgnoreCase) && saved?.HasPictureCitation(property.Name) == true)
                continue;
            throw new NotImplementedException("Loading MaskEdBox saved properties is not implemented (#1098)");
        }
    }

    internal static void Write(VbFrmFormatSerializer vb, ComponentInstance instance, CompanionCitations citations)
    {
        var saved = instance.GetPropertyOrDefault(SavedProperty);
        if (saved is not null && !CanWrite(saved))
            throw new NotImplementedException("MaskEdBox persistence is not implemented (#1098)");
        void Scalar(string name, object fallback)
        {
            var value = saved?.Properties.GetValueOrDefault(name) ?? fallback;
            if (fallback is bool && value is int number) value = number != 0;
            if (!Equals(value, fallback))
                vb.WriteProperty(name, fallback.GetType(), value, fallback is bool ? saved?.GetPropertyComment(name) : null);
        }
        foreach (var (name, fallback) in Scalars) Scalar(name, fallback);
        // VB6 SP6 puts MouseIcon between the first OLEDropMode and Format (#9167).
        foreach (var raw in instance.UnknownRawProperties)
            if (raw.Name.Equals("Font", StringComparison.OrdinalIgnoreCase) || raw.Name.Equals("MouseIcon", StringComparison.OrdinalIgnoreCase))
                FormSerializer.WriteCarriedProperty(vb, raw, citations);
        // A text that the file cites goes back to its record.
        void Text(string name, string fallback, bool always = false)
        {
            if (saved is not null && CitedTexts.RecordOf(saved, saved.Properties, name) is { } record)
                vb.WriteRawProperty(name, "$" + citations.Cite(record));
            else if (always)
                vb.WriteProperty(name, typeof(string), saved?.Properties.GetValueOrDefault(name) ?? fallback);
            else
                Scalar(name, fallback);
        }
        Text("Format", "");
        Text("Mask", "");
        Text("PromptChar", "_", always: true);
        // VB6 writes the two non-default OLE modes a second time, after PromptChar.
        Scalar("OLEDragMode", 0);
        Scalar("OLEDropMode", 0);
    }
}
