using System;
using System.Collections.Generic;
using System.Linq;
using HexIDE.IDE;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Serialization;

/// <summary>
/// The texts a library control's block cites from the form's companion, <c>Filter = $"Form1.frx":0000</c>. VB6 puts one there from 131
/// characters on, or with a line break (measured, #6731). They're read here for every property alike, before anything reads the block, so that
/// one nobody has thought of can't reach a program as the citation.
/// </summary>
/// <remarks>
/// The records come from the reader of the form, which has read them from its companion. Nothing here has a path.
/// </remarks>
internal static class CitedTexts
{
    /// <summary>What a control's cited texts say, by the offsets its lines cite, for whoever reads its lines.</summary>
    internal static readonly PropertyClass<IReadOnlyDictionary<int, string>?> Property =
        new("(CitedTexts)", "The texts that the control's own lines cite from the companion.", PropertyCategory.Internal);

    /// <summary>
    /// The properties of a container's carried blocks whose records aren't in the companion, by the block's place in the file. A block is kept
    /// without their lines, so nothing else says that a control made from it lacks one.
    /// </summary>
    internal static readonly PropertyClass<Dictionary<int, List<(string Control, string Property)>>?> MissingFromBlocks =
        new("(MissingFromBlocks)", "The properties that carried blocks were kept without.", PropertyCategory.Internal);

    /// <summary>One citation, at its place in the parsed block.</summary>
    /// <param name="bag">The block's properties, or those of a group in it.</param>
    /// <param name="property">What the property is called to the user, with its group: <c>Panel1.Text</c>.</param>
    internal sealed class Citation(Dictionary<string, object> bag, string key, string property, string written, int offset)
    {
        internal Dictionary<string, object> Bag => bag;
        internal string Key => key;
        internal string Property => property;
        internal string Written => written;
        internal int Offset => offset;
        internal byte[]? Record { get; set; }
        internal string? Text { get; set; }
    }

    /// <summary>
    /// Puts the texts in the places of their citations, and gives the ones that can't be read, with the reason. Those are left out of
    /// <paramref name="block"/>, as VB6 leaves out an empty one.
    /// </summary>
    /// <param name="isModelled">Whether the form's reader takes the control's property of that name itself, record included.</param>
    internal static List<(string Property, string Cause)> Read(VBSerializedComponent block, IReadOnlyDictionary<int, byte[]>? records,
        Vb6TextEncoding? page, Func<string, bool>? isModelled = null)
    {
        var refused = new List<(string, string)>();
        foreach (var citation in block.CitedTexts)
        {
            // A later line for the same property counts, as for any other.
            if (!ReferenceEquals(citation.Bag.GetValueOrDefault(citation.Key), citation.Written))
                continue;
            var own = ReferenceEquals(citation.Bag, block.Properties);
            if (own && isModelled?.Invoke(citation.Key) == true || IsPicture(citation.Key))
                continue;
            var cause = NoRecord;
            if (records?.GetValueOrDefault(citation.Offset) is { } record)
            {
                citation.Record = record;
                citation.Text = TextBoxTextPersistence.Decode(record, dollarPrefixed: true, page, out var refusal);
                cause = refusal;
            }
            if (citation.Text is { } text)
                citation.Bag[citation.Key] = text;
            else
            {
                citation.Bag.Remove(citation.Key);
                refused.Add((citation.Property, cause!));
            }
            if (own)
                for (var i = 0; i < block.PropertyAssignments.Count; i++)
                    if (ReferenceEquals(block.PropertyAssignments[i].Value, citation.Written))
                        block.PropertyAssignments[i] = new(citation.Key, citation.Text ?? "");
        }
        return refused;
    }

    // A picture's citation has no $. One that does is judged by the picture's own reader.
    private static bool IsPicture(string property) =>
        property.EndsWith("Icon", StringComparison.OrdinalIgnoreCase) || property.Contains("Picture", StringComparison.OrdinalIgnoreCase);

    internal const string NoRecord = "the .frx file has no record there";

    /// <summary>The properties of <paramref name="block"/>, and of the controls it holds, that cite a record the companion hasn't got.</summary>
    internal static IEnumerable<(string Control, string Property)> Missing(VBSerializedComponent block, IReadOnlyDictionary<int, byte[]>? records) =>
        block.CitedTexts.Where(c => records?.ContainsKey(c.Offset) != true).Select(c => (block.Name, c.Property))
            .Concat(block.SubComponents.SelectMany(held => Missing(held, records)));

    /// <summary>The texts that <see cref="Read"/> found, by offset, or null for none.</summary>
    internal static IReadOnlyDictionary<int, string>? ByOffset(VBSerializedComponent block)
    {
        Dictionary<int, string>? texts = null;
        foreach (var citation in block.CitedTexts)
            if (citation.Text is { } text)
                (texts ??= [])[citation.Offset] = text;
        return texts;
    }

    /// <summary>The record a value of the block came from, for a save to cite again, or null.</summary>
    internal static byte[]? RecordOf(VBSerializedComponent block, Dictionary<string, object> bag, string key) =>
        block.CitedTexts.FindLast(c => ReferenceEquals(c.Bag, bag) && c.Key.Equals(key, StringComparison.OrdinalIgnoreCase))?.Record;

    /// <summary>
    /// What <paramref name="text"/>, the right side of one of the control's own lines, gives a program. Null for a cited text that can't be
    /// read: a run has refused the form by then, naming the property, and the designer shows the control without it.
    /// </summary>
    internal static Vb6Value? ValueOf(ComponentInstance control, string text) =>
        FormDeserializer.WholeCompanionCitation(text) is not { Start: 1 } citation ? VBLoader.DesignTimeValue(text)
            : control.GetPropertyOrDefault(Property)?.GetValueOrDefault(citation.Offset) is { } cited ? new Vb6Value(cited) : (Vb6Value?)null;

    /// <summary>The same for all of a block that was parsed again from the control's lines, as a TreeView's and a Toolbar's are.</summary>
    internal static void PutInto(VBSerializedComponent again, ComponentInstance control)
    {
        foreach (var citation in again.CitedTexts)
            if (ReferenceEquals(citation.Bag.GetValueOrDefault(citation.Key), citation.Written))
            {
                if (ValueOf(control, citation.Written)?.Value is { } text)
                    citation.Bag[citation.Key] = text;
                else
                    citation.Bag.Remove(citation.Key);
            }
    }
}
