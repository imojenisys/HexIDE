using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

// Layout is deliberately qualitative: the oracle records row order and caption treatment, not pixel metrics.
internal sealed class SSTabStrip(VBSSTab owner) : Panel
{
    private readonly List<(int Tab, Border Header)> headers = [];
    private readonly Border page = new();
    private bool refreshPending;
    private readonly Avalonia.Controls.Shapes.Rectangle focus = new()
    {
        StrokeThickness = 1,
        StrokeDashArray = [1, 1],
    };

    private sealed class RefusedPicture(NotImplementedException refusal) : Control
    {
        private bool reported;

        public override void Render(DrawingContext context)
        {
            if (RuntimePaint.Form(this) is not { } form)
                throw refusal;
            if (reported)
                return;

            // Let the run handle the refusal after this render pass, when it can close its window safely.
            reported = true;
            Dispatcher.UIThread.Post(() => form.Context.ReportDrawingRefusal(refusal));
        }
    }

    internal int? TabAt(Point point)
    {
        foreach (var (tab, header) in headers)
            if (header.Bounds.Contains(point))
                return tab;
        return null;
    }

    /// <summary>The tab there now, where a change to the tabs hasn't been laid out yet.</summary>
    internal int? TabNowAt(Point point)
    {
        if (refreshPending)
            UpdateLayout();
        return TabAt(point);
    }

    internal void RefreshFocus()
    {
        focus.IsVisible = owner.IsFocused && owner.ShowFocusRect && headers.Any(h => h.Tab == owner.Tab);
    }

    internal void Refresh()
    {
        refreshPending = true;
        InvalidateMeasure();
    }

