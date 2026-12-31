using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using HexIDE.Imaging;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;
using static HexIDE.Runtime.Components.InBox.ImageListComponentClass;

namespace HexIDE.Runtime.BuiltinControls;

// Measured: #1083 issuecomment-6427015606 and #4849 (Draw into per-run managed surfaces).
public sealed class VBImageList : Control, ICSharpAsyncProxy, ICSharpPropertyBag, IHoldsTags
{
    internal ImageListImages Images { get; }
    IEnumerable<InBoxTag> IHoldsTags.Tags => Images.Tags;
    internal DrawingHandles DrawingHandles { get; set; } = new();
    internal readonly List<WeakReference<VBToolbar>> BoundToolbars = [];
    internal readonly List<WeakReference<VBToolbar>> WaitingToolbars = [];
    internal readonly List<WeakReference<VBListView>> BoundListViews = [];
    internal readonly List<WeakReference<VBTabStrip>> BoundTabStrips = [];
    private readonly List<WeakReference<VBTreeView>> boundTrees = [];

    internal void Watch(VBTreeView tree)
    {
        Forget(tree);
        boundTrees.Add(new WeakReference<VBTreeView>(tree));
    }

    internal void Forget(VBTreeView tree) =>
        boundTrees.RemoveAll(reference => !reference.TryGetTarget(out var target) || ReferenceEquals(target, tree));

    internal void InvalidateTreeImages()
    {
        foreach (var reference in boundTrees)
            if (reference.TryGetTarget(out var tree)) tree.InvalidateImages();
    }

    internal void FirstPictureAdded()
    {
        var waiting = WaitingToolbars.ToArray();
        WaitingToolbars.Clear();
        foreach (var reference in waiting)
            if (reference.TryGetTarget(out var bar)) bar.FirstPictureAdded(this);
    }

    internal void RefuseBoundShrink()
    {
        RefuseBoundInsert();
        BoundToolbars.RemoveAll(reference => !reference.TryGetTarget(out _));
        if (BoundToolbars.Any(reference => reference.TryGetTarget(out var bar) && bar.ImageList == this)) throw Error(35617);
    }
    internal void RefuseBoundInsert()
    {
        BoundTabStrips.RemoveAll(reference => !reference.TryGetTarget(out _));
        if (BoundTabStrips.Count != 0) throw Error(35617);
        BoundListViews.RemoveAll(reference => !reference.TryGetTarget(out _));
        if (BoundListViews.Any(reference => reference.TryGetTarget(out var list) && list.UsesImages(this))) throw Error(35617);
    }

    internal void InvalidateListViews()
    {
        foreach (var reference in BoundListViews)
            if (reference.TryGetTarget(out var list)) list.ImageListChanged();
    }

    internal int ImageWidth;
    internal int ImageHeight;
    internal int maskColor;
    internal int backColor;
    internal bool useMaskColor;

    public VBImageList(ComponentInstance instance)
    {
        ImageWidth = instance.GetPropertyOrDefault(ImageWidthProperty);
        ImageHeight = instance.GetPropertyOrDefault(ImageHeightProperty);
        maskColor = instance.GetPropertyOrDefault(MaskColorProperty);
        backColor = instance.GetPropertyOrDefault(ImageBackColorProperty);
        useMaskColor = instance.GetPropertyOrDefault(UseMaskColorProperty);
        Images = new ImageListImages(this);
        if (instance.GetPropertyOrDefault(PicturesProperty) is null && instance.UnknownRawProperties.Any(p => p.Name == "Images"))
            throw new NotImplementedException("This ImageList Images group is unmeasured and not implemented (#7700)");
        foreach (var picture in instance.GetPropertyOrDefault(PicturesProperty) ?? [])
            Images.Load(picture);
        IsVisible = false;
    }

    internal static VBRunTimeException Error(int number) => new(new VBStandardError(number, number switch
    {
        35600 => "Index out of bounds", 35601 => "Element not found", 35602 => "Key is not unique in collection",
        35603 => "Invalid key", 35607 => "Required argument is missing",
        35605 => "This item's control has been deleted",
        35617 => "ImageList cannot be modified while another control is bound to it",
        35611 => "Property is read-only if image list contains images", 35700 => "Circular object referencing is not allowed",
        383 => "Property is read-only", _ => throw new ArgumentOutOfRangeException(nameof(number)),
    }));

