using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using HexIDE.Shared;

namespace HexIDE.Forms.ViewModels.Options;

internal sealed class EditorFontCatalog(Func<IEnumerable<string>> readNames, Func<string, bool?> readFixedWidth)
{
    private readonly Lazy<HashSet<string>> _installed = new(() => readNames().ToHashSet(StringComparer.OrdinalIgnoreCase));

    internal EditorFontCatalog() : this(
        () => FontManager.Current.SystemFonts.Select(family => family.Name),
        name => FontManager.Current.SystemFonts.TryGetGlyphTypeface(name, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal, out var face)
            ? CodeFont.IsFixedWidth(face) : null)
    {
    }

    internal bool Contains(string name) => _installed.Value.Contains(name);

    internal IReadOnlyList<string> Choices => field ??= ReadChoices();

    private string[] ReadChoices()
    {
        var fixedWidth = new List<string>();
        var other = new List<string>();
        foreach (var name in _installed.Value.Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                switch (readFixedWidth(name))
                {
                    case true: fixedWidth.Add(name); break;
                    case false: other.Add(name); break;
                }
            }
            catch (Exception)
            {
                // An unreadable installed face should leave the rest of the list usable.
            }
        }
        return [.. fixedWidth, .. other];
    }
}
