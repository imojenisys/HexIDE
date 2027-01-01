using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Runtime.Serialization;

internal static class RepeatedControlIndexes
{
    private const string Diagnostic = "Str.ProjectLoad.PropertyNotSet";
    private const string Property = "Index";
    private const string Message = "Line {0}: Property {1} in {2} could not be set.";

    internal readonly record struct Entry(string Name, int Index, int Line)
    {
        internal void Log(IDeserializeErrorSink sink) => sink.LogError(Diagnostic, Message, Line, Property, Name);
    }

    internal readonly record struct Placement(ComponentInstance Owner, int? CarriedOrder, Entry Saved);

    internal static readonly PropertyClass<List<Placement>?> LoadedPlacements =
        new("(RepeatedControlIndexes)", "Saved Index locations for a form with a repeated index.", PropertyCategory.Internal);

    internal static int? DiagnosticLine(string key, object[] arguments) =>
        key == Diagnostic && arguments is [int line, Property, string] ? line : null;

    // #8099 and docs/vb6-fidelity-oracle/control-arrays.md: the second Index supplies the line.
    internal static Entry[] InFile(VBSerializedComponent root) =>
        Find(SavedIndexes(RepeatedControlNames.BlocksInFile(root).Skip(1))).ToArray();

    internal static IEnumerable<Entry> SavedIndexes(VBSerializedComponent root) =>
        SavedIndexes(RepeatedControlNames.BlocksInFile(root));

    private static IEnumerable<Entry> SavedIndexes(IEnumerable<VBSerializedComponent> blocks)
    {
        foreach (var block in blocks)
            if (SavedIndexOf(block) is { } saved)
                yield return saved;
    }

    internal static Entry? SavedIndexOf(VBSerializedComponent block)
    {
        if (block.IndexPropertyLine <= 0
            || block.OrderedRawProperties.Find(property => property.Name.Equals(Property, StringComparison.OrdinalIgnoreCase))
                .RawLines is not [var raw])
            return null;

        return IndexOf(raw) is { } index ? new(block.Name, index, block.IndexPropertyLine) : null;
    }

    private static int? IndexOf(string raw)
    {
        var equals = raw.IndexOf('=');
        if (equals < 0)
            return null;

        var value = VbFrmFormatDeserializer.WithoutPropertyComment(raw)[(equals + 1)..].Trim();
        // #7893 measured hexadecimal Index values, including a trailing ampersand.
        return (VBLoader.TryParseControlArrayIndexValue(value, out var index)
            || FormDeserializer.TryReadShortRadixLiteral(value, allowOctal: false, out index))
            && index is >= 0 and <= short.MaxValue ? index : null;
    }

    private static IEnumerable<Entry> Find(IEnumerable<Entry> entries)
    {
        var names = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries.OrderBy(entry => entry.Line))
        {
            if (!names.TryGetValue(entry.Name, out var indexes))
                names.Add(entry.Name, indexes = []);
            if (!indexes.Add(entry.Index))
                yield return entry;
        }
    }

    internal static VBCompileErrorException? Refusal(FormDefinition form, ComponentInstance root)
    {
        if (root.GetPropertyOrDefault(LoadedPlacements) is not { } placements)
            return null;

        var controls = form.Components.ToHashSet();
        // Check the current name and index so a designer repair (or Undo) takes effect before saving.
        IEnumerable<Entry> CurrentIndexes()
        {
            foreach (var (owner, carriedOrder, saved) in placements)
            {
                if (!controls.Contains(owner))
                    continue;
                if (carriedOrder is { } order)
                {
                    if (owner.PreservedChildSubtrees.Any(block => block.DocumentOrder == order))
                        yield return saved;
                }
                else if (owner.GetPropertyOrDefault(VBProperties.NameProperty) is { } name
                    && owner.UnknownRawProperties.Find(property => property.Name.Equals(Property, StringComparison.OrdinalIgnoreCase))
                        .Lines is [var raw] && IndexOf(raw) is { } index)
                {
                    yield return saved with { Name = name, Index = index };
                }
            }
        }

        var clash = Find(CurrentIndexes()).FirstOrDefault();
        if (clash.Line == 0)
            return null;

        var fileName = Path.GetFileName(form.AbsolutePath) ?? form.Name + ".frm";
        var message = string.Format(CultureInfo.InvariantCulture, Message, clash.Line, Property, clash.Name);
        var error = new VBCompileErrorException($"{fileName}: {message}") { Line = clash.Line };
        ErrorPlace.Note(error, form.Name, clash.Line, "");
        return error;
    }
}
