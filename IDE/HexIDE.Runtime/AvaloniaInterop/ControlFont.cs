using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.AvaloniaInterop;

// A reference shared by Set, separate from the value descriptor used by the designer and .frm writer (#934).
internal sealed class ControlFont : ICSharpProxy, ICSharpPropertyBag
{
    internal static readonly AttachedProperty<bool> NotImplementedProperty =
        AvaloniaProperty.RegisterAttached<ControlFont, Control, bool>("FontNotImplemented");
    private static readonly ConditionalWeakTable<Control, ControlFont> fonts = new();
    private readonly List<WeakReference<Control>> owners = new();
    private VBFont font;
    private bool hasRealizedWeight;
    private bool standalone;
    private bool ofUserControl;
    private bool fromSavedBlock;
    private bool propertiesRead;
    private bool unmeasuredDefaultMetrics;
    // A free-standing StdFont that was given a name keeps it. One without has the font that Windows chooses for its height, or Arial once its weight was set.
    private bool named;
    private bool weighed;
    // What the program asked for, where the family has a weight of its own.
    private int? askedWeight;
    // The size a StdFont was asked for. A bitmap font reads the one it comes in, and the next name starts from what was asked.
    private double? wantedSize;
    private PropertyBagFont? requested = PropertyBagFont.Fresh;

    internal PropertyBagFont Persistence => standalone && !fromSavedBlock
        ? propertiesRead ? PropertyBagFont.FromDescriptor(font) : requested ?? throw PropertyBagFont.Unmeasured()
        : throw PropertyBagFont.Unmeasured();

    internal static ControlFont FromPersistence(PropertyBagFont stream) =>
        new(stream.Realized()) { standalone = true, named = stream.Name != "", requested = stream };

    // Writing a Font from a saved UserControl block into a standalone bag is unmeasured (#5533).
    internal static ControlFont FromSavedBlock(VBFont font) =>
        new(FontMembers.Snapped(font)) { standalone = true, named = true, fromSavedBlock = true, requested = null };

    internal ControlFont CopyForPropertyBag() => FromPersistence(Persistence);

    internal ControlFont CopyForUserControlLoad() => new(font) { standalone = true, named = true, requested = null };

    private ControlFont(VBFont font, bool intrinsic = false)
    {
        this.font = font;
        IsIntrinsicFont = intrinsic;
    }

    internal bool IsIntrinsicFont { get; }

    // Initial values measured on VB6 SP6, native and p-code (#4781).
    internal static ControlFont CreateStandalone() => new(FontMembers.Snapped(
        new VBFont("MS Sans Serif", 8.25, charset: 0, weight: VBFont.NormalWeight))) { standalone = true };

    internal static bool AppliesTo(Control control) => IsIntrinsicOwner(control) || ResetsToForm(control)
        || IsAbsent(control) || control.GetValue(NotImplementedProperty);

    private static bool IsIntrinsicOwner(Control control) => FormRoot.View(control) is not null
        || control is VBLabel or VBTextBox or VBCommandButton or VBCheckBox or VBOptionButton
            or VBComboBox or VBListBox or VBFrame or VBPictureBox or VBMSFlexGrid || IsCommonControl(control);

    internal static bool IsCommonControl(Control control) =>
        control is VBStatusBar or VBSSTab or VBTabStrip or VBTreeView or VBListView;

    private static bool ResetsToForm(Control control) =>
        control is VBMSFlexGrid or VBMaskEdBox or VBDTPicker or VBMonthView;

    internal static bool TakesReferenceByLet(object? control) => control is VBDTPicker or VBMonthView;

    internal static bool IsMissingAlias(string name) =>
        name.ToLowerInvariant() is "fontname" or "fontsize" or "fontbold";

    internal static void ApplySaved(Control control, ComponentInstance instance)
    {
        if (instance.TryGetProperty(VBProperties.FontProperty, out var saved))
            AttachedProperties.SetFont(control, saved);
    }

    // #9381: the calendar controls take a Font reference even without Set.
    internal static bool TryLetReference(Control control, Vb6Value value, bool lateBound)
    {
        if (!lateBound && value.Type == Vb6Value.ValueType.String && !value.HeldAsVariant)
            throw new VBCompileErrorException("Type mismatch");
        if (value.Value is not ControlFont)
            return false;
        Set(control, value);
        return true;
    }

