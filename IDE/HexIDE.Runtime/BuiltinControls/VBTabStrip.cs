using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

// The measured single top row; additional layouts remain separate work (#1089).
public sealed partial class VBTabStrip : Control, IHoldsTags
{
    IEnumerable<InBoxTag> IHoldsTags.Tags => Tabs.Tags;

    internal bool DesignerPreview { get; init; }
    internal bool HasSavedFont { get; init; }
    internal TabStripModel Model { get; } = new();
    internal TabStripTabs Tabs { get; }
    internal Dictionary<string, Vb6Value> Values { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Style"] = new(0L), ["TabWidthStyle"] = new(0L), ["Placement"] = new(0L), ["TabStyle"] = new(0L),
        ["MousePointer"] = new(0L), ["OLEDropMode"] = new(0L), ["TabFixedWidth"] = new(0), ["TabFixedHeight"] = new(0),
        ["TabMinWidth"] = new(566.9291f), ["MultiRow"] = new(false), ["HotTracking"] = new(false), ["MultiSelect"] = new(false),
        ["Separators"] = new(false), ["ShowTips"] = new(true),
    };
    private readonly LibraryControlKeyEvents keys;
    static VBTabStrip()
    {
        AttachedEvents.AttachFocusEvents<VBTabStrip>();
        AffectsRender<VBTabStrip>(AttachedProperties.FontProperty);
    }

    public VBTabStrip()
    {
        Tabs = new TabStripTabs(this);
        AttachedProperties.SetFont(this, VBFont.Default);
        Focusable = true;
        Model.Changed += InvalidateVisual;
        Model.Selected += tab => reveal = tab;
        keys = new LibraryControlKeyEvents(this, MoveFromKey);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        if (DrawingRefusal is { } reason)
        {
            // Let the designer's preview guard show the carried placeholder (#1089, #2405).
            if (DesignerPreview)
                throw TabStripMembers.Refused(reason);
            // Keep runtime failures on the form's event queue, never the render thread.
            if (!drawingRefused && this.FindLogicalAncestorOfType<IFormView>() is { } form)
            {
                drawingRefused = true;
                form.Context.ExecuteControlInput($"{VBProps.GetName(this)}_Drawing",
                    () => Task.FromException(TabStripMembers.Refused(reason)));
            }
            return;
        }
        drawingRefused = false;
        using (context.PushClip(new Rect(Bounds.Size)))
        {
            var style = (long)Values["Style"].Value!;
            var face = VBColor.FromSystemColor(VbSystemColor.Btnface).ToBrush();
            var light = VBColor.FromSystemColor(VbSystemColor.Btnhighlight).ToBrush();
            var shadow = VBColor.FromSystemColor(VbSystemColor.Btnshadow).ToBrush();
            context.FillRectangle(face, new Rect(Bounds.Size));
            var row = LayoutHeaders();
            var frameTop = 2 + row.Height;
            if (style == 0 && Bounds.Height > frameTop + 2 && Bounds.Width > 4)
                Edge(new Rect(2, frameTop, Bounds.Width - 4, Bounds.Height - frameTop - 2), false, true);
            using (context.PushClip(new Rect(0, 0, row.HeaderClip, Bounds.Height)))
            {
                for (var i = firstShown; i < row.Headers.Length; i++)
                {
                    var header = row.Headers[i];
                    var tab = Model.Tabs[i];
                    var rect = header.Bounds;
                    if (rect.Left >= row.HeaderClip)
                        break;
                    var selected = tab.Selected;
                    if (style == 0 && selected)
                        rect = rect.Inflate(new Thickness(1, 2, 1, 0));
                    if (style != 2 || selected)
                        Edge(rect, style != 0 && selected, style != 0);
                    if (style == 2 && (bool)Values["Separators"].Value! && i > 0)
                        context.DrawLine(new Pen(shadow), new Point(rect.Left - 5, rect.Top + 2),
                            new Point(rect.Left - 5, rect.Bottom - 2));
                    // Not disposed of here: what a DrawingGroup records is drawn later.
                    var text = CaptionText(tab.Caption, header.TextWidth);
                    var x = rect.Left + (rect.Width - header.TextWidth - header.PictureWidth) / 2;
                    if (header.Picture is { } picture && ImageList is { } list)
                    {
                        using var bitmap = DecodePicture(picture, list);
                        if (bitmap is not null)
                            context.DrawImage(bitmap, new Rect(0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height),
                                new Rect(x, rect.Top + (rect.Height - list.ImageHeight) / 2, list.ImageWidth, list.ImageHeight));
                        x += header.PictureWidth;
                    }
                    text.Draw(context, new Point(x + (header.TextWidth - text.Width) / 2, rect.Top + (rect.Height - text.Height) / 2));
                }
            }
            if (row.ScrollButtons is { } buttons)
            {
                Arrow(new Rect(buttons.X, buttons.Y, ScrollButtonSize, ScrollButtonSize), pointsRight: false, firstShown > 0);
                Arrow(new Rect(buttons.X + ScrollButtonSize, buttons.Y, ScrollButtonSize, ScrollButtonSize),
                    pointsRight: true, row.CanScrollRight);
            }

            void Arrow(Rect rect, bool pointsRight, bool enabled)
            {
                Edge(rect, pressed: false, bottom: true);
                var center = rect.Center;
                var direction = pointsRight ? 1 : -1;
                var pen = new Pen(enabled ? Brushes.Black : shadow);
                for (var i = 0; i < 4; i++)
                {
                    var x = center.X + direction * (i - 1);
                    context.DrawLine(pen, new Point(x, center.Y - (3 - i)), new Point(x, center.Y + (3 - i)));
                }
            }

            void Edge(Rect rect, bool pressed, bool bottom)
            {
                context.FillRectangle(face, rect);
                var upper = new Pen(pressed ? shadow : light);
                var lower = new Pen(pressed ? light : shadow);
                context.DrawLine(upper, rect.TopLeft, rect.TopRight);
                context.DrawLine(upper, rect.TopLeft, rect.BottomLeft);
                context.DrawLine(lower, rect.TopRight, rect.BottomRight);
                if (bottom)
                    context.DrawLine(lower, rect.BottomLeft, rect.BottomRight);
            }
        }
    }