    public bool TryGetProperty(string name, out Vb6Value value)
    {
        // #7309 includes the non-drawing ImageList in the Toolbar's containment rule.
        if (name.Equals("Container", StringComparison.OrdinalIgnoreCase)
            && Parent is Canvas host && VBEnabled.ContainerOrParent(host) is VBToolbar)
            return ContainerMembers.TryGet(this, name, out value);

        value = name.ToLowerInvariant() switch
        {
            "imagewidth" => new Vb6Value(ImageWidth), "imageheight" => new Vb6Value(ImageHeight),
            "maskcolor" => new Vb6Value((long)maskColor), "backcolor" => new Vb6Value((long)backColor),
            "usemaskcolor" => new Vb6Value(useMaskColor), "listimages" => new Vb6Value(Images),
            "left" or "top" => throw new VBRunTimeException(VBStandardError.PropertyGetCantBeExecutedAtRunTime),
            "index" => VBProps.GetIndex(this) is { } index ? new Vb6Value(index) : throw new VBRunTimeException(VBStandardError.ObjectNotAnArray),
            "himagelist" or "overlay" => throw new NotImplementedException("ImageList native handles and drawing are not implemented (#1081)"),
            "aboutbox" => throw InBoxComponentClass.AboutBoxRefusal("ImageList"),
            _ => default,
        };
        return name.ToLowerInvariant() is "imagewidth" or "imageheight" or "maskcolor" or "backcolor" or "usemaskcolor" or "listimages" or "index";
    }

    public bool TrySetProperty(string name, Vb6Value value)
    {
        switch (name.ToLowerInvariant())
        {
            case "imagewidth": ImageWidth = Dimension(value, ImageWidth); return true;
            case "imageheight": ImageHeight = Dimension(value, ImageHeight); return true;
            case "listimages": throw Error(383);
            case "himagelist": throw new NotImplementedException("ImageList.hImageList is not implemented (#1081)");
            case "left" or "top" or "index":
                throw new NotImplementedException("Setting this ImageList extender member is unmeasured (#7700)");
            case "maskcolor":
                maskColor = Long(value); InvalidateImages(); return true;
            case "backcolor":
                if (value.Type == Vb6Value.ValueType.String && value.Value is "&HFF&")
                    throw new VBRunTimeException(VBStandardError.TypeMismatch);
                backColor = (int)AvaloniaInteroperability.OleColor(value); return true;
            case "usemaskcolor":
                useMaskColor = InBoxValues.Boolean(value);
                InvalidateImages(); return true;
            case "name" or "tag" or "parent" or "object": return false;
            default: throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        }
    }

    private void InvalidateImages()
    {
        InvalidateListViews();
        foreach (var reference in BoundToolbars)
            if (reference.TryGetTarget(out var bar)) bar.InvalidateImages();
        InvalidateTabStrips();
        InvalidateTreeImages();
    }

    internal void InvalidateTabStrips()
    {
        foreach (var reference in BoundTabStrips)
            if (reference.TryGetTarget(out var strip)) strip.InvalidateVisual();
    }

    private int Dimension(Vb6Value value, int current)
    {
        var size = (int)InBoxValues.Integer(value);
        if (size < 0) throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        if (Images.Count > 0 && size != current) throw Error(35611);
        return size;
    }

    private static int Long(Vb6Value value) =>
        Convert.ToInt32(VbNumeric.CoerceOnStore(value, Vb6Value.ValueType.Long, null).Value);

    public void Call(string method, List<Vb6Value> args) => throw new InvalidOperationException("ImageList calls must be awaited");
    public Task<Vb6Value?> CallAsync(string method, List<Vb6Value> args)
    {
        if (TryGetProperty(method, out var value))
            return Task.FromResult<Vb6Value?>(args.Count == 0 ? value : method.Equals("ListImages", StringComparison.OrdinalIgnoreCase)
                ? Images.Item(args[0]) : throw new NotImplementedException("Indexed ImageList property is not implemented"));
        throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
    }
}

