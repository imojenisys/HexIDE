using System.Runtime.CompilerServices;
using Avalonia.Controls;
using HexIDE.Imaging;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.AvaloniaInterop;

internal static class ControlDragIcon
{
    private sealed class State
    {
        internal bool Saved;
        internal byte[]? SavedFile;
        internal PanelPicture? Picture;
    }

    private static readonly ConditionalWeakTable<Control, State> icons = new();
    private static readonly ConditionalWeakTable<Control, State> mouseIcons = new();

    internal static void MarkSaved(Control control) => icons.GetOrCreateValue(control).Saved = true;

    internal static void MarkSavedMouseIcon(Control control, byte[]? file)
    {
        var state = mouseIcons.GetOrCreateValue(control);
        state.Saved = true;
        state.SavedFile = file;
    }

    // #9348 section 1: the intrinsic controls whose untouched MouseIcon was read.
    internal static bool HasMeasuredEmptyMouseIcon(Control control) =>
        control is VBPictureBox or VBImage or VBCommandButton or VBOptionButton or VBCheckBox
            or VBLabel or VBTextBox or VBFrame or VBListBox or VBComboBox;

    // The five controls measured taking a MouseIcon, a-picture-assigned-without-set.md.
    private static bool HasMeasuredMouseIconConversion(Control control) =>
        control is VBPictureBox or VBImage or VBCommandButton or VBLabel or VBTextBox;

    private static bool IsAddOn(Control? control) => control is VBSSTab or VBMSFlexGrid or VBRichTextBox or VBMaskEdBox
        or VBDTPicker or VBMonthView or VBFlatScrollBar or VBSlider or VBProgressBar or VBTreeView or VBListView
        or VBToolbar or VBStatusBar or VBTabStrip;

    // #9379 adds the remaining intrinsic controls and the add-ons. The file lists derive from VBListBox and VBComboBox.
    internal static bool HasMeasuredMouseIcon(Control? control) =>
        control is not null && (HasMeasuredEmptyMouseIcon(control) || control is VBScrollBar || IsAddOn(control));

    internal static PanelPicture? ReadMouseIcon(Control control)
    {
        VBProps.RefuseIfRemoved(control);
        var state = mouseIcons.GetOrCreateValue(control);
        if (state.Picture is { } picture)
            return picture;
        if (state.Saved)
            return state.Picture = DecodeSavedMouseIcon(state.SavedFile,
                () => new NotImplementedException($"{VB6BuiltIns.ControlTypeName(control)}.MouseIcon is not implemented (#7123)"));
        // #9348, #7700, and the ProgressBar and MaskEdBox oracles measured an untouched picture here.
        return HasMeasuredEmptyMouseIcon(control) || control is VBFlatScrollBar or VBProgressBar or VBMaskEdBox
            ? state.Picture = new PanelPicture([]) : null;
    }

    internal static byte[]? SavedMouseIconPayload(ComponentInstance instance)
    {
        if (instance.GetPropertyOrDefault(VBProperties.MouseIconProperty) is { } modelled)
            return SavedMouseIconPayload(modelled);
        var raw = instance.UnknownRawProperties.FirstOrDefault(property => FormMembers.IsMouseIcon(property.Name));
        return raw.Records is { Count: 1 } records ? SavedMouseIconPayload(records.Values.Single()) : null;
    }

    internal static bool HasSavedMouseIconRecord(ComponentInstance.UnknownRawProperty property) =>
        FormMembers.IsMouseIcon(property.Name) && property.Records is { Count: 1 };

    // Add-ons can save a StdPicture CLSID before the picture stream, as #6571 measured on RichTextBox.
    internal static byte[]? SavedMouseIconPayload(byte[]? record) => record is not null && PanelPicture.IsPictureRecord(record)
        ? record[PanelPicture.PersistenceHeaderLength..] : FrxImageHelper.PicturePayload(record);

    internal static PanelPicture DecodeSavedMouseIcon(byte[]? file, Func<NotImplementedException> refused)
    {
        if (file is null || FrxImageHelper.DetectKind(file) is not (FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Cursor))
            throw refused();
        try
        {
            return PanelPicture.FromFile(file, loadPicture: true);
        }
        catch (Exception e) when (e is VBRunTimeException
            || e is NotImplementedException && e.Message != PanelPicture.UnimplementedCursorImage)
        {
            throw refused();
        }
    }

    internal static bool IsMeasuredMouseIconValue(Vb6Value value) =>
        value == Vb6Value.Nothing || value.Value is PanelPicture picture && !picture.IsDrawn
        && (picture.IsEmpty && picture.SavedTabDrawRefusal is null
            || FrxImageHelper.DetectKind(picture.FileBytes) is FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Bitmap);

    internal static bool IsBitmap(Vb6Value value) => value.Value is PanelPicture picture && !picture.IsDrawn
        && FrxImageHelper.DetectKind(picture.FileBytes) == FrxImageHelper.FrxBlobKind.Bitmap;

    // imagelist-loadpicture-and-picture-properties-wrong-values.md measures these Let refusals on the same controls.
    internal static bool IsMeasuredMouseIconLet(Vb6Value value) => IsMeasuredMouseIconValue(value)
        || value.Type == Vb6Value.ValueType.EmptyVariant || value.IsNull || value.Value is string || VbNumeric.IsCoreNumeric(value.Type);