    private bool drawingRefused;
    private string? DrawingRefusal => (long)Values["TabStyle"].Value! != 0 ? "TabStyle drawing"
        : (long)Values["Placement"].Value! != 0 || (bool)Values["MultiRow"].Value!
            || (long)Values["TabWidthStyle"].Value! != 0 || (int)Values["TabFixedWidth"].Value! != 0
            || (int)Values["TabFixedHeight"].Value! != 0 ? "drawing layout" : null;

    private const int ScrollButtonSize = 17;
    private int firstShown;
    private TabStripModel.Tab? reveal;

    private VBFont CaptionFont => AttachedProperties.GetFont(this) ?? VBFont.Default;

    // The letters stand closer where the drawn font has them wider than VB6's, as a button's do (LetterFit).
    private TextLayout CaptionText(string caption, double room)
    {
        var parsed = VBCaption.Parse(caption);
        var font = CaptionFont;
        var face = new Typeface(font.ToFontFamily(), font.ToFontStyle(), font.ToFontWeight());
        var size = font.ToFontSize();
        IReadOnlyList<ValueSpan<TextRunProperties>>? keys = parsed.AccessKey is { } key && !font.Underline
            ? [new(key, 1, new GenericTextRunProperties(face, size, font.Strikethrough
                ? [TextDecorations.Underline[0], TextDecorations.Strikethrough[0]] : TextDecorations.Underline, Brushes.Black))] : null;
        var text = Layout(0);
        if (LetterFit.Between(parsed.Shown, text.Width, room) is not 0 and var between)
        {
            text.Dispose();
            text = Layout(between);
        }
        return text;

        TextLayout Layout(double spacing) => new(parsed.Shown, face, size, Brushes.Black, textDecorations: FontDecorationDrawing.For(font),
            letterSpacing: spacing, textStyleOverrides: keys);
    }