internal sealed class ImageListImages(VBImageList owner) : ICSharpAsyncProxy, ICSharpPropertyBag, INamedParameterSource
{
    private readonly List<ImageListImage> items = [];
    internal VBImageList Owner => owner;
    internal IEnumerable<InBoxTag> Tags => items.Select(i => i.OwnTag);
    internal int Count => items.Count;
    internal IEnumerable<Vb6Value> Values => items.Select(i => new Vb6Value(i));
    internal void Load(ImageListPicture picture) => items.Add(new ImageListImage(this, owner, new ImageListPictureObject(picture.Record), picture.Key, InBoxTag.Loaded(picture.Tag)));
    /// <summary>For a control array's new element (measured).</summary>
    internal void CopyTo(ImageListImages copy)
    {
        copy.items.Clear();
        foreach (var image in items)
            copy.items.Add(new ImageListImage(copy, copy.Owner, image.Image, image.Key, InBoxTag.Loaded(ArrayElementState.SavedTag(image.OwnTag.Value))));
    }
    internal int Index(ImageListImage image) => items.IndexOf(image) + 1;
    internal Vb6Value Item(Vb6Value index) => new(items[Position(index)]);

    private int Position(Vb6Value index) => InBoxValues.Position(index, items.Count, KeyPosition);

    private int KeyPosition(string key) => items.FindIndex(i => i.Key.Equals(key, StringComparison.Ordinal));

    internal ImageListPictureObject? FindImage(Vb6Value selector)
    {
        if (selector.Type == Vb6Value.ValueType.String)
        {
            var position = KeyPosition((string)selector.Value!);
            return position >= 0 ? items[position].Image : null;
        }
        return InBoxValues.AsLong(selector) is { } number && number >= 1 && number <= items.Count
            ? items[(int)number - 1].Image : null;
    }

    internal void SetKey(ImageListImage image, Vb6Value value)
    {
        var key = InBoxValues.Text(value);
        CheckKey(key, image);
        image.Key = key;
        owner.InvalidateTabStrips();
        owner.InvalidateTreeImages();
    }

    private void CheckKey(string key, ImageListImage? except = null) =>
        InBoxValues.CheckKey(key, items.Where(i => i != except).Select(i => i.Key));

    public void Call(string method, List<Vb6Value> args) => throw new InvalidOperationException("ListImages calls must be awaited");
    public Task<Vb6Value?> CallAsync(string method, List<Vb6Value> args)
    {
        Vb6Value Arg(int i) => i < args.Count ? args[i] : Vb6Value.Missing;
        Vb6Value? result = null;
        switch (method.ToLowerInvariant())
        {
            case "count": result = new Vb6Value(items.Count); break;
            case "item": result = Item(Arg(0)); break;
            case "clear":
                owner.RefuseBoundShrink();
                foreach (var held in Tags) held.Leave();
                items.Clear(); owner.ImageWidth = owner.ImageHeight = 0;
                owner.InvalidateTreeImages();
                break;
            case "remove":
                var position = Position(Arg(0));
                owner.RefuseBoundShrink();
                items[position].OwnTag.Leave();
                items.RemoveAt(position);
                owner.InvalidateTreeImages();
                break;
            case "add":
            {
                var key = InBoxValues.ArgumentKey(Arg(1));
                CheckKey(key);
                var at = InBoxValues.NewPosition(Arg(0), items.Count);
                if (at < items.Count)
                    owner.RefuseBoundInsert();
                var picture = Arg(2);
                if (picture.IsMissing) throw VBImageList.Error(35607);
                var image = ImageListPictureObject.From(picture);
                // The first picture gives the list its width and its height, each unless the program has set it (measured, #8962).
                if (items.Count == 0 && owner.ImageWidth == 0) owner.ImageWidth = image.PixelWidth;
                if (items.Count == 0 && owner.ImageHeight == 0) owner.ImageHeight = image.PixelHeight;
                var added = new ImageListImage(this, owner, image, key, new InBoxTag());
                items.Insert(at, added);
                owner.InvalidateListViews();
                owner.InvalidateTabStrips();
                owner.InvalidateTreeImages();
                if (items.Count == 1)
                    owner.FirstPictureAdded();
                result = new Vb6Value(added);
                break;
            }
            default: throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        }
        return Task.FromResult(result);
    }