    internal static bool LetName(Control control, Vb6Value value)
    {
        // A value assignment writes Name; Set is handled separately by the statement executor.
        _ = Get(control);
        return FontMembers.TrySet(control, "FontName", value);
    }

    internal static void Let(Control control, Vb6Value value)
    {
        // #9031: TreeView does not compile a direct scalar put to Font.
        if (control is VBTreeView && value.Value is not ControlFont)
            throw new NotImplementedException("A TreeView's Font takes another Font, as in VB6, and not a value by itself (#9031)");
        if (value.Value is ControlFont source)
            value = source.DefaultValue;
        var target = Get(control);
        if (!OperatingSystem.IsWindows() && value.Value is string name && FontMembers.Takes(name))
            AttachedProperties.SetFont(control, FontMembers.Named(target.font, value));
        else
            target.TrySetProperty("Name", value);
    }

    internal static ControlFont Get(Control control)
    {
        RefuseAbsent(control);
        if (fonts.TryGetValue(control, out var existing))
            return existing;
        // Filesystem lists derive from ComboBox and ListBox. Keep their earlier Font member support (#7585).
        var descriptor = AttachedProperties.GetFont(control);
        var result = new ControlFont(FontMembers.Snapped(descriptor ?? VBFont.Default),
            intrinsic: IsIntrinsicOwner(control) && !FileSystemListMembers.IsFileSystemList(control))
        {
            standalone = control is VBUserControl,
            named = control is VBUserControl,
            ofUserControl = control is VBUserControl,
            unmeasuredDefaultMetrics = control is VBMonthView && descriptor is null,
        };
        result.Attach(control, notify: false);
        return result;
    }

    /// <summary>The controls VB6 gives no Font at all, so reading or writing one raises 438 (#934).</summary>
    internal static bool IsAbsent(Control control) => control is VBScrollBar or VBTimer or VBShape or VBLine or VBImage;

    private static void RefuseAbsent(Control control)
    {
        if (control.GetValue(NotImplementedProperty))
            throw new NotImplementedException("Font on this placeholder control is not implemented (#7585)");
        if (IsAbsent(control))
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        if (AttachedProperties.GetFont(control) is null && !ResetsToForm(control))
            throw new NotImplementedException("Font on this control is not implemented (#7585)");
    }

    internal static bool HandlesFormSet(Vb6Value value) => value.Value is ControlFont
        or VbObject { ClassDef.Kind: InterpreterModuleKind.Form } || value == Vb6Value.Nothing;

    internal static void Set(Control control, Vb6Value value)
    {
        VBProps.RefuseIfRemoved(control);
        RefuseAbsent(control);
        if (value.Type == Vb6Value.ValueType.Object && value.Value is null)
        {
            // #9381: take the form's current font values and let go of the previous reference.
            if (ResetsToForm(control))
            {
                if (!FormControls.TryOf(control, out var controls) || controls.Form?.FormWindow is not { } form)
                    throw new NotImplementedException("Resetting Font without an owning form is not implemented (#9381)");
                new ControlFont(Get(form).font, intrinsic: IsIntrinsicOwner(control)).Attach(control);
                return;
            }
            // The StatusBar and ListView oracle rows record a reset. #9031 gives the other three a no-op.
            if (control is VBStatusBar or VBListView)
                new ControlFont(VBFont.Default, intrinsic: true).Attach(control);
            else if (!IsCommonControl(control))
                throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
            return;
        }
        if ((FormRoot.View(control) is not null || control is VBStatusBar or VBListView)
            && value.Value is VbObject { ClassDef.Kind: InterpreterModuleKind.Form })
            throw new VBRunTimeException(VBStandardError.TypeMismatch);
        if (value.Value is not ControlFont shared)
            throw new NotImplementedException("Set Font from this object is not implemented (#7585)");
        if (shared.unmeasuredDefaultMetrics)
            throw UnmeasuredMonthViewFont();
        shared.Attach(control);
    }

    private static NotImplementedException UnmeasuredMonthViewFont() =>
        new("The default MonthView Font metrics are not implemented (#9381)");