    private static FormattedText FontText(string text, VBFont font) => new(text, CultureInfo.InvariantCulture,
        FlowDirection.LeftToRight, new Typeface(font.ToFontFamily(), font.ToFontStyle(), font.ToFontWeight()),
        font.ToFontSize(), Brushes.Black);

    // Form_Load and hidden controls have no Bounds yet. Round each saved edge, as the native window does (#9282).
    private Rect StripBounds()
    {
        var x = Canvas.GetLeft(this);
        var y = Canvas.GetTop(this);
        if (double.IsNaN(x)) x = 0;
        if (double.IsNaN(y)) y = 0;
        var left = WholePixel(x);
        var top = WholePixel(y);
        return new Rect(left, top, WholePixel(x + (double.IsNaN(Width) ? Bounds.Width : Width)) - left,
            WholePixel(y + (double.IsNaN(Height) ? Bounds.Height : Height)) - top);
    }

    private static double WholePixel(double pixel) => Math.Floor(pixel + 0.5);

    private double HeaderHeight(long style)
    {
        if (Model.Tabs.Count == 0)
            return 0;
        var font = CaptionFont;
        var line = FontLines.Of(font)?.Height
            ?? 13 + Math.Ceiling(Math.Max(0, FontText("Ag", font).Height - FontText("Ag", VBFont.Default).Height));
        var padding = style == 0 ? 5 : 8;
        return Math.Max(line + padding, ImageList is { } list ? (double)list.ImageHeight + padding - 2 : 0);
    }

    private readonly record struct Header(Rect Bounds, double TextWidth, ImageListPictureObject? Picture, double PictureWidth);
    private readonly record struct HeaderRow(Header[] Headers, double Height, double HeaderClip, Rect? ScrollButtons, bool CanScrollRight);

    // Drawing and hit testing share the row; dimensions beyond the oracle are not fidelity claims.
    private Rect HeaderBounds(int index) => LayoutHeaders().Headers[index].Bounds;

    private HeaderRow LayoutHeaders()
    {
        var style = (long)Values["Style"].Value!;
        // In every Style, but with MultiRow, whose layout isn't built (measured, #9282).
        const int start = 2;
        var top = style == 0 ? 2 : 0;
        var gap = style == 0 ? 0 : style == 1 ? 3 : 10;
        var height = HeaderHeight(style);
        var minimum = WholePixel((float)Values["TabMinWidth"].Value! / VBScaleModeExtensions.PixelToTwips);
        var width = StripBounds().Width;
        var tabs = Model.Tabs;
        var headers = new Header[tabs.Count];
        double left = start;
        for (var i = 0; i < tabs.Count; i++)
        {
            var text = Math.Ceiling(CaptionWidths.Of(CaptionFont, VBCaption.Parse(tabs[i].Caption).Shown));
            var picture = PictureFor(tabs[i].Image);
            var pictureWidth = picture is null ? 0 : ImageList!.ImageWidth + 6d;
            var tabWidth = Math.Max(minimum, text + 12 + pictureWidth);
            headers[i] = new Header(new Rect(left, top, tabWidth, height), text, picture, pictureWidth);
            left += tabWidth + gap;
        }

        var selected = reveal is { } tab && tabs.Contains(tab) ? tab.Index - 1 : -1;
        reveal = null;
        if (headers.Length == 0 || headers[^1].Bounds.Right <= width)
        {
            firstShown = 0;
            return new HeaderRow(headers, height, width, null, false);
        }

        var arrows = new Rect(width - 2 * ScrollButtonSize, style == 0 ? 1 : 4, 2 * ScrollButtonSize, ScrollButtonSize);
        var end = headers.Length - 1;
        firstShown = Math.Min(firstShown, end);
        if (selected >= 0)
        {
            firstShown = Math.Min(firstShown, selected);
            while (firstShown < selected && headers[selected].Bounds.Right - Offset() > arrows.Left)
                firstShown++;
        }

        double Offset() => headers[firstShown].Bounds.Left - start;
        var offset = new Vector(-Offset(), 0);
        for (var i = 0; i < headers.Length; i++)
            headers[i] = headers[i] with { Bounds = headers[i].Bounds.Translate(offset) };
        return new HeaderRow(headers, height, Math.Max(0, arrows.Left), arrows,
            firstShown < end && headers[end].Bounds.Right > arrows.Left);
    }

