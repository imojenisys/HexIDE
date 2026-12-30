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
                return x < ReportColumnsWidth ? new Vb6Value(item) : Vb6Value.Nothing;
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
        if (Checkboxes && item.HasCheckbox && cell.ContainsExclusive(point) && CheckboxBounds(item, cell).ContainsExclusive(point))
            return true;
        var large = View == 0;
        if (!large && !cell.ContainsExclusive(point))
            return false;
        var label = ItemLabelBounds(item, cell);
        if (!large)
            return ItemTextSpan(cell, label, DrawnItemIcon(item, cell, large: false)).ContainsExclusive(point);
        // The large-picture target includes the margins measured in #9280, with a gap before the label.
        return label.ContainsExclusive(point) || ItemIconBounds(cell).Inflate(new Thickness(8, 2)).ContainsExclusive(point)
            && FindImage("Icons", item.Icon) is not null;
    }

    private Rect? DrawnItemIcon(ListViewItem item, Rect cell, bool large) =>
        FindImage(large ? "Icons" : "SmallIcons", large ? item.Icon : item.SmallIcon) is null
            ? null : ItemIconBounds(cell);

    private static Rect ItemTextSpan(Rect cell, Rect label, Rect? picture)
    {
        var left = Math.Min(picture?.Left ?? label.Left, cell.Right);
        var right = Math.Min(Math.Max(label.Right, picture?.Right ?? left), cell.Right);
        return new Rect(left, cell.Y, right - left, cell.Height);
    }

    private double ReportColumnsWidth => Columns.DisplayOrder.Sum(column => column.Width / 15d);

    private Rect ItemGeometry(ListViewItem item, Rect cell)
    {
        if (View == 2)
            return cell;
        var large = View == 0;
        var label = ItemLabelBounds(item, cell);
        var picture = DrawnItemIcon(item, cell, large);
        if (large)
            return picture is { } icon
                ? new Rect(icon.X, icon.Y, Math.Max(icon.Width, label.Width), label.Bottom - icon.Y) : label;
        var span = ItemTextSpan(cell, label, picture);
        return View == 3 && Flag("FullRowSelect") ? span.WithWidth(ReportColumnsWidth) : span;
    }

    private Rect? FindItemGeometry(ListViewItem item, Viewport viewport)
    {
        if (View == 3)
        {
            if (Columns.Entries.Count == 0)
                return null;
            var index = Items.Entries.IndexOf(item);
            return ItemGeometry(item, ReportItemCell(viewport, ReportMainLeft(viewport), index));
        }
        foreach (var (entry, cell, _) in ItemCells(viewport))
            if (ReferenceEquals(entry, item))
                return ItemGeometry(item, cell);
        return null;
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
