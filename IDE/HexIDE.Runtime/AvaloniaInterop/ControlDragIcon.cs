using System.Runtime.CompilerServices;
using Avalonia.Controls;
using HexIDE.Imaging;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.AvaloniaInterop;

internal static class ControlDragIcon
{
    private sealed class State
    {
        internal bool Saved;
        internal PanelPicture? Picture;
    }

    private static readonly ConditionalWeakTable<Control, State> icons = new();
    private static readonly ConditionalWeakTable<Control, State> mouseIcons = new();

    internal static void MarkSaved(Control control) => icons.GetOrCreateValue(control).Saved = true;

    internal static void MarkSavedMouseIcon(Control control) => mouseIcons.GetOrCreateValue(control).Saved = true;

    // #9348 section 1: the intrinsic controls whose untouched MouseIcon was read.
    internal static bool HasMeasuredEmptyMouseIcon(Control control) =>
        control is VBPictureBox or VBImage or VBCommandButton or VBOptionButton or VBCheckBox
            or VBLabel or VBTextBox or VBFrame or VBListBox or VBComboBox;

    // The five controls measured taking a MouseIcon, a-picture-assigned-without-set.md.
    internal static bool HasMeasuredMouseIcon(Control? control) => control is VBPictureBox or VBImage or VBCommandButton or VBLabel or VBTextBox;

    internal static PanelPicture ReadEmptyMouseIcon(Control control)
    {
        var state = mouseIcons.GetOrCreateValue(control);
        if (state.Saved)
            throw new NotImplementedException($"{VB6BuiltIns.ControlTypeName(control)}.MouseIcon is not implemented (#7123)");
        return state.Picture ??= new PanelPicture([]);
    }

    internal static bool IsMeasuredMouseIconValue(Vb6Value value) =>
        value == Vb6Value.Nothing || value.Value is PanelPicture picture && !picture.IsDrawn
        && (picture.IsEmpty && picture.ControlPictureIdentityMeasured
            || FrxImageHelper.DetectKind(picture.FileBytes) is FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Bitmap);

    internal static bool IsBitmap(Vb6Value value) => value.Value is PanelPicture picture && !picture.IsDrawn
        && FrxImageHelper.DetectKind(picture.FileBytes) == FrxImageHelper.FrxBlobKind.Bitmap;

    // imagelist-loadpicture-and-picture-properties-wrong-values.md measures these Let refusals on the same controls.
    internal static bool IsMeasuredMouseIconLet(Vb6Value value) => IsMeasuredMouseIconValue(value)
        || value.Type == Vb6Value.ValueType.EmptyVariant || value.IsNull || value.Value is string || VbNumeric.IsCoreNumeric(value.Type);

    internal static bool TrySetMouseIcon(Control control, Vb6Value value)
    {
        VBProps.RefuseIfRemoved(control);
        if (!IsMeasuredMouseIconValue(value))
            return false;
        return TrySetPicture(control, mouseIcons, value.Value as PanelPicture ?? new PanelPicture([]));
    }

    /// <summary>For a control array's new element, which has the first one's DragIcon and MouseIcon as they are now (measured on a MaskEdBox and a TreeView).</summary>
    internal static void CopyToElement(Control from, Control element)
    {
        foreach (var state in new[] { icons, mouseIcons })
            if (state.TryGetValue(from, out var set))
                state.AddOrUpdate(element, new State { Saved = set.Saved, Picture = set.Picture });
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