    public bool TryGetProperty(string name, out Vb6Value value) { value = new Vb6Value(items.Count); return name.Equals("Count", StringComparison.OrdinalIgnoreCase); }
    public bool TrySetProperty(string name, Vb6Value value) => name.Equals("Count", StringComparison.OrdinalIgnoreCase) ? throw VBImageList.Error(383) : false;
    public bool TryGetParameters(string member, out IReadOnlyList<string> names, out int required)
    {
        names = member.ToLowerInvariant() switch { "add" => ["Index", "Key", "Picture"], "item" or "remove" => ["Index"], _ => [] };
        required = member.Equals("add", StringComparison.OrdinalIgnoreCase) ? 0 : names.Count;
        return true;
    }
}

internal sealed class ImageListImage(ImageListImages images, VBImageList owner, ImageListPictureObject picture, string key, InBoxTag tag)
    : ICSharpAsyncProxy, ICSharpPropertyBag, INamedParameterSource, ITagged
{
    internal string Key = key;
    internal InBoxTag OwnTag { get; } = tag;
    /// <summary>The picture as the controls draw it. A program reads <see cref="ImageListPictureObject.Picture"/>.</summary>
    internal ImageListPictureObject Image => picture;
    private PanelPicture? extractedIcon;
    InBoxTag ITagged.Tag => OwnTag;
    object? ITagged.TagOwner => owner;
    public bool TryGetProperty(string name, out Vb6Value value)
    {
        value = name.ToLowerInvariant() switch
        {
            "index" => new Vb6Value(images.Index(this)), "key" => new Vb6Value(Key), "tag" => OwnTag.Value,
            "picture" => new Vb6Value(extractedIcon ?? picture.Picture),
            "extracticon" => new Vb6Value(ExtractIcon()),
            _ => throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod),
        };
        return true;
    }
    public bool TrySetProperty(string name, Vb6Value value)
    {
        switch (name.ToLowerInvariant())
        {
            case "index" or "picture": throw VBImageList.Error(383);
            case "key": images.SetKey(this, value); return true;
            default: return false;
        }
    }

    public void Call(string method, List<Vb6Value> args) => throw new InvalidOperationException("ListImage calls must be awaited");
    public Task<Vb6Value?> CallAsync(string method, List<Vb6Value> args)
    {
        if (method.Equals("ExtractIcon", StringComparison.OrdinalIgnoreCase) && args.Count != 0)
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
        if (!method.Equals("Draw", StringComparison.OrdinalIgnoreCase))
        {
            TryGetProperty(method, out var value);
            return Task.FromResult<Vb6Value?>(value);
        }
        if (args.Count is < 1 or > 4 || args[0].IsMissing)
            throw new NotImplementedException("ListImage.Draw with this argument count is not implemented (#4915)");
        int Number(int index)
        {
            if (index >= args.Count || args[index].IsMissing) return 0;
            if (args[index].Type != Vb6Value.ValueType.Integer && args[index].Type != Vb6Value.ValueType.Long)
                throw new NotImplementedException("This ListImage.Draw argument conversion is unmeasured and not implemented (#4915)");
            return Convert.ToInt32(args[index].Value);
        }
        var handle = Number(0);
        var x = Number(1);
        var y = Number(2);
        var style = Number(3);
        if (style is < 0 or > 3)
            throw new NotImplementedException("ListImage.Draw with this Style is unmeasured and not implemented (#4915)");
        owner.DrawingHandles.Find(handle)?.DrawImage(picture, owner, x, y, style, owner.backColor);
        return Task.FromResult<Vb6Value?>(null);
    }

    private PanelPicture ExtractIcon()
    {
        if (images.Index(this) == 0) throw VBImageList.Error(35605);
        var (width, height) = (owner.ImageWidth, owner.ImageHeight);
        if (width > 256)
            throw new NotImplementedException("ExtractIcon of a picture larger than 256 pixels is not implemented (#9133)");
        if (width <= 0 || height <= 0)
            throw new NotImplementedException("ExtractIcon of an empty ImageList is not implemented (#9133)");
        if (PanelPicture.SkiaMissing) throw PanelPicture.PicturesUnavailable();

        using var bitmap = ToolbarImage.Decode(picture, owner, PictureLimits.Run)
            ?? throw new NotImplementedException("ExtractIcon of a picture this large is not implemented (#5461)");
        using var buffer = bitmap.Lock();
        if (buffer.Format != PixelFormat.Bgra8888 && buffer.Format != PixelFormat.Rgba8888)
            throw new NotImplementedException("ExtractIcon with this pixel format is not implemented (#9133)");

        // #9133: replace the program's Picture each time. The controls keep drawing the entry with the live mask.
        return extractedIcon = PanelPicture.FromIconPixels(new PixelSize(width, width), StretchedPixel);

        // The icon is as high as it's wide, with the whole picture in it from top to bottom, and the colours between two rows are mixed (measured, #9133).
        int StretchedPixel(int x, int y)
        {
            var at = Math.Clamp((y + 0.5) * height / width - 0.5, 0, height - 1);
            var above = (int)at;
            var part = at - above;
            var near = ReadPixel(x, part < 0.5 ? above : above + 1);
            if (part == 0)
                return near;
            var far = ReadPixel(x, part < 0.5 ? above + 1 : above);
            // Beside a transparent pixel nothing is mixed: its colour isn't one that anybody sees. That's reasoned, not measured.
            if ((uint)near >> 24 == 0 || (uint)far >> 24 == 0)
                return near;
            var weight = Math.Min(part, 1 - part);
            var mixed = 0;
            for (var shift = 0; shift < 32; shift += 8)
                mixed |= (int)Math.Round((near >> shift & 255) * (1 - weight) + (far >> shift & 255) * weight) << shift;
            return mixed;
        }

        int ReadPixel(int x, int y)
        {
            var sourceX = (int)((long)x * buffer.Size.Width / width);
            var sourceY = (int)((long)y * buffer.Size.Height / height);
            var offset = (long)sourceY * buffer.RowBytes + sourceX * 4L;
            var pixel = Marshal.ReadInt32(buffer.Address + (nint)offset);
            var red = buffer.Format == PixelFormat.Bgra8888 ? (pixel >> 16) & 255 : pixel & 255;
            var green = (pixel >> 8) & 255;
            var blue = buffer.Format == PixelFormat.Bgra8888 ? pixel & 255 : (pixel >> 16) & 255;
            // Decode clears the alpha byte of a mask-colour pixel even when the source was opaque.
            var alpha = (int)((uint)pixel >> 24);
            if (buffer.AlphaFormat == AlphaFormat.Premul && alpha is > 0 and < 255)
            {
                red = Math.Min(255, (red * 255 + alpha / 2) / alpha);
                green = Math.Min(255, (green * 255 + alpha / 2) / alpha);
                blue = Math.Min(255, (blue * 255 + alpha / 2) / alpha);
            }
            return alpha << 24 | red << 16 | green << 8 | blue;
        }
    }

    public bool TryGetParameters(string member, out IReadOnlyList<string> names, out int required)
    {
        names = member.Equals("Draw", StringComparison.OrdinalIgnoreCase) ? ["hDC", "x", "y", "Style"] : [];
        required = names.Count == 0 ? 0 : 1;
        return true;
    }
}

