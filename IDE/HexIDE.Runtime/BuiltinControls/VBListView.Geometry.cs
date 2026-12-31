using System.Linq;
using Avalonia;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    // #9280: the program's hit area uses the drawn layout but can differ from pointer selection.
    private Vb6Value HitTest(Vb6Value xValue, Vb6Value yValue)
    {
        var xTwips = HitCoordinate(xValue, out var xMeasured);
        if (xTwips < 0)
            return Vb6Value.Nothing;
        var yTwips = HitCoordinate(yValue, out var yMeasured);
        if (yTwips < 0)
            return Vb6Value.Nothing;
        if (!xMeasured || !yMeasured)
            throw new NotImplementedException("ListView.HitTest argument conversion is unmeasured (#9280)");
        var x = xTwips / VBScaleModeExtensions.PixelToTwips;
        var y = yTwips / VBScaleModeExtensions.PixelToTwips;
        var viewport = GetViewport(ScrollSize);
        var origin = viewport.Content.TopLeft;
        var point = new Point(origin.X + x, origin.Y + y);
        if (!viewport.Content.ContainsExclusive(point))
            return Vb6Value.Nothing;

        if (View == 3)
        {
            if (Columns.Entries.Count == 0)
                return Vb6Value.Nothing;
            var row = (point.Y - viewport.Rows.Y) / viewport.RowHeight;
            var index = viewport.FirstRow + (int)Math.Floor(row);
            // Rows continue behind the header. Before the first scroll, the immediately preceding row's band also finds item 1.
            if (viewport.FirstRow == 0 && row is > -1 and < 0)
            {
                index = 0;
                point = new Point(point.X, point.Y + viewport.RowHeight);
            }
            if (index < 0 || index >= Items.Entries.Count)
                return Vb6Value.Nothing;
            var item = Items.Entries[index];
            if (Flag("FullRowSelect"))
                return x + viewport.Position.X < ReportColumnsWidth ? new Vb6Value(item) : Vb6Value.Nothing;
            var cell = ReportItemCell(viewport, ReportMainLeft(viewport), index);
            return HitsItem(item, cell, point) ? new Vb6Value(item) : Vb6Value.Nothing;
        }

        foreach (var (item, cell, _) in ItemCells(viewport))
            if (HitsItem(item, cell, point))
                return new Vb6Value(item);
        return Vb6Value.Nothing;
    }

    private static double HitCoordinate(Vb6Value value, out bool measured)
    {
        var type = value.Type;
        measured = value.IsNull || VbNumeric.IsCoreNumeric(type)
            || type == Vb6Value.ValueType.Decimal || type == Vb6Value.ValueType.String || type == Vb6Value.ValueType.EmptyVariant;
        // Unmeasured types retain their previous coercion errors and the negative-coordinate shortcut.
        return measured ? InBoxValues.ArgumentDouble(value) : InBoxValues.Long(value);
    }

    private bool HitsItem(ListViewItem item, Rect cell, Point point)
    {
        // At the box's place also where the item was there before Checkboxes and has none (measured, #9308).
        if (Checkboxes && (item.HasCheckbox || View != 0) && cell.ContainsExclusive(point) && CheckboxArea(item, cell).ContainsExclusive(point))
            return true;
        var label = ItemLabelBounds(item, cell);
        if (View != 0)
        {
            var span = ItemTextSpan(cell, label);
            // A small icon that has no room for its box ends 16 before its name does, where the list has pictures (measured, #9308).
            if (View == 1 && Checkboxes && !item.HasRoomForBox && SmallIconSize is not null)
                span = span.WithWidth(span.Width - 16);
            return span.ContainsExclusive(point);
        }
        // The large-picture target includes the margins measured in #9280, with a gap before the label.
        return label.ContainsExclusive(point)
            || new Rect(new Point(cell.X + 21, cell.Y + 2), IconSize ?? default).Inflate(new Thickness(8, 2)).ContainsExclusive(point);
    }

    // From the picture's place, also where an item has none in a list that has pictures. A small icon's label goes on over the next cells (measured, #9308).
    private Rect ItemTextSpan(Rect cell, Rect label)
    {
        var picture = SmallIconSize is null ? (Rect?)null : ItemIconBounds(cell);
        var end = View == 1 ? double.PositiveInfinity : cell.Right;
        var left = Math.Min(picture?.Left ?? label.Left, end);
        var right = Math.Min(Math.Max(label.Right, picture?.Right ?? left), end);
        return new Rect(left, cell.Y, right - left, cell.Height);
    }

    private double ReportColumnsWidth => Columns.DisplayOrder.Sum(ColumnPixelWidth);

    private Rect ItemGeometry(ListViewItem item, Rect cell)
    {
        var box = Checkboxes ? 16 : 0;
        if (View == 2)
            return new(cell.X + box, cell.Y, cell.Width - box, cell.Height);
        var large = View == 0;
        var label = ItemLabelBounds(item, cell);
        // 53 high for a picture of 32 with a label of one line that ends at 53, though Top is 2: the height counts from the cell's top (measured).
        if (large)
            return new(cell.X + 21, cell.Y + 2, Math.Max((IconSize?.Width ?? 0) + 16, label.Width), label.Bottom - cell.Y);
        var span = ItemTextSpan(cell, label);
        // Its Left is the cell's (measured, #9308).
        if (View == 1)
            return new(span.X - box, span.Y, span.Width + (item.HasRoomForBox ? 16 : 0), span.Height);
        return View == 3 && Flag("FullRowSelect") ? span.WithWidth(ReportColumnsWidth) : span;
    }

    private Rect? FindItemGeometry(ListViewItem item, Viewport viewport)
    {
        var index = Items.Entries.IndexOf(item);
        if (index < 0 || viewport.Rows.Width <= 0 || viewport.Rows.Height <= 0 || View == 3 && Columns.Entries.Count == 0)
            return null;
        return ItemGeometry(item, View == 3 ? ReportItemCell(viewport, ReportMainLeft(viewport), index) : IconItemCell(viewport, index));
    }

    internal Vb6Value ReadItemGeometry(ListViewItem item, string name)
    {
        var viewport = GetViewport(ScrollSize);
        if (FindItemGeometry(item, viewport) is not { } bounds)
            throw new NotImplementedException($"ListItem.{name} without an item layout is not implemented (#9280)");
        return name switch
        {
            "left" => ControlPositions.ReadHimetricPixels(this, VBProperties.LeftProperty, bounds.Left - viewport.Content.X),
            "top" => ControlPositions.ReadHimetricPixels(this, VBProperties.TopProperty, bounds.Top - viewport.Content.Y),
            "width" => ControlPositions.ReadHimetricPixels(this, VBProperties.WidthProperty, bounds.Width),
            _ => ControlPositions.ReadHimetricPixels(this, VBProperties.HeightProperty, bounds.Height),
        };
    }
}
