using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using HexIDE.IDE;
using HexIDE.Runtime.BuiltinTypes;
using PropertyChanged.SourceGenerator;
using SkiaSharp;

namespace HexIDE.Forms.ViewModels;

public partial class FontDialogViewModel
{
    [Notify] private string? _selectedFamily;
    private string _familyName;
    [Notify] private string _selectedStyle;
    [Notify] private string _familyText;
    [Notify] private string _styleText;
    [Notify] private double _selectedSize;
    [Notify] private double? _selectedSizeItem;
    [Notify] private string _sizeText;
    [Notify] private int _selectedScriptIndex;
    private readonly Func<string, FontCodePageCoverage> _coverage;
    [Notify] private IReadOnlyList<string> _scriptKeys;
    // Include the saved size even when it is absent from the selected font's list (#910).
    [Notify] private IReadOnlyList<double> _fontSizes;
    private readonly double _initialSize;
    private readonly int? _initialCharset;
    private bool _sizeEdited;
    private bool _synchronizingSize;
    [Notify] private bool _underline;
    [Notify] private bool _strikethrough;

    public TextDecorationCollection PreviewTextDecorations
    {
        get
        {
            var decorations = new TextDecorationCollection();
            if (Underline) decorations.AddRange(TextDecorations.Underline);
            if (Strikethrough) decorations.AddRange(TextDecorations.Strikethrough);
            return decorations;
        }
    }

    // The previews read the generated properties, never their fields: the generator raises a dependent property's
    // change only for a read of the property, so a preview reading `_selectedSize` was never redrawn.

    /// <summary>The sample's size in pixels: the dialog's sizes are points, 12 drawing at 16 (#910).</summary>
    public double PreviewFontSize => SelectedSize * 96.0 / 72.0;

    /// <summary>The sample's face. Bound straight to the name, the sample drew in the default face: the compiled binding
    /// does not make a FontFamily of a string (#1353).</summary>
    public FontFamily PreviewFontFamily => FamilyForDrawing(SelectedFamily);

    private static FontFamily FamilyForDrawing(string? family) =>
        string.IsNullOrWhiteSpace(family) || family.AsSpan().ContainsAny(',', '#')
            ? FontFamily.Default
            : new FontFamily(family);

    // Runtime CommonDialog's choice contract does not yet carry effects (#1084).
    public bool CanEditEffects { get; }
    public bool CanEditCharset => _initialCharset != null;

    public IReadOnlyList<string> FontFamilies { get; }
    public IReadOnlyList<string> FontStyles { get; } = ["Regular", "Bold", "Italic", "Bold Italic"];
    private static readonly double[] StandardSizes = [8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28, 36, 48, 72];

    private static readonly double[] BitmapSizes = [8, 10, 12, 14, 15, 17, 18, 23, 24, 30];

    // Measured order and charsets: docs/vb6-fidelity-oracle/the-design-time-font-dialog-its-script-list-its-sizes-and-the-charset-it-writes.md.
    private static readonly (FontCodePageCoverage Coverage, string Name, int Charset)[] Scripts =
    [
        (FontCodePageCoverage.Latin1, "Western", 0),
        (FontCodePageCoverage.Hebrew, "Hebrew", 177),
        (FontCodePageCoverage.Arabic, "Arabic", 178),
        (FontCodePageCoverage.Greek, "Greek", 161),
        (FontCodePageCoverage.Turkish, "Turkish", 162),
        (FontCodePageCoverage.WindowsBaltic, "Baltic", 186),
        (FontCodePageCoverage.Latin2EasternEurope, "CentralEuropean", 238),
        (FontCodePageCoverage.Cyrillic, "Cyrillic", 204),
        (FontCodePageCoverage.Vietnamese, "Vietnamese", 163),
        (FontCodePageCoverage.Symbol, "Symbol", 2)
    ];

    internal static IReadOnlyList<string> GetScriptKeys(string family, FontCodePageCoverage coverage)
    {
        var scripts = IsBitmapFamily(family) ? [] : Scripts.Where(script => (coverage & script.Coverage) != 0)
            .Select(script => "Str.Dialog.Font.Script." + script.Name).ToArray();
        return scripts.Length == 0 ? ["Str.Dialog.Font.Script.Western"] : scripts;
    }

    private static bool IsBitmapFamily(string family) =>
        string.Equals(family, "MS Sans Serif", StringComparison.OrdinalIgnoreCase);

    private static FontCodePageCoverage ReadCoverage(string? family) =>
        FontManager.Current.TryGetGlyphTypeface(new Typeface(FamilyForDrawing(family)), out var glyphs)
            ? glyphs.CodePageCoverage : FontCodePageCoverage.None;

    private IReadOnlyList<double> SizesFor(string family) =>
        (IsBitmapFamily(family) ? BitmapSizes : StandardSizes).Append(_initialSize).Distinct().Order().ToArray();

    private int CharsetAt(int index) => Scripts.First(script =>
        "Str.Dialog.Font.Script." + script.Name == ScriptKeys[index]).Charset;

    public FontStyle PreviewFontStyle =>
        SelectedStyle.Contains("Italic") ? FontStyle.Italic : FontStyle.Normal;

    public FontWeight PreviewFontWeight =>
        SelectedStyle.Contains("Bold") ? FontWeight.Bold : FontWeight.Normal;