    private void Attach(Control control, bool notify = true)
    {
        // Whether a control realizes a StdFont it shares, or a change made through the control, is unmeasured, so
        // an unread font stops being written from its request once it is shared (#4741's review).
        if (standalone && !propertiesRead)
            requested = null;
        if (fonts.TryGetValue(control, out var previous))
        {
            if (ReferenceEquals(previous, this))
            {
                if (notify)
                    Publish();
                return;
            }
            previous.owners.RemoveAll(owner => !owner.TryGetTarget(out var target) || ReferenceEquals(target, control));
            fonts.Remove(control);
        }
        fonts.Add(control, this);
        owners.Add(new WeakReference<Control>(control));
        Publish(notify);
    }

    internal static bool DescriptorChanged(Control control, VBFont descriptor)
    {
        if (fonts.TryGetValue(control, out var reference))
        {
            if (reference.font.Weight != descriptor.Weight || reference.font.FontFamilyName != descriptor.FontFamilyName)
                reference.hasRealizedWeight = false;
            reference.font = descriptor;
            reference.askedSize = null;
            reference.wantedSize = null;
            reference.Publish();
            return true;
        }
        return false;
    }

    internal static bool TryDescriptor(Control control, out VBFont descriptor)
    {
        if (fonts.TryGetValue(control, out var reference))
        {
            descriptor = reference.font;
            return true;
        }
        descriptor = default;
        return false;
    }

    private void Publish(bool notify = true)
    {
        owners.RemoveAll(owner => !owner.TryGetTarget(out _));
        var targets = new List<Control>();
        foreach (var owner in owners)
            if (owner.TryGetTarget(out var control))
                targets.Add(control);
        var changedLabels = new List<VBLabel>();
        foreach (var control in targets)
        {
            if (control is VBLabel label && AttachedProperties.GetFont(label) != font)
                changedLabels.Add(label);
            control.SetValue(AttachedProperties.FontProperty, font);
            ControlPositions.FitToRows(control);
        }
        // Publish every owner's descriptor before calling code which may itself change the shared font.
        if (notify)
        {
            foreach (var label in changedLabels)
                LabelAutoSize.Resize(label);
            foreach (var control in targets)
                FormAmbients.Changed(control, "Font");
        }
    }

    internal Vb6Value DefaultValue
    {
        get
        {
            propertiesRead = true;
            return new(font.FontFamilyName);
        }
    }

    public bool TryGetProperty(string name, out Vb6Value value)
    {
        // The MonthView oracle's default row records the name. Set and reset supply a full descriptor.
        if (unmeasuredDefaultMetrics && !name.Equals("Name", StringComparison.OrdinalIgnoreCase))
            throw UnmeasuredMonthViewFont();
        propertiesRead = true;
        value = name.ToLowerInvariant() switch
        {
            "name" => DefaultValue,
            "size" => Vb6Value.NewCurrency((decimal)font.Size),
            "bold" => new Vb6Value(font.Weight > 550),
            "italic" => new Vb6Value(font.Italic),
            "weight" => new Vb6Value(hasRealizedWeight || standalone && font.Weight is 350 or 500 or 900
                ? font.Weight : font.Weight > 550 ? 700 : 400),
            "charset" => new Vb6Value(font.Charset),
            "underline" when standalone || IsIntrinsicFont => new Vb6Value(font.Underline),
            "strikethrough" when standalone || IsIntrinsicFont => new Vb6Value(font.Strikethrough),
            _ => throw new NotImplementedException($"Font.{name} is not implemented (#7585)"),
        };
        return true;
    }

    private bool HasCommonControlOwner => owners.Exists(owner => owner.TryGetTarget(out var control) && IsCommonControl(control));

