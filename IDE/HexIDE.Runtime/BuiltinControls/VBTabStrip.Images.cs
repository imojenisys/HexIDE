using Avalonia.Media.Imaging;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBTabStrip
{
    internal VBImageList? ImageList { get; private set; }
    internal bool UnresolvedSavedImageList { get; set; }

    /// <param name="list">The list, or null for none.</param>
    /// <param name="saved">Whether a form's file says so, which may name an empty one (measured).</param>
    internal void BindImages(VBImageList? list, bool saved = false)
    {
        if (list is not null && list.Images.Count == 0 && !saved)
            throw ToolbarItems.Error(35613);   // and the one before stays (measured)

        var previous = ImageList;
        var reset = list is null || previous is not null && previous != list || UnresolvedSavedImageList;
        if (previous != list)
        {
            previous?.BoundTabStrips.RemoveAll(reference => !reference.TryGetTarget(out var strip) || strip == this);
            list?.BoundTabStrips.Add(new WeakReference<VBTabStrip>(this));
        }
        ImageList = list;
        UnresolvedSavedImageList = false;
        if (reset)
            foreach (var tab in Model.Tabs)
                tab.Image = new Vb6Value(0);
        InvalidateVisual();
    }

    // #9282: zero and Empty clear the image; a valid selector keeps its original Variant subtype.
    internal Vb6Value ValidateImage(Vb6Value value)
    {
        if (value.Type == Vb6Value.ValueType.EmptyVariant)
            return new Vb6Value(0);
        if (TryImageNumber(value, out var number) && number == 0)
            return value;
        var images = ImageList ?? throw ToolbarItems.Error(35613);
        _ = images.Images.Item(ImageSelector(value));
        return value;
    }

    private static Vb6Value ImageSelector(Vb6Value value)
    {
        if (value.Type == Vb6Value.ValueType.String)
            return value;
        if (value.IsNull || InBoxValues.IsObject(value))
            throw ToolbarItems.Error(35603);
        if (!TryImageNumber(value, out var number))
            throw TabStripMembers.Refused("Tab.Image conversion");
        var index = Math.Round(number);
        return index >= 1 && index <= int.MaxValue
            ? new Vb6Value((long)index) : throw ToolbarItems.Error(35600);
    }

    private static bool TryImageNumber(Vb6Value value, out double number)
    {
        number = 0;
        return value.Value is byte or int or long or float or double or decimal
            && Vb6Value.TryNumericToDouble(value, out number);
    }

    private ImageListPictureObject? PictureFor(Vb6Value selector)
    {
        if (ImageList is not { } list || TryImageNumber(selector, out var number) && number == 0)
            return null;
        try { return ((ImageListImage)list.Images.Item(ImageSelector(selector)).Value!).Image; }
        catch (VBRunTimeException) { return null; }
    }

    private Bitmap? DecodePicture(ImageListPictureObject picture, VBImageList list)
    {
        try { return ToolbarImage.Decode(picture, list, VBProps.GetPictureLimit(this)); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or NotImplementedException)
        {
            // A bad image record must not end a program on the render thread.
            return null;
        }
    }
}