    internal static bool TryLetMouseIcon(Control control, Vb6Value value)
    {
        VBProps.RefuseIfRemoved(control);
        if (control is VBMSFlexGrid)
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        if (!IsMeasuredMouseIconValue(value) && HasMeasuredMouseIconConversion(control))
            throw new VBRunTimeException(VBStandardError.ObjectRequired);
        return TrySetMouseIcon(control, value);
    }

    internal static bool TrySetMouseIcon(Control control, Vb6Value value)
    {
        VBProps.RefuseIfRemoved(control);
        if (!IsMeasuredMouseIconValue(value))
            return false;
        if (IsBitmap(value))
            throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        var picture = value.Value as PanelPicture;
        // #9379: the add-ons return another empty picture. MSFlexGrid returns a fresh Type -1 picture for Nothing.
        if (picture is null || picture.IsEmpty && IsAddOn(control))
            picture = control is VBMSFlexGrid && value == Vb6Value.Nothing ? PanelPicture.NewStdPicture() : new PanelPicture([]);
        // #9134 measured error 380 on these two controls for a New StdPicture that nothing has read yet.
        else if (picture.Touch() && control is VBPictureBox or VBCommandButton)
            throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        mouseIcons.GetOrCreateValue(control).Picture = picture;
        return true;
    }

    internal static void RefuseAbsentMouseMember(Vb6Value receiver, string member)
    {
        if (receiver.Value is not (VBUpDown or VBAnimation)
            || !(FormMembers.IsMouseIcon(member) || member.Equals("MousePointer", StringComparison.OrdinalIgnoreCase)))
            return;
        VBProps.RefuseIfRemoved((Control)receiver.Value);
        throw ExpressionExecutor.IsLateBoundMemberRead(receiver)
            ? new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod)
            : new VBCompileErrorException("Method or data member not found");
    }

    // #9379 measured 99 without an icon. These controls have no other MousePointer assignments bound yet.
    internal static bool HasCustomMousePointerOnly(Control control, string member) =>
        control is VBSSTab or VBRichTextBox or VBMaskEdBox or VBTreeView
        && member.Equals("MousePointer", StringComparison.OrdinalIgnoreCase);

    internal static bool IsCustomMousePointer(Vb6Value value) => value.Value is (short)99 or 99 or 99L;

    /// <summary>For a control array's new element, which has the first one's DragIcon and MouseIcon as they are now (measured on a MaskEdBox and a TreeView).</summary>
    internal static void CopyToElement(Control from, Control element)
    {
        foreach (var state in new[] { icons, mouseIcons })
            if (state.TryGetValue(from, out var set))
                state.AddOrUpdate(element, new State { Saved = set.Saved, SavedFile = set.SavedFile, Picture = set.Picture });
    }

    internal static PanelPicture Read(Control control)
    {
        var state = icons.GetOrCreateValue(control);
        if (state.Picture is { } picture)
            return picture;
        if (state.Saved)
            throw new NotImplementedException("Reading a saved DragIcon before Set is not implemented (#6531)");
        // An untouched control returns one empty picture, including Handle zero (oracle PR #6578, #9011).
        return state.Picture = new PanelPicture([]);
    }

    internal static bool TrySet(Control control, Vb6Value value)
    {
        VBProps.RefuseIfRemoved(control);
        // Nothing takes it away (measured).
        if (value.Type == Vb6Value.ValueType.Object && value.Value is null)
            value = new Vb6Value(new PanelPicture([]));
        if (value.Value is not PanelPicture picture)
            throw new NotImplementedException("This DragIcon assignment is not implemented (#6531)");
        return TrySetPicture(control, icons, picture);
    }

    internal static PanelPicture? Assigned(Control control, bool mouse) =>
        (mouse ? mouseIcons : icons).TryGetValue(control, out var state) ? state.Picture : null;

    internal static bool SetFromCallByName(Control control, bool mouse, Vb6Value value)
    {
        var picture = value == Vb6Value.Nothing ? new PanelPicture([]) : value.Value as PanelPicture;
        if (picture is null || !TrySetPicture(control, mouse ? mouseIcons : icons, picture))
            throw new NotImplementedException("This CallByName icon assignment is not implemented (#7723)");
        return true;
    }

    private static bool TrySetPicture(Control control, ConditionalWeakTable<Control, State> state, PanelPicture picture)
    {
        // LoadPicture normalises a supported cursor to icon bytes. A bitmap or JPEG raises 380 before replacing
        // the old object (oracle PR #6578). So does a New StdPicture that nothing has read (#9134).
        if (picture.Touch())
            throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        if (picture.FileBytes.Length != 0)
        {
            var kind = FrxImageHelper.DetectKind(picture.FileBytes);
            // Oracle PR #7009 measured the same refusal for a single-frame GIF without transparent pixels.
            if (picture.IsMetafile || kind is FrxImageHelper.FrxBlobKind.Bitmap or FrxImageHelper.FrxBlobKind.Jpeg
                || kind == FrxImageHelper.FrxBlobKind.Gif && picture.ControlPictureIdentityMeasured)
                throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
            if (kind != FrxImageHelper.FrxBlobKind.Icon)
                return false;
        }
        picture.RequireDrawable();
        state.GetOrCreateValue(control).Picture = picture;
        return true;
    }
}