    public event Action<FontDialogResult?>? AcceptRequested;
    public event Action? CancelRequested;

    public FontDialogViewModel(FontDialogResult? initial) : this(initial, null) { }

    internal FontDialogViewModel(FontDialogResult? initial, Func<string, FontCodePageCoverage>? coverage,
        IEnumerable<string>? installedFamilies = null)
    {
        CanEditEffects = initial?.Underline != null && initial.Strikethrough != null;
        _underline = initial?.Underline ?? false;
        _strikethrough = initial?.Strikethrough ?? false;
        // A case-insensitive list match can have a different spelling from the saved name.
        _familyName = initial?.FamilyName ?? "Arial";
        // Avalonia's FontFamily parses commas and source names before exposing its Name.
        FontFamilies = (installedFamilies ?? SKFontManager.Default.FontFamilies)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
        _selectedFamily = MatchFamily(_familyName);
        _coverage = coverage ?? (family => ReadCoverage(MatchFamily(family)));
        _selectedSize   = initial?.Size ?? 12;
        _initialSize = _selectedSize;
        _selectedSizeItem = _selectedSize;
        _sizeText = Math.Round(_selectedSize, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
        _initialCharset = initial?.Charset;
        _scriptKeys = GetScriptKeys(_familyName, _coverage(_familyName));
        _selectedScriptIndex = Enumerable.Range(0, ScriptKeys.Count)
            .FirstOrDefault(index => CharsetAt(index) == (_initialCharset ?? 0), -1);
        _fontSizes = SizesFor(_familyName);
        _selectedStyle  = initial != null ? ToStyleName(initial.Style, initial.Weight) : "Regular";
        _familyText = _familyName;
        _styleText = _selectedStyle;
    }

    private string? MatchFamily(string name) =>
        FontFamilies.FirstOrDefault(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase));

    private void OnFamilyTextChanged()
    {
        if (MatchFamily(FamilyText) is not { } family) return;
        _familyName = family;
        SelectedFamily = family;
    }

    private void OnStyleTextChanged()
    {
        var match = FontStyles.FirstOrDefault(s => string.Equals(s, StyleText, StringComparison.OrdinalIgnoreCase));
        if (match != null) SelectedStyle = match;
    }

    private void OnSelectedFamilyChanged()
    {
        if (SelectedFamily is not { } family) return;
        _familyName = family;
        var selected = SelectedScriptIndex >= 0 && SelectedScriptIndex < ScriptKeys.Count
            ? ScriptKeys[SelectedScriptIndex] : null;
        ScriptKeys = GetScriptKeys(family, _coverage(family));
        SelectedScriptIndex = Math.Max(0, ScriptKeys.ToList().IndexOf(selected!));
        FontSizes = SizesFor(family);
        FamilyText = family;
    }
    private void OnSelectedStyleChanged() => StyleText = SelectedStyle;

    private void OnSizeTextChanged()
    {
        if (_synchronizingSize) return;
        _sizeEdited = true;
        _synchronizingSize = true;
        try
        {
            SelectedSizeItem = FontSizes.Select(size => (double?)size).FirstOrDefault(size =>
                size!.Value.ToString(CultureInfo.InvariantCulture) == SizeText);
            if (BigInteger.TryParse(SizeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var typed)
                && typed >= 1 && typed <= 2236)
                SelectedSize = VBFontSizing.SnapDialogSize((double)typed);
        }
        finally { _synchronizingSize = false; }
    }

    private void OnSelectedSizeItemChanged()
    {
        if (_synchronizingSize || SelectedSizeItem is not { } size) return;
        _synchronizingSize = true;
        try
        {
            SelectedSize = size;
            SizeText = size.ToString(CultureInfo.InvariantCulture);
            _sizeEdited = false;
        }
        finally { _synchronizingSize = false; }
    }

    // The dialog's 96-dpi measurements are in #4153. An untouched fractional font must survive OK.
    public string? Accept()
    {
        var size = SelectedSize;
        if (_sizeEdited)
        {
            if (string.IsNullOrEmpty(SizeText)) size = _initialSize;
            else
            {
                if (!BigInteger.TryParse(SizeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var typed))
                    return "Str.Dialog.Font.SizeNotNumber";
                if (typed == 0) size = _initialSize;
                else if (typed < 1 || typed > 2236) return "Str.Dialog.Font.SizeOutOfRange";
                else size = VBFontSizing.SnapDialogSize((double)typed);
            }
        }
        var result = new FontDialogResult(
            _familyName,
            _selectedStyle.Contains("Italic") ? FontStyle.Italic : FontStyle.Normal,
            _selectedStyle.Contains("Bold")   ? FontWeight.Bold   : FontWeight.Normal,
            size, _underline, _strikethrough,
            CanEditCharset && SelectedScriptIndex >= 0 && SelectedScriptIndex < ScriptKeys.Count
                ? CharsetAt(SelectedScriptIndex) : null);
        AcceptRequested?.Invoke(result);
        return null;
    }

    public void Cancel() => CancelRequested?.Invoke();

    private static string ToStyleName(FontStyle style, FontWeight weight) =>
        (weight >= FontWeight.Bold, style == FontStyle.Italic) switch
        {
            (true,  true)  => "Bold Italic",
            (true,  false) => "Bold",
            (false, true)  => "Italic",
            _              => "Regular"
        };
}