    internal Vb6Value ReadClient(string name)
    {
        RequireLayout(name);
        var bounds = StripBounds();
        var row = HeaderHeight((long)Values["Style"].Value!);
        return name.ToLowerInvariant() switch
        {
            "clientleft" => Place(VBProperties.LeftProperty, bounds.Left + 4),
            "clienttop" => Place(VBProperties.TopProperty, bounds.Top + row + 4),
            "clientwidth" => Place(VBProperties.WidthProperty, Math.Abs(bounds.Width - 8)),
            "clientheight" => Place(VBProperties.HeightProperty, Math.Abs(bounds.Height - row - 8)),
            _ => throw TabStripMembers.Refused(name),
        };
    }

    internal Vb6Value ReadTab(TabStripModel.Tab tab, string name)
    {
        var index = tab.Index - 1;
        RequireLayout("Tab." + name);
        var header = HeaderBounds(index);
        var bounds = StripBounds();
        return name.ToLowerInvariant() switch
        {
            "left" => Place(VBProperties.LeftProperty, bounds.Left + header.Left),
            "top" => Place(VBProperties.TopProperty, bounds.Top + header.Top),
            "width" => Place(VBProperties.WidthProperty, header.Width),
            "height" => Place(VBProperties.HeightProperty, header.Height),
            _ => throw TabStripMembers.Refused("Tab." + name),
        };
    }

    private void RequireLayout(string member)
    {
        if (DrawingRefusal is { } reason)
            throw TabStripMembers.Refused(member + " with " + reason);
    }

    // #9282: return a Single through whole hundredths of a millimetre without the extender's whole-twip rounding.
    private Vb6Value Place(PropertyClass property, double pixels) =>
        ControlPositions.ReadTwips(this, property, ToolbarItems.ReadRoundedHimetric(
            Math.Truncate((pixels * 2540 + 48) / 96)));   // -16 pixels are -422 (measured)

    // The place of the tab that was pressed, counted from 1. What MouseDown does to the tabs doesn't change it (measured, #9156).
    private int? pressedPlace;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Handled = true;
        pressedPlace = null;
        var point = e.GetCurrentPoint(this);
        var button = point.Properties.PointerUpdateKind switch
        {
            PointerUpdateKind.LeftButtonPressed => MouseButton.Left,
            PointerUpdateKind.RightButtonPressed => MouseButton.Right,
            PointerUpdateKind.MiddleButtonPressed => MouseButton.Middle,
            _ => MouseButton.None,
        };
        if (button == MouseButton.None || AttachedEvents.IsPressHeld(this))
            return;
        if (DrawingRefusal is not null)
        {
            if (this.FindLogicalAncestorOfType<IFormView>() is { } form)
                form.Context.ExecuteControlInput($"{VBProps.GetName(this)}_MouseInput",
                    () => Task.FromException(TabStripMembers.Refused("mouse header layout")));
            return;
        }
        var row = LayoutHeaders();
        if (row.ScrollButtons is { } buttons && buttons.Contains(point.Position))
        {
            if (point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
            {
                if (point.Position.X < buttons.X + ScrollButtonSize)
                    firstShown = Math.Max(0, firstShown - 1);
                else if (row.CanScrollRight)
                    firstShown++;
                InvalidateVisual();
            }
            return;
        }
        if (point.Position.X >= row.HeaderClip)
            return;
        for (var i = firstShown; i < row.Headers.Length; i++)
            if (row.Headers[i].Bounds.Contains(point.Position))
            {
                pressedPlace = i + 1;
                if (button != MouseButton.Right) Focus();
                e.Pointer.Capture(this);
                DispatchMouse(e, i + 1, true, e.ClickCount % 2 == 0, button);
                break;
            }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Handled = true;
        if (pressedPlace is { } place && !AttachedEvents.IsPressHeld(this))
            DispatchMouse(e, place, false, false, e.InitialPressMouseButton, AttachedEvents.ReleasedOver(this, e));
        pressedPlace = null;
        e.Pointer.Capture(null);
    }

