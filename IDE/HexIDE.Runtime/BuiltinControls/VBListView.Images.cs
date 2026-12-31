using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    internal readonly Dictionary<string, string> SavedImageLists = new();
    // Those the form's file names that aren't on the form. Only reading one is an error (measured, #9285).
    internal readonly HashSet<string> UnresolvedImageLists = new(StringComparer.OrdinalIgnoreCase);
    internal static bool IsImageListMember(string name) => name.Equals("Icons", StringComparison.OrdinalIgnoreCase)
        || name.Equals("SmallIcons", StringComparison.OrdinalIgnoreCase) || name.Equals("ColumnHeaderIcons", StringComparison.OrdinalIgnoreCase);
    private VBImageList? Images(string member) => properties[member].Value as VBImageList;
    internal bool UsesImages(VBImageList images) => new[] { "Icons", "SmallIcons", "ColumnHeaderIcons" }.Any(member => ReferenceEquals(Images(member), images));

    private Size? lastIconSize;
    private Size? lastSmallIconSize;

    private Size? IconSize => ImageSize("Icons") ?? lastIconSize;
    private Size? SmallIconSize => ImageSize("SmallIcons") ?? lastSmallIconSize;

    private Size? ImageSize(string member) => Images(member) is { Images.Count: > 0 } images
        ? new Size(images.ImageWidth, images.ImageHeight) : null;

    private void BindImages(string member, Vb6Value value)
    {
        if (!InBoxValues.IsObject(value))
            throw new VBRunTimeException(VBStandardError.ObjectRequired);
        if (value.Value is not null and not VBImageList)
        {
            SetImageList(member, null);
            throw ListViewItems.Error(35610);
        }
        var images = value.Value as VBImageList;
        if (images is { Images.Count: 0 })
        {
            ResetImageSelectors(member);
            ImageListChanged();
            throw ListViewItems.Error(35613);
        }
        if (ReferenceEquals(Images(member), images))
            return;
        ResetImageSelectors(member);
        SetImageList(member, images);
    }

    // Saved names are resolved after the columns are loaded. Their selectors survive, even with a saved empty list (#9271).
    internal void LoadImageList(string member, VBImageList images) => SetImageList(member, images);

    internal void ValidateSavedColumnImage(Vb6Value value)
    {
        if (Images("ColumnHeaderIcons") is not { Images.Count: 0 } && !UnresolvedImageLists.Contains("ColumnHeaderIcons"))
            ValidateImage("ColumnHeaderIcons", value);
    }

    private void SetImageList(string member, VBImageList? images)
    {
        var previous = Images(member);
        if (ImageSize(member) is { } size)
        {
            if (member.Equals("Icons", StringComparison.OrdinalIgnoreCase))
                lastIconSize = size;
            else if (member.Equals("SmallIcons", StringComparison.OrdinalIgnoreCase))
                lastSmallIconSize = size;
        }
        properties[member] = images is null ? Vb6Value.Nothing : new Vb6Value((Control)images);
        if (member.Equals("SmallIcons", StringComparison.OrdinalIgnoreCase))
            ResetCellWidth();
        UnresolvedImageLists.Remove(member);
        if (previous is not null && !UsesImages(previous))
            previous.BoundListViews.RemoveAll(reference => !reference.TryGetTarget(out var list) || list == this);
        if (images is not null && !images.BoundListViews.Any(reference => reference.TryGetTarget(out var list) && list == this))
            images.BoundListViews.Add(new WeakReference<VBListView>(this));
        ImageListChanged();
    }

    internal void ImageListChanged() => UpdateScrollExtent();

    private void ResetImageSelectors(string member)
    {
        var zero = new Vb6Value(0);
        switch (member.ToLowerInvariant())
        {
            case "icons":
                foreach (var item in Items.Entries) item.Icon = zero;
                break;
            case "smallicons":
                foreach (var item in Items.Entries) item.SmallIcon = zero;
                break;
            case "columnheadericons":
                foreach (var column in Columns.Entries) column.Icon = zero;
                break;
        }
    }

    private static bool IsNoImage(Vb6Value value) =>
        value.Type != Vb6Value.ValueType.String && InBoxValues.AsLong(value) == 0;

    internal Vb6Value ValidateImage(string member, Vb6Value value)
    {
        var column = member.Equals("ColumnHeaderIcons", StringComparison.OrdinalIgnoreCase);
        if (IsNoImage(value))
            return column ? new Vb6Value(0) : value;
        var images = Images(member) ?? throw ListViewItems.Error(35613);
        _ = images.Images.Item(value);
        return column && value.Type != Vb6Value.ValueType.String
            ? VbNumeric.CoerceOnStore(value, Vb6Value.ValueType.Integer, null) : value;
    }

    private ImageListImage? FindImage(string member, Vb6Value selector)
    {
        if (Images(member) is not { } images || IsNoImage(selector))
            return null;
        // A ReportIcon outlives a binding and may name a picture absent from the current list (#9271).
        try { return (ImageListImage)images.Images.Item(selector).Value!; }
        catch (VBRunTimeException) { return null; }
    }

    private void DrawImage(DrawingContext context, string member, ImageListImage? image, Rect bounds, bool selected = false, bool ghosted = false)
    {
        if (image is null)
            return;
        using var bitmap = ToolbarImage.Decode(image.Image, Images(member)!, VBProps.GetPictureLimit(this));
        if (bitmap is null) return;
        if (selected || ghosted)
        {
            using var buffer = bitmap.Lock();
            if (buffer.Format != PixelFormat.Bgra8888 && buffer.Format != PixelFormat.Rgba8888)
                throw new NotImplementedException("ListView image pixel format is not implemented (#1085)");
            var pixels = new byte[buffer.RowBytes * buffer.Size.Height];
            Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);
            var highlight = ((ISolidColorBrush)SelectionBrush()).Color;
            var red = buffer.Format == PixelFormat.Bgra8888 ? 2 : 0;
            for (var y = 0; y < buffer.Size.Height; y++)
            for (var x = 0; x < buffer.Size.Width; x++)
            {
                var offset = y * buffer.RowBytes + x * 4;
                if (ghosted && (x + y) % 2 == 0)
                    Array.Clear(pixels, offset, 4);
                else if (selected)
                {
                    pixels[offset + red] = (byte)((pixels[offset + red] + highlight.R * pixels[offset + 3] / 255) / 2);
                    pixels[offset + 1] = (byte)((pixels[offset + 1] + highlight.G * pixels[offset + 3] / 255) / 2);
                    pixels[offset + 2 - red] = (byte)((pixels[offset + 2 - red] + highlight.B * pixels[offset + 3] / 255) / 2);
                }
            }
            Marshal.Copy(pixels, 0, buffer.Address, pixels.Length);
        }
        context.DrawImage(bitmap, new Rect(0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height), bounds);
    }

    internal Rect GetItemIconBounds(int index)
    {
        foreach (var (item, cell, _) in ItemCells())
            if (ReferenceEquals(item, Items.Entries[index]))
                return ItemIconBounds(cell);
        return default;
    }

    private Rect ItemIconBounds(Rect cell)
    {
        var view = Number("View");
        if (view == 0)
            return new Rect(new Point(cell.X + 21, cell.Y + 2), IconSize ?? new Size(16, 16));
        var size = SmallIconSize;
        var left = view == 3 ? 2 : 0;
        return new Rect(new Point(cell.X + left + (Checkboxes ? 16 : 0), cell.Y), size ?? new Size(16, 16));
    }
}