    public bool TrySetProperty(string name, Vb6Value value)
    {
        if (unmeasuredDefaultMetrics)
            throw UnmeasuredMonthViewFont();
        // The ListView oracle records Times New Roman 18 (#2895) and a shared StdFont's Size = 20
        // keeping the bitmap face at 19.5 (a-controls-font-object.md). The common controls share that path (#9031).
        if (standalone && !ofUserControl && HasCommonControlOwner && name.Equals("Size", StringComparison.OrdinalIgnoreCase)
            && value.Type == Vb6Value.ValueType.Integer && value.Value is 20)
        {
            font = FontMembers.Snapped(FontMembers.With(font, size: 20));
            askedSize = 20;
            Publish();
            return true;
        }
        if (standalone && TrySetStandalone(name, value))
        {
            if (!propertiesRead) requested = requested?.Assigned(name, value);
            Publish();
            return true;
        }
        if (!standalone && name.Equals("Name", StringComparison.OrdinalIgnoreCase))
        {
            // #6873: Null and Error raise 13; the measured scalars use the same text as CStr.
            if (value.IsNull || value.Type == Vb6Value.ValueType.Error)
                throw new VBRunTimeException(VBStandardError.TypeMismatch);
            var family = value.Type switch
            {
                var type when type == Vb6Value.ValueType.String => value.Value as string ?? throw UnimplementedName(),
                var type when type == Vb6Value.ValueType.EmptyVariant || type is not null && VbNumeric.IsDeclarableScalar(type) =>
                    VbDisplay.ToText(value),
                _ => throw UnimplementedName(),
            };
            if (OperatingSystem.IsWindows())
            {
                font = WindowsFontMapper.Realize(font, family);
                // Font.Name can realize an exact weight such as Arial Black's 900 (#6816).
                hasRealizedWeight = true;
            }
            else
            {
                var installed = FontManager.Current.SystemFonts.FirstOrDefault(f =>
                    f.Name.Equals(family, StringComparison.OrdinalIgnoreCase));
                // Keep #2895's measured Times New Roman name when drawing needs a substitute.
                var nameToDraw = installed?.Name ?? (family == "Times New Roman" ? family : throw UnimplementedName());
                font = new VBFont(nameToDraw, font.Size, italic: font.Italic, charset: font.Charset,
                    underline: font.Underline, strikethrough: font.Strikethrough, weight: font.Weight);
            }
            askedSize = null;
            Publish();
            return true;
        }
        // #4448 measured Bold = True, including a StdFont shared with Set Font.
        if (name.Equals("Bold", StringComparison.OrdinalIgnoreCase)
            && value.Type == Vb6Value.ValueType.Boolean && value.Value is true)
        {
            font = new VBFont(font.FontFamilyName, font.Size, italic: font.Italic, charset: font.Charset,
                underline: font.Underline, strikethrough: font.Strikethrough, weight: VBFont.BoldWeight);
            askedSize = null;
            Publish();
            return true;
        }
        // Three sizes that every control's Font takes, a filesystem list's included. Each is rounded to a size the font has, as
        // FontSize rounds it: 9 was measured on Arial only, and MS Sans Serif, which has no 9, reads 8.25 (#7585).
        if (name.Equals("Size", StringComparison.OrdinalIgnoreCase)
            && value.Type == Vb6Value.ValueType.Integer && value.Value is int size
            && (size is 9 or 12 || size == 14 && font.FontFamilyName == "Arial"))
        {
            font = FontMembers.Snapped(FontMembers.With(font, size: size));
            askedSize = size;
            Publish();
            return true;
        }
        if (IsIntrinsicFont && IntrinsicAssignment(name.ToLowerInvariant(), value) is { } assigned)
        {
            font = assigned;
            // Every other part takes the size as it is (measured with Bold and Name, #9046).
            askedSize = name.Equals("Size", StringComparison.OrdinalIgnoreCase) ? InBoxValues.Double(value) : null;
            Publish();
            return true;
        }
        throw new NotImplementedException(standalone
            ? $"Assigning this value to StdFont.{name} is not implemented (#4926)"
            : $"Assigning this value to Font.{name} is not implemented (#7585)");
    }

    // #7585, a-controls-font-object.md, "Every member written": the control object shares the scalar rounding and
    // Boolean conversion. Its Null, extended Size, Weight and Charset follow the object's own measured rows.
    private VBFont? IntrinsicAssignment(string member, Vb6Value value)
    {
        if (member is not ("size" or "bold" or "italic" or "underline" or "strikethrough" or "weight" or "charset"))
            return null;
        var type = value.Type;
        if (value.IsNull || member is "size" or "bold" && (type.IsArray || type == Vb6Value.ValueType.Error
                || value.Value is VbObject { ClassDef.Kind: InterpreterModuleKind.Form }))
            throw new VBRunTimeException(VBStandardError.TypeMismatch);

        var common = type == Vb6Value.ValueType.EmptyVariant || type == Vb6Value.ValueType.Boolean
            || type == Vb6Value.ValueType.Integer || type == Vb6Value.ValueType.Long
            || type == Vb6Value.ValueType.Double || type == Vb6Value.ValueType.String;
        return member switch
        {
            "size" when common || type == Vb6Value.ValueType.Currency || type == Vb6Value.ValueType.Date => IntrinsicSize(value),
            "bold" when common => FontMembers.With(font, weight: FontMembers.Flag(value) ? VBFont.BoldWeight : VBFont.NormalWeight),
            "italic" when common => FontMembers.With(font, italic: FontMembers.Flag(value)),
            "underline" when common => FontMembers.With(font, underline: FontMembers.Flag(value)),
            "strikethrough" when common => FontMembers.With(font, strikethrough: FontMembers.Flag(value)),
            "weight" when common => IntrinsicWeight(value),
            "charset" when common => IntrinsicCharset(value),
            _ => null,
        };
    }