    private void DispatchMouse(PointerEventArgs e, int place, bool press, bool second, MouseButton button, bool click = false)
    {
        if (this.FindLogicalAncestorOfType<IFormView>() is not { } form)
            return;
        var point = e.GetPosition(this);
        var shift = (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 1 : 0)
            | (e.KeyModifiers.HasFlag(KeyModifiers.Control) ? 2 : 0) | (e.KeyModifiers.HasFlag(KeyModifiers.Alt) ? 4 : 0);
        var control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var vbButton = button == MouseButton.Middle ? 4 : button == MouseButton.Right ? 2 : 1;
        CallArg[] args = [new(new Vb6Value(vbButton), null), new(new Vb6Value(shift), null),
            new(new Vb6Value(ControlPositions.MouseCoordinate(point.X, VBScaleMode.Twip, false)), null),
            new(new Vb6Value(ControlPositions.MouseCoordinate(point.Y, VBScaleMode.Twip, true)), null)];
        form.Context.ExecuteControlInput($"{VBProps.GetName(this)}_MouseInput",
            () => TabStripMembers.Mouse(this, place, form.Context, press, second, button == MouseButton.Left, control, args, click));
    }

    private TopLevel? keyRoot;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        keyRoot = TopLevel.GetTopLevel(this);
        keyRoot?.AddHandler(KeyDownEvent, OnMnemonic, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        keyRoot?.RemoveHandler(KeyDownEvent, OnMnemonic);
        keyRoot = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnMnemonic(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.Alt || !IsEffectivelyEnabled || !IsEffectivelyVisible)
            return;
        TabStripModel.Tab? match = null;
        foreach (var tab in Model.Tabs)
        {
            var caption = VBCaption.Parse(tab.Caption);
            if (caption.AccessKey != VBCaption.Parse(tab.Caption, VBCaption.KeyChoice.First).AccessKey
                || caption.AccessKey is not { } at || !string.Equals(caption.Shown[at].ToString(),
                    e.KeySymbol, StringComparison.OrdinalIgnoreCase))
                continue;
            // Duplicate mnemonics have not been measured for this control.
            if (match is not null)
                return;
            match = tab;
        }
        if (match is not null)
        {
            keys.Mnemonic(e.Key);
            AvaloniaInterop.FocusMoves.ByUser(this, () =>
            {
                Focus();
                // Behind the focus events, where a button's and an SSTab's access key has its Click first (measured, #7948).
                AvaloniaInterop.PressOrder.Raise(this, () => SelectFromKeyboard(() => Model.PlaceOf(match)));
            });
            e.Handled = true;
        }
    }

    private void MoveFromKey(Key key, KeyModifiers modifiers)
    {
        // From the tab that KeyDown leaves selected (measured, #9156).
        if (modifiers == KeyModifiers.None && Aim(key) != 0)
            SelectFromKeyboard(() => Aim(key), arrowKey: key is Key.Left or Key.Right);
    }

    /// <summary>The place of the tab a key selects from the one selected now, or 0 for none. End-point and no-selection navigation have not been measured.</summary>
    private int Aim(Key key)
    {
        if (Model.SelectedItem is not { } selected)
            return 0;
        var place = key switch
        {
            Key.Left => selected.Index - 1,
            Key.Right => selected.Index + 1,
            Key.Home => 1,
            Key.End => Model.Tabs.Count,
            _ => 0,
        };
        return place > Model.Tabs.Count || place == selected.Index ? 0 : place;
    }

    private void SelectFromKeyboard(Func<int> aim, bool arrowKey = false)
    {
        if (this.FindLogicalAncestorOfType<IFormView>() is { } form)
            form.Context.ExecuteControlInput($"{VBProps.GetName(this)}_KeyboardSelection",
                () => TabStripMembers.SelectFromKeyboard(this, aim(), form.Context, arrowKey));
    }
}