    private void RebuildHeaders()
    {
        Children.Clear();
        headers.Clear();
        var face = VBColor.FromSystemColor(VbSystemColor.Btnface).ToBrush();
        var shadow = VBColor.FromSystemColor(VbSystemColor.Btnshadow).ToBrush();
        page.Background = face;
        page.BorderBrush = shadow;
        page.BorderThickness = new Thickness(1, 1, 2, 2);
        Children.Add(page);
        for (var i = 0; i < owner.Tabs; i++)
        {
            if (!owner.TabVisible(i))
                continue;
            var active = owner.VbStyle == 0 && i == owner.Tab;
            var caption = new TextBlock
            {
                Text = owner.Caption(i).Replace("&&", "\0").Replace("&", "").Replace("\0", "&"),
                FontWeight = active ? FontWeight.Bold : FontWeight.Normal,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                TextWrapping = owner.WordWrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Foreground = owner.IsEffectivelyEnabled && owner.TabEnabled(i)
                    ? VBColor.Black.ToBrush() : VBColor.FromSystemColor(VbSystemColor.Graytext).ToBrush(),
            };
            if (AttachedProperties.GetFont(owner) is { } font && !font.IsPlainDefault())
            {
                caption.FontFamily = font.ToFontFamily();
                caption.FontSize = font.ToFontSize();
                caption.FontStyle = font.ToFontStyle();
                caption.FontWeight = active ? FontWeight.Bold : font.ToFontWeight();
                var captionFont = active && !font.Bold ? FontMembers.With(font, weight: VBFont.BoldWeight) : font;
                caption.TextDecorations = FontDecorationDrawing.For(font);
                var text = caption.Text ?? "";
                var drawn = new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(caption.FontFamily, caption.FontStyle, caption.FontWeight), caption.FontSize, Brushes.Black);
                caption.LetterSpacing = LetterFit.Between(text, drawn.Width, CaptionWidths.Of(captionFont, text));
            }
            Control content = caption;
            var picture = owner.TabPicture(i);
            var drawRefusal = picture.SavedTabDrawRefusal;
            if (drawRefusal is null && picture.IsEnhancedMetafile)
                drawRefusal = new NotImplementedException(PanelPicture.UnimplementedMetafileDrawing);
            if (drawRefusal is { } refusal)
                content = new Panel { Children = { caption, new RefusedPicture(refusal) } };
            else if (picture.Bitmap is { } bitmap)
            {
                var image = new Image { Source = bitmap, Width = bitmap.PixelSize.Width, Height = bitmap.PixelSize.Height,
                    Stretch = Stretch.Fill };
                if (owner.VbStyle == 0 && owner.TabOrientation == 0)
                {
                    // #7940 measured 18 middle rows at TabHeight 520. At other heights use the space inside
                    // the two header edges by inference. Clip the image alone to keep caption layout and fitting pictures.
                    var room = Math.Max(0, Math.Round(owner.TabHeight) - 2);
                    if (image.Height > room)
                        image.Clip = new RectangleGeometry(new Rect(0, (image.Height - room) / 2, image.Width, room));
                }
                content = new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Children = { image, caption },
                };
            }
            var header = new Border
            {
                Child = content,
                Background = face,
                BorderBrush = shadow,
                BorderThickness = i == owner.Tab ? new Thickness(1, 1, 1, 0) : new Thickness(1),
                CornerRadius = new CornerRadius(3, 3, 0, 0),
                ClipToBounds = true,
                IsEnabled = owner.TabEnabled(i),
            };
            headers.Add((i, header));
            Children.Add(header);
        }
        focus.Stroke = VBColor.Black.ToBrush();
        RefreshFocus();
        Children.Add(focus);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (refreshPending)
        {
            refreshPending = false;
            RebuildHeaders();
        }
        foreach (var child in Children)
            child.Measure(Size.Infinity);
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var rows = owner.Rows;
        var height = Math.Round(owner.TabHeight);
        var thickness = Math.Min(rows * height, owner.TabOrientation < 2 ? finalSize.Height : finalSize.Width);
        var pageRect = owner.TabOrientation switch
        {
            0 => new Rect(0, thickness, finalSize.Width, Math.Max(0, finalSize.Height - thickness)),
            1 => new Rect(0, 0, finalSize.Width, Math.Max(0, finalSize.Height - thickness)),
            2 => new Rect(thickness, 0, Math.Max(0, finalSize.Width - thickness), finalSize.Height),
            _ => new Rect(0, 0, Math.Max(0, finalSize.Width - thickness), finalSize.Height),
        };
        page.Arrange(pageRect);
        var active = headers.FindIndex(h => h.Tab == owner.Tab);
        var activeRow = active < 0 ? -1 : active / owner.TabsPerRow;
        var length = owner.TabOrientation < 2 ? finalSize.Width : finalSize.Height;
        for (var row = 0; row < rows; row++)
        {
            var front = row == activeRow;
            var depth = front ? 0 : row < activeRow ? row + 1 : row;
            var offset = depth * 2d;
            var along = offset;
            foreach (var (_, header) in headers.Skip(row * owner.TabsPerRow).Take(owner.TabsPerRow))
            {
                var width = owner.VbStyle == 0
                    ? length / owner.TabsPerRow
                    : header.DesiredSize.Width + 12;
                if (owner.TabMaxWidth > 0)
                    width = Math.Min(width, owner.TabMaxWidth);
                var across = (rows - 1 - depth) * height;
                var rect = owner.TabOrientation switch
                {
                    0 => new Rect(along, across, width, height),
                    1 => new Rect(along, finalSize.Height - across - height, width, height),
                    2 => new Rect(across, along, height, width),
                    _ => new Rect(finalSize.Width - across - height, along, height, width),
                };
                header.Measure(rect.Size);
                header.Arrange(rect);
                along += width;
            }
        }
        var activeHeader = headers.Find(h => h.Tab == owner.Tab).Header;
        if (activeHeader?.Child is { } caption)
        {
            var rect = caption.Bounds.Translate(activeHeader.Bounds.Position).Deflate(1);
            focus.Arrange(rect);
        }
        return finalSize;
    }
}
