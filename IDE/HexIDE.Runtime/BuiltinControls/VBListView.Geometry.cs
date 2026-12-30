using System.Linq;
using Avalonia;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    private double ReportMainLeft(Viewport viewport)
    {
        var x = viewport.ColumnLeft;
        foreach (var column in Columns.DisplayOrder)
        {
            if (ReferenceEquals(column, Columns.Entries[0]))
                break;
            x += ColumnPixelWidth(column);
        }
        return x;
    }

    private Rect ReportItemCell(Viewport viewport, double x, int index) =>
        new(x, viewport.Rows.Y + (index - viewport.FirstRow) * viewport.RowHeight,
            ColumnPixelWidth(Columns.Entries[0]), viewport.RowHeight);

    private Vector ItemGridOffset(Viewport viewport) => Number("View") == 2
        ? new Vector(viewport.Rows.X - viewport.Position.X * viewport.Grid.Size.Width, viewport.Rows.Y)
        : new Vector(viewport.Rows.X - viewport.Position.X, viewport.Rows.Y - viewport.Position.Y);

    // #9308 and the ListView scrolling oracle: geometry is relative to the client origin, even off screen.
    internal Vb6Value ReadItemGeometry(ListViewItem item, string name)
    {
        var viewport = GetViewport(ScrollSize);
        var index = Items.Entries.IndexOf(item);
        var view = Number("View");
        if (index < 0 || view == 3 && Columns.Entries.Count == 0)
            throw new NotImplementedException($"ListItem.{name} is not implemented (#1085)");
        var cell = view == 3 ? ReportItemCell(viewport, ReportMainLeft(viewport), index)
            : ItemGridCell(viewport.Grid, index).Translate(ItemGridOffset(viewport));

        var bounds = cell;
        if (view == 0)
        {
            var label = ItemLabelBounds(item, cell);
            bounds = FindImage("Icons", item.Icon) is null ? label : LargeItemBounds(label, ItemIconBounds(cell), cell.Top);
        }
        else if (view != 2)
        {
            bounds = ItemTextSpan(item, cell);
            if (view == 3 && Flag("FullRowSelect"))
                bounds = bounds.WithWidth(Columns.Entries.Sum(ColumnPixelWidth));
        }

        var (property, pixels) = name.ToLowerInvariant() switch
        {
            "left" => (VBProperties.LeftProperty, bounds.Left - viewport.Content.X),
            "top" => (VBProperties.TopProperty, bounds.Top - viewport.Content.Y),
            "width" => (VBProperties.WidthProperty, bounds.Width),
            _ => (VBProperties.HeightProperty, bounds.Height),
        };
        return ControlPositions.ReadTwips(this, property, ToolbarItems.ReadRoundedHimetric(
            Math.Truncate((pixels * 2540 + 48) / 96)));
    }

    // The scrolling oracle reads 53 for a 32-pixel picture and a one-line label ending at y=53,
    // even though Top is 2. Height counts from the cell's top.
    private static Rect LargeItemBounds(Rect label, Rect icon, double cellTop) =>
        new(icon.X, icon.Y, Math.Max(label.Width, icon.Width + 16), label.Bottom - cellTop);

    private Rect ItemTextSpan(ListViewItem item, Rect cell)
    {
        var label = ItemLabelBounds(item, cell);
        var picture = ItemIconBounds(cell);
        var left = SmallIconSize is null ? label.Left : Math.Min(label.Left, picture.Left);
        var right = Number("View") == 1 ? label.Right : Math.Min(label.Right, cell.Right);
        return new Rect(Math.Min(left, right), cell.Y, Math.Max(0, right - left), cell.Height);
    }

    private Vb6Value HitTest(Vb6Value xValue, Vb6Value yValue)
    {
        var x = ReadHitCoordinate(xValue, out var measuredX);
        if (x < 0)
            return Vb6Value.Nothing;
        var y = ReadHitCoordinate(yValue, out var measuredY);
        if (y < 0 || x == 100000 && y == 100000)
            return Vb6Value.Nothing;
        if (!measuredX || !measuredY)
            throw new NotImplementedException("ListView.HitTest argument conversion is unmeasured (#9280)");

        var viewport = GetViewport(ScrollSize);
        var point = viewport.Content.TopLeft + new Vector(x / VBScaleModeExtensions.PixelToTwips, y / VBScaleModeExtensions.PixelToTwips);
        if (!viewport.Content.ContainsExclusive(point))
            return Vb6Value.Nothing;
        if (Number("View") == 3)
        {
            if (Columns.Entries.Count == 0)
                return Vb6Value.Nothing;
            var row = (point.Y - viewport.Rows.Y) / viewport.RowHeight;
            var index = viewport.FirstRow + (int)Math.Floor(row);
            // The report header does not mask HitTest. At the start, the band above item 1 also finds it.
            if (viewport.FirstRow == 0 && row is > -1 and < 0)
            {
                index = 0;
                point += new Vector(0, viewport.RowHeight);
            }
            if (index < 0 || index >= Items.Entries.Count)
                return Vb6Value.Nothing;
            var item = Items.Entries[index];
            var cell = ReportItemCell(viewport, ReportMainLeft(viewport), index);
            var hit = Flag("FullRowSelect")
                ? point.X >= viewport.ColumnLeft && point.X < viewport.ColumnLeft + Columns.Entries.Sum(ColumnPixelWidth)
                : HitItem(item, cell, point);
            return hit ? new Vb6Value(item) : Vb6Value.Nothing;
        }

        foreach (var (item, cell, _) in ItemCells(viewport))
            if (HitItem(item, cell, point))
                return new Vb6Value(item);
        return Vb6Value.Nothing;
    }

    private static double ReadHitCoordinate(Vb6Value value, out bool measured)
    {
        measured = value.IsNull || VbNumeric.IsCoreNumeric(value.Type)
            || value.Type == Vb6Value.ValueType.Decimal || value.Type == Vb6Value.ValueType.String
            || value.Type == Vb6Value.ValueType.EmptyVariant;
        return measured ? InBoxValues.ArgumentDouble(value) : InBoxValues.Long(value);
    }

    private bool HitItem(ListViewItem item, Rect cell, Point point)
    {
        if (Checkboxes && item.HasCheckbox && CheckboxBounds(item, cell).ContainsExclusive(point))
            return true;
        if (Number("View") != 0)
            return ItemTextSpan(item, cell).ContainsExclusive(point);
        return ItemLabelBounds(item, cell).ContainsExclusive(point)
            || FindImage("Icons", item.Icon) is not null
            && ItemIconBounds(cell).Inflate(new Thickness(8, 2)).ContainsExclusive(point);
    }
}
