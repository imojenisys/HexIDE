using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Runtime.Serialization;

// These sized controls can be carried as text. Complete their extents when writing that text (#9241).
internal static class CarriedControlExtents
{
    private static readonly HashSet<string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        "MSComCtl2.DTPicker", "MSComCtl2.UpDown", "MSComctlLib.ImageCombo", "MSComCtl2.Animation", "MSComCtl2.FlatScrollBar"
    };

    internal static bool Includes(string type) => Types.Contains(type);

    internal static IEnumerable<string> LinesToWrite(string text, IReadOnlyDictionary<string, ModuleDefinition>? projectControls)
    {
        var raw = text.Split(["\r\n", "\n"], StringSplitOptions.None);
        if (!Types.Any(type => text.Contains($"Begin {type} ", StringComparison.OrdinalIgnoreCase)))
            return raw;

        var (root, _) = new VbFrmFormatDeserializer().Deserialize(text);
        var pending = new Stack<VBSerializedComponent>();
        var sized = new List<VBSerializedComponent>();
        pending.Push(root);
        while (pending.TryPop(out var component))
        {
            if (Includes(component.Type) && projectControls?.ContainsKey(component.Type) != true)
                sized.Add(component);
            foreach (var child in component.SubComponents)
                pending.Push(child);
        }

        var lines = raw.ToList();
        foreach (var component in sized.OrderByDescending(c => c.BeginLine))
            CompletePair(component, lines);
        return lines;
    }

    private static void CompletePair(VBSerializedComponent component, List<string> lines)
    {
        var properties = component.OrderedRawProperties;
        if (properties.Any(p => p.Name.Equals("_ExtentX", StringComparison.OrdinalIgnoreCase))
            && properties.Any(p => p.Name.Equals("_ExtentY", StringComparison.OrdinalIgnoreCase)))
            return;
        if (ReadExtent(component, "Width") is not { } x || ReadExtent(component, "Height") is not { } y)
            return;

        var at = component.BeginLine;
        var extenderEnd = at;
        int? version = null;
        var remove = new List<(int At, int Count)>();
        foreach (var (name, raw) in properties)
        {
            if (name.Equals("_Version", StringComparison.OrdinalIgnoreCase))
                version ??= at;
            if (FormSerializer.IsExtentLine(name))
                remove.Add((at, raw.Count));
            at += raw.Count;
            if (name.ToLowerInvariant() is "align" or "height" or "left" or "tabindex" or "top" or "visible" or "width"
                || ExtenderMembers.IsNotOwn(name))
                extenderEnd = at;
        }
        if (at != component.PropertiesEndLine - 1)
            return;
        // BeginLine is one-based, so it indexes the first property line in the carried text.
        var begin = lines[component.BeginLine - 1];
        var indent = new string(' ', begin.Length - begin.TrimStart().Length + 3);
        var insert = version ?? extenderEnd;
        for (var i = remove.Count - 1; i >= 0; i--)
        {
            var (start, count) = remove[i];
            lines.RemoveRange(start, count);
            if (start < insert)
                insert -= count;
        }
        lines.InsertRange(insert, [FormattableString.Invariant($"{indent}_ExtentX        =   {x}"),
            FormattableString.Invariant($"{indent}_ExtentY        =   {y}")]);
    }

    private static int? ReadExtent(VBSerializedComponent component, string axis)
    {
        var value = component.PropertyAssignments.FindLast(p => p.Key.Equals(axis, StringComparison.OrdinalIgnoreCase)).Value;
        var twips = value switch { int i => i, double d => d, _ => double.NaN };
        var pixels = Math.Round(twips * FormDeserializer.TwipsToPixels);
        return pixels is > 0 and <= (int.MaxValue - 48) / 2540 ? InBoxComponentClass.Extent((int)pixels) : null;
    }
}