/// <summary>A picture in an ImageList: its file, and the size it gives the list.</summary>
internal sealed class ImageListPictureObject
{
    internal int PixelWidth { get; }
    internal int PixelHeight { get; }
    internal readonly byte[] Payload;
    /// <summary>An icon has a mask of its own, and the list's <c>MaskColor</c> is for the others (measured, #9336).</summary>
    internal bool IsIcon { get; }
    private PanelPicture? shown;

    /// <summary>What an entry's Picture gives a program: a picture like any other, and the same one each time (measured, #8962).</summary>
    internal PanelPicture Picture => shown ??= PanelPicture.OfSize(Payload, PixelWidth, PixelHeight);

    internal ImageListPictureObject(byte[] record) : this(ReadRecord(record)) { }

    /// <summary>The picture ListImages.Add is given, or VB6's error for what is none (measured, #8962 and #7700).</summary>
    internal static ImageListPictureObject From(Vb6Value value)
    {
        if (value.Value is PanelPicture picture)
        {
            picture.Touch();
            if (picture.FileBytes.Length == 0 || picture.IsMetafile) throw new VBRunTimeException(VBStandardError.InvalidPicture);
            picture.RequireDrawable();
            var image = FromIcon(picture) ?? FromBitmap(picture)
                ?? throw new NotImplementedException("This kind of picture in an ImageList is unmeasured (#7700)");
            // #9133 measured that Add keeps the supplied Picture's identity. A live Image still takes a snapshot.
            if (!picture.IsDrawn) image.shown = picture;
            return image;
        }
        // A form, a list and one of its entries are objects, but no picture. A number or a text is of the wrong type.
        throw new VBRunTimeException(InBoxValues.IsObject(value) ? VBStandardError.InvalidPicture : VBStandardError.TypeMismatch);
    }