    private double? askedSize;

    /// <summary>The size a program gave the control's font last, where a font that comes in a few sizes has another.</summary>
    internal static double? AskedSize(Control control) => fonts.TryGetValue(control, out var reference) ? reference.askedSize : null;

    private VBFont? IntrinsicSize(Vb6Value value)
    {
        var numeric = value.Value is VbDate date ? new Vb6Value(date.Serial) : value;
        var size = (decimal)VbNumeric.CoerceOnStore(numeric, Vb6Value.ValueType.Currency, null).Value!;
        if (size <= 0)
            throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        if (size == 70000)
            throw new VBRunTimeException(VBStandardError.Overflow);
        if (size > (decimal)VbFontSizes.Largest && !(size == 3000 && font.FontFamilyName == "Arial"))
            return null;
        return FontMembers.Snapped(FontMembers.With(font, size: (double)size));
    }

    private VBFont? IntrinsicWeight(Vb6Value value)
    {
        if (font.FontFamilyName != "Arial" && !(font.FontFamilyName == "MS Sans Serif"
                && value.Type == Vb6Value.ValueType.Integer && value.Value is 400 or 700))
            return null;
        var weight = (int)VbNumeric.CoerceOnStore(value, Vb6Value.ValueType.Integer, null).Value!;
        if (weight is < 0 or > 1000)
            throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        return FontMembers.With(font, weight: weight > 550 ? VBFont.BoldWeight : VBFont.NormalWeight);
    }

    private VBFont? IntrinsicCharset(Vb6Value value)
    {
        if (font.FontFamilyName != "Arial" && !(font.FontFamilyName == "MS Sans Serif"
                && value.Type == Vb6Value.ValueType.Integer && value.Value is 161))
            return null;
        var charset = (int)VbNumeric.CoerceOnStore(value, Vb6Value.ValueType.Integer, null).Value!;
        if (charset is -1 or 256)
            throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        var family = charset switch
        {
            2 => "Wingdings",
            128 => "MS PGothic",
            0 or 1 or 161 or 204 or 238 or 255 => "Arial",
            _ => null,
        };
        return family is null ? null : new VBFont(family, font.Size, italic: font.Italic, charset: charset == 1 ? 0 : charset,
            underline: font.Underline, strikethrough: font.Strikethrough, weight: font.Weight);
    }

    private static NotImplementedException UnimplementedName() =>
        new("Assigning this value to Font.Name is not implemented (#6873)");

