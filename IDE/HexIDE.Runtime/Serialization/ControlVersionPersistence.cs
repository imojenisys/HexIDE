using System.Globalization;
using System.Text;
using HexIDE.Language;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Runtime.Serialization;

// VB6 SP6 writes the control's own version on save, even if it read an older one (#9248).
internal static class ControlVersionPersistence
{
    private const string Name = "_Version";

    internal static bool IsLine(string name) => name.Equals(Name, StringComparison.OrdinalIgnoreCase);

    private static int? NumberOf(string type) => ControlLibraries.ForTypeName(type)?.PersistedVersionOf(type[(type.IndexOf('.') + 1)..]);

    private static bool KeepLine(ReadOnlySpan<char> line, int version, bool keepUnreadable = true)
    {
        var equals = line.IndexOf('=');
        if (equals < 0)
            return keepUnreadable;
        var value = line[(equals + 1)..];
        var comment = value.IndexOf('\'');
        if (comment >= 0)
            value = value[..comment];
        value = value.Trim();
        if (value.EndsWith("&", StringComparison.Ordinal))
            value = value[..^1];
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? number == version : keepUnreadable;
    }

    internal static void Write(VbFrmFormatSerializer writer, ComponentInstance instance, CompanionCitations citations) =>
        Write(writer, instance, citations, FormSerializer.FindCarriedProperty(instance, Name));

    internal static void Write(VbFrmFormatSerializer writer, ComponentInstance instance, CompanionCitations citations,
        ComponentInstance.UnknownRawProperty? raw)
    {
        var type = instance.BaseClass is InBoxComponentClass control ? control.TypeNameOf(instance) : instance.VBTypeName;
        var version = NumberOf(type);
        // Unreadable metadata keeps the old writer's treatment. RichTextBox has always written its own number there.
        var keepUnreadable = instance.BaseClass is not RichTextBoxComponentClass;
        if (raw is { } saved && (version is null || (saved.Lines.Count == 1
            ? KeepLine(saved.Lines[0], version.Value, keepUnreadable) : keepUnreadable)))
            FormSerializer.WriteCarriedProperty(writer, saved, citations);
        else if (version is { } number)
            writer.WriteProperty(Name, typeof(int), number);
    }

    // The ListView's version separates its behaviour settings from its appearance and column data.
    internal static bool FollowsListViewVersion(string name) => name.ToLowerInvariant() is
        "icons" or "smallicons" or "colhdricons" or "forecolor" or "backcolor" or "borderstyle" or "appearance"
        or "mousepointer" or "enabled" or "mouseicon" or "font" or "numitems" or "picture"
        || name.StartsWith("ColumnHeader(", StringComparison.OrdinalIgnoreCase);

    internal static string RewriteCarried(string text, IReadOnlyDictionary<string, ModuleDefinition>? projectControls)
    {
        if (!ControlLibraries.All.Any(library => text.Contains(library.Name + ".", StringComparison.OrdinalIgnoreCase)))
            return text;

        var properties = new Dictionary<VBSerializedComponent, List<(string Name, int Line)>>();
        var reader = new VbFrmFormatDeserializer
        {
            OwnPropertyRead = (component, name, line) =>
            {
                if (!properties.TryGetValue(component, out var entries))
                    properties.Add(component, entries = []);
                entries.Add((name, line - 1));
            },
        };
        var (root, _) = reader.Deserialize(text);
        if (reader.UnclosedAtLine is not null)
            return text;

        var lines = new List<(int Start, int End, int Next)>();
        for (var start = 0; start < text.Length;)
        {
            var (end, next) = SourceLines.LineAt(text, start);
            lines.Add((start, end, next));
            start = next;
        }

        var changes = new List<(int Start, int End, string Text)>();
        var pending = new Stack<VBSerializedComponent>();
        pending.Push(root);
        while (pending.TryPop(out var component))
        {
            foreach (var child in component.SubComponents)
                pending.Push(child);
            if (projectControls?.ContainsKey(component.Type) == true || NumberOf(component.Type) is not { } version)
                continue;

            var entries = properties.GetValueOrDefault(component) ?? [];
            var begin = lines[component.BeginLine - 1];
            var beginText = text.AsSpan(begin.Start, begin.End - begin.Start);
            var indent = beginText[..(beginText.Length - beginText.TrimStart().Length)].ToString() + "   ";
            var newLine = FormattableString.Invariant($"{indent}{Name,-16}=   {version}");
            var found = false;
            foreach (var (name, line) in entries)
            {
                if (!IsLine(name))
                    continue;
                found = true;
                var (start, end, _) = lines[line];
                if (!KeepLine(text.AsSpan(start, end - start), version))
                    changes.Add((start, end, newLine));
            }
            if (!found)
            {
                var at = InsertionLine(component, entries);
                changes.Add((lines[at].Start, lines[at].Start, newLine + text[begin.End..begin.Next]));
            }
        }

        if (changes.Count == 0)
            return text;
        var written = new StringBuilder(text.Length);
        var from = 0;
        foreach (var (start, end, line) in changes.OrderBy(change => change.Start))
        {
            written.Append(text, from, start - from).Append(line);
            from = end;
        }
        return written.Append(text, from, text.Length - from).ToString();
    }

    private static int InsertionLine(VBSerializedComponent component, List<(string Name, int Line)> properties)
    {
        var className = component.Type[(component.Type.IndexOf('.') + 1)..].ToLowerInvariant();
        foreach (var (name, line) in properties)
        {
            var key = name.ToLowerInvariant();
            var follows = className switch
            {
                "listview" => FollowsListViewVersion(name),
                "toolbar" => key is "borderstyle" or "buttons" or "mousepointer" or "enabled" or "mouseicon" or "oledropmode",
                "tabstrip" => key is "tabs" or "mousepointer" or "enabled" or "font" or "mouseicon" or "oledropmode",
                "statusbar" => key is "panels" or "mousepointer" or "enabled" or "font" or "mouseicon" or "oledropmode",
                "imagelist" => key == "images",
                _ => !FormSerializer.IsExtentLine(name) && !ExtenderMembers.IsNotOwn(name)
                    && key is not ("align" or "height" or "left" or "tabindex" or "top" or "visible" or "width"),
            };
            if (follows)
                return line;
        }
        return component.PropertiesEndLine - 1;
    }
}