    // The entry has a picture of its own. A PictureBox's Image goes on changing after this, and the entry doesn't (measured, #8962).
    private static ImageListPictureObject? FromBitmap(PanelPicture picture) =>
        FrxImageHelper.DetectKind(picture.FileBytes) is FrxImageHelper.FrxBlobKind.Bitmap or FrxImageHelper.FrxBlobKind.Gif or FrxImageHelper.FrxBlobKind.Jpeg
            ? new ImageListPictureObject(picture.FileBytes.AsSpan()) : null;

    // #7588, oracle PR #7682: ListImages.Add accepts a form's Icon. Of several images it takes the first 32 by 32, or the
    // first when there's none (measured 2026-12-22, a-forms-window-icon-no-icon-line.md). A resource's icon is unmeasured.
    // #9349 varied the directory colour counts and measured the same preference as LoadPicture.
    internal static ImageListPictureObject? FromIcon(PanelPicture picture)
    {
        var file = picture.FileBytes;
        return !picture.FromResource && file.Length >= 8 && FrxImageHelper.DetectKind(file) == FrxImageHelper.FrxBlobKind.Icon
            && PanelPicture.SelectedIcon(file) is { } icon
            ? new ImageListPictureObject(icon.AsSpan()) : null;
    }

    private static ReadOnlySpan<byte> ReadRecord(byte[] record)
    {
        if (record.Length < 28 || BitConverter.ToInt32(record, 0) != record.Length - 4
            || new Guid(record.AsSpan(4, 16)) != new Guid("0BE35204-8F91-11CE-9DE3-00AA004BB851")
            || BitConverter.ToInt32(record, 20) != 0x746c || BitConverter.ToInt32(record, 24) != record.Length - 28)
            throw new NotImplementedException("Unmeasured ImageList picture record (#7700)");
        return record.AsSpan(28);
    }

    private ImageListPictureObject(ReadOnlySpan<byte> file)
    {
        Payload = file.ToArray();
        if (file.Length >= 26 && file[0] == 'B' && file[1] == 'M')
        {
            PixelWidth = BitConverter.ToInt32(file[18..]); PixelHeight = Math.Abs(BitConverter.ToInt32(file[22..]));
        }
        else if (file.Length >= 8 && BitConverter.ToInt32(file) == 0x10000)
        {
            PixelWidth = file[6] == 0 ? 256 : file[6]; PixelHeight = file[7] == 0 ? 256 : file[7];
            IsIcon = true;
        }
        else if (FrxImageHelper.DetectKind(Payload) is FrxImageHelper.FrxBlobKind.Gif or FrxImageHelper.FrxBlobKind.Jpeg
                 && FrxImageHelper.DecodedSize(Payload) is { } size)
        {
            PixelWidth = size.Width; PixelHeight = size.Height;
        }
        else throw new NotImplementedException("Only BMP, GIF, JPEG and ICO pictures in an ImageList are implemented (#7700)");
    }
}