    private bool TrySetStandalone(string name, Vb6Value value)
    {
        // Exact standalone assignment rows: VB6 SP6 native/p-code, #4807. Do not infer other substitutions.
        var member = name.ToLowerInvariant();
        if (value.IsNull && (member is "name" or "size" or "bold" || IsFresh
            && member is "italic" or "underline" or "strikethrough" or "weight" or "charset"))
            throw new VBRunTimeException(VBStandardError.TypeMismatch);
        if (IsFresh && TrySetFreshStandalone(member, value))
            return true;
        switch (member)
        {
            case "name" when value.Type == Vb6Value.ValueType.String || value.Type == Vb6Value.ValueType.EmptyVariant || VbNumeric.IsDeclarableScalar(value.Type):
                Rename(VbDisplay.ToText(value));
                return true;
            case "size" when value.Type != Vb6Value.ValueType.Decimal
                && (value.Type == Vb6Value.ValueType.String || value.Type == Vb6Value.ValueType.EmptyVariant || VbNumeric.IsDeclarableScalar(value.Type)):
                Resize(value);
                return true;
            case "bold" when value.Type == Vb6Value.ValueType.Boolean
                || value.Type == Vb6Value.ValueType.Integer && value.Value is int bold && bold is -1 or 0 or 1
                || value.Type == Vb6Value.ValueType.String && value.Value is string flag && flag == "True":
                var enabled = VbNumeric.CoerceOnStore(value, Vb6Value.ValueType.Boolean, null).Value is true;
                font = FontMembers.With(font, weight: enabled ? VBFont.BoldWeight : VBFont.NormalWeight);
                // Bold sets Weight 700 or 400, and either makes MS Sans Serif read Arial: True, False, -1, 0 and 1 alike. A UserControl's own
                // Font keeps its name, and at 14 it reads 13.5 (measured, #7123).
                askedWeight = null;
                weighed = true;
                if (font.FontFamilyName == "MS Sans Serif" && !named)
                    font = new VBFont("Arial", font.Size, italic: font.Italic, charset: 0,
                        underline: font.Underline, strikethrough: font.Strikethrough, weight: font.Weight);
                return true;
            case "weight" when value.Type == Vb6Value.ValueType.Integer && value.Value is int weight
                && weight is -1 or 0 or 100 or 400 or 550 or 551 or 600 or 700 or 900 or 1000 or 32767:
                if (weight is -1 or 32767)
                    throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
                font = FontMembers.With(font, weight: weight > 550 ? VBFont.BoldWeight : VBFont.NormalWeight);
                // Exactly 400 or 700 makes MS Sans Serif read Arial; 0, 100, 550, 551, 600, 900 and 1000 keep it (measured).
                askedWeight = null;
                weighed |= weight is 400 or 700;
                if (weight is 400 or 700 && font.FontFamilyName == "MS Sans Serif" && !named)
                    font = new VBFont("Arial", font.Size, italic: font.Italic, charset: 0,
                        underline: font.Underline, strikethrough: font.Strikethrough, weight: font.Weight);
                return true;
            case "italic" or "underline" or "strikethrough" when value.Type == Vb6Value.ValueType.Boolean && value.Value is bool set:
                font = FontMembers.With(font,
                    italic: member == "italic" ? set : null,
                    underline: member == "underline" ? set : null,
                    strikethrough: member == "strikethrough" ? set : null);
                return true;
            case "charset" when value.Type == Vb6Value.ValueType.Integer && value.Value is int charset
                && charset is -1 or 0 or 1 or 2 or 128 or 255 or 256:
                if (charset is -1 or 256)
                    throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
                font = new VBFont(charset switch { 2 => "Wingdings", 128 => "MS PGothic", 255 => "Arial", _ => font.FontFamilyName },
                    font.Size, italic: font.Italic, charset: charset == 1 ? 0 : charset,
                    underline: font.Underline, strikethrough: font.Strikethrough, weight: font.Weight);
                return true;
        }
        return false;
    }

    // `Name =` of a StdFont, measured for 27 fonts as new, after a size and after Bold (#4926). It never raises an error for a font that isn't there: the
    // name is let go, and Windows chooses one for the height.
    private void Rename(string asked)
    {
        if (asked.Length > 31)
            throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        var size = wantedSize ??= font.Size;
        if (FontMembers.Family(asked) is not { } family)
        {
            if (named)
                (named, font) = (false, ByHeight(size));
            return;
        }
        named = true;
        font = Realized(new VBFont(family.Name, size, italic: font.Italic, charset: family.Charset, underline: font.Underline,
            strikethrough: font.Strikethrough, weight: askedWeight ?? font.Weight));
    }

    // `Size =` of a StdFont, a Currency in between (#4926).
    private void Resize(Vb6Value value)
    {
        // CoerceOnStore's Currency path does not read a Date's serial; Size measured that conversion too.
        var numeric = value.Value is VbDate date ? new Vb6Value(date.Serial) : value;
        var size = (decimal)VbNumeric.CoerceOnStore(numeric, Vb6Value.ValueType.Currency, null).Value!;
        if (size <= 0)
            throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        if (size >= 24576)
            throw new VBRunTimeException(VBStandardError.Overflow);
        wantedSize = (double)size;
        font = named || font.Charset != 0 || font.FontFamilyName is not ("MS Sans Serif" or "Small Fonts" or "Arial")
            ? Realized(FontMembers.With(font, size: (double)size, weight: askedWeight)) : ByHeight((double)size);
    }

