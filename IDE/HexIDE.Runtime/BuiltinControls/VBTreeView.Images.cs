using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

internal sealed partial class VBTreeView
{
    internal VBImageList? ImageList { get; private set; }
    internal string? SavedImageListName;
    internal bool UnresolvedSavedImageList;

    private VBImageList? PopulatedImages => ImageList is { Images.Count: > 0 } list ? list : null;
    private double RowHeight => Math.Max(((FontLines.Of(DrawingFont)?.Height ?? 13) + 3) & ~1, PopulatedImages is { } list
        ? (double)list.ImageHeight + (list.ImageHeight & 1) : 0);

    private void BindImages(Vb6Value value)
    {
        if (value.IsNull || value.Type == Vb6Value.ValueType.EmptyVariant)
            throw new VBRunTimeException(VBStandardError.ObjectRequired);
        if (!InBoxValues.IsObject(value))
            throw new NotImplementedException("This TreeView ImageList assignment conversion is unmeasured (#9285)");
        if (value.Value is not null && value.Value is not VBImageList)
            throw new VBRunTimeException(new VBStandardError(35610, "Invalid object"));
        var list = (VBImageList?)value.Value;
        if (list is not null && ReferenceEquals(ImageList, list)) return;
        if (list is { Images.Count: 0 }) throw TreeNodes.Error(35613);
        UnresolvedSavedImageList = false;
        WatchImages(list);
        Nodes.ResetImages();
        InvalidateImages();
    }

    /// <summary>The list a form's file names, which may be empty until the program fills it.</summary>
    internal void BindSavedImages(VBImageList list)
    {
        WatchImages(list);
        Nodes.ResetImages();
        InvalidateImages();
    }

    private void WatchImages(VBImageList? list)
    {
        ImageList?.Forget(this);
        ImageList = list;
        list?.Watch(this);
    }

    internal void InvalidateImages()
    {
        UpdateScroll();
        InvalidateArrange();
        InvalidateVisual();
    }

    // #9285: all coordinates are in the unscrolled client area.
    private readonly record struct RowLayout(double Start, double Step, Rect Box, Rect Picture, Rect Label)
    {
        internal double Branch => Start - Step / 2;
    }

    private RowLayout LayoutRow(int depth, int row)
    {
        var height = RowHeight;
        var y = row * height;
        var list = (style & 1) != 0 && PopulatedImages is { ImageWidth: > 0, ImageHeight: > 0 } images ? images : null;
        var pictureSpacing = list is null ? 0 : list.ImageWidth + 3.0;
        var step = Math.Max(Math.Max(15, Math.Round(indentation * 96 / 2540)), pictureSpacing);
        var start = (depth + (lineStyle == 1 && (style & 4) != 0 ? 1 : 0)) * step;
        var box = Nodes.Checkboxes ? new Rect(start, y, 12, height) : default;
        var pictureX = start + (Nodes.Checkboxes ? 16 : 0);
        var picture = list is null ? default
            : new Rect(pictureX, y + Math.Floor((height - list.ImageHeight) / 2), list.ImageWidth, list.ImageHeight);
        return new(start, step, box, picture, new Rect(pictureX + pictureSpacing, y, 0, height));
    }

    private void DrawNodeImage(DrawingContext context, TreeNode node, Rect bounds, Rect clip)
    {
        if (bounds.Width <= 0 || clip.Width <= 0 || clip.Height <= 0
            || !clip.Intersects(bounds) || ImageList is not { } list) return;
        var images = list.Images;
        var picture = (node.Selected ? images.FindImage(node.SelectedImage) : null)
            ?? (node.Expanded ? images.FindImage(node.ExpandedImage) : null)
            ?? images.FindImage(node.Image);
        if (picture is null) return;
        using var bitmap = DecodeNodeImage(picture, list);
        if (bitmap is not null)
            context.DrawImage(bitmap, new Rect(0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height), bounds);
    }

    private WriteableBitmap? DecodeNodeImage(ImageListPictureObject picture, VBImageList list)
    {
        try
        {
            return ToolbarImage.Decode(picture, list, VBProps.GetPictureLimit(this));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // An unreadable picture must not end the program on the render thread.
            return null;
        }
    }
}
