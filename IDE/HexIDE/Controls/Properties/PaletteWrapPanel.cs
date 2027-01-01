using System;
using Avalonia;
using Avalonia.Controls;

namespace HexIDE.Controls;

internal sealed class PaletteWrapPanel : WrapPanel
{
    public int Columns { get; set; } = 1;

    protected override Size MeasureOverride(Size availableSize)
    {
        var cellWidth = 0d;
        foreach (var child in Children)
        {
            child.Measure(Size.Infinity);
            cellWidth = Math.Max(cellWidth, child.DesiredSize.Width);
        }

        SetCurrentValue(ItemWidthProperty, cellWidth);
        return base.MeasureOverride(availableSize.WithWidth(WrapWidth));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        base.ArrangeOverride(finalSize.WithWidth(WrapWidth));
        return finalSize;
    }

    // WrapPanel still handles arrow-key navigation. Allow a fraction of a column at the wrap point for layout rounding.
    private double WrapWidth => ItemWidth * (Columns + 0.5);
}