    // The bitmap fonts' sizes, and the families that have one weight only. Terminal is bold at 6.
    private VBFont Realized(VBFont asked)
    {
        var real = FontMembers.Snapped(asked);
        int? own = real.FontFamilyName switch
        {
            "System" => 700,
            "Arial Black" => 900,
            "Marlett" => 500,
            "Terminal" when real.Size == 6 => 700,
            _ => null,
        };
        askedWeight = own is null ? null : asked.Weight;
        return own is null ? real : FontMembers.With(real, weight: own);
    }

    // A StdFont without a name has the font that Windows finds for its height, and Arial once its weight was set (measured for every height to 60 pixels, #4926).
    private VBFont ByHeight(double size)
    {
        var pixels = VBFontSizing.RoundToPixels(size);
        var family = weighed ? "Arial" : pixels switch
        {
            2 or 3 or 4 or 5 or 7 or 8 or 9 or 10 => "Small Fonts",
            11 or 13 or 16 or 18 or 20 or 23 or 24 or 30 or 32 or 40 => "MS Sans Serif",
            _ => "Arial",
        };
        return new VBFont(family, Math.Max(pixels, family == "Small Fonts" ? 3 : 2) * 0.75, italic: font.Italic, charset: 0, underline: font.Underline,
            strikethrough: font.Strikethrough, weight: askedWeight ?? font.Weight);
    }

    private bool IsFresh => font.FontFamilyName == "MS Sans Serif" && font.Size == 8.25
        && font.Weight == 400 && font.Charset == 0 && !font.Italic && !font.Underline && !font.Strikethrough;

    private bool TrySetFreshStandalone(string member, Vb6Value value)
    {
        // Fresh-font rows only: oracle PR #4943, a-free-standing-stdfonts-values-of-every-type.md.
        // Share conversions only across the member types measured there; never infer a font substitution.
        if (named && member is "bold" or "weight")
            return false;
        var type = value.Type;
        var common = type == Vb6Value.ValueType.EmptyVariant || type == Vb6Value.ValueType.Boolean
            || type == Vb6Value.ValueType.Integer || type == Vb6Value.ValueType.Long
            || type == Vb6Value.ValueType.Double || type == Vb6Value.ValueType.String;
        switch (member)
        {
            case "bold" or "italic" or "underline" or "strikethrough"
                when common || type == Vb6Value.ValueType.Single || type == Vb6Value.ValueType.Byte || type == Vb6Value.ValueType.Currency:
                var flag = VbNumeric.CoerceOnStore(value, Vb6Value.ValueType.Boolean, null).Value is true;
                weighed |= member == "bold";
                font = member == "bold"
                    ? new VBFont("Arial", 8.25, weight: flag ? 700 : 400)
                    : FontMembers.With(font, italic: member == "italic" ? flag : null,
                        underline: member == "underline" ? flag : null,
                        strikethrough: member == "strikethrough" ? flag : null);
                return true;
            case "weight" or "charset" when common || type == Vb6Value.ValueType.Byte || type == Vb6Value.ValueType.Currency:
                var integer = (int)VbNumeric.CoerceOnStore(value, Vb6Value.ValueType.Integer, null).Value!;
                if (integer < 0 || integer > (member == "weight" ? 1000 : 255))
                    throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
                if (member == "weight")
                {
                    weighed |= integer is 400 or 700;
                    font = new VBFont(integer is 400 or 700 ? "Arial" : "MS Sans Serif", 8.25,
                        weight: integer > 550 ? 700 : 400);
                    return true;
                }
                var family = integer switch
                {
                    0 or 1 => "MS Sans Serif",
                    2 => "Wingdings",
                    128 => "MS PGothic",
                    129 or 136 => "Ebrima",
                    130 => "Nirmala UI Semilight",
                    134 => "SimSun",
                    222 => "Leelawadee UI",
                    3 or 4 or 77 or 86 or 161 or 162 or 163 or 177 or 178 or 186 or 204 or 238 or 254 or 255 => "Arial",
                    _ => null,
                };
                if (family is null)
                    return false;
                font = new VBFont(family, 8.25, charset: integer == 1 ? 0 : integer,
                    weight: integer == 130 ? 350 : 400);
                return true;
        }
        return false;
    }

    public void Call(string method, List<Vb6Value> args) =>
        throw new NotImplementedException($"Font.{method} is not implemented (#7585)");
}
