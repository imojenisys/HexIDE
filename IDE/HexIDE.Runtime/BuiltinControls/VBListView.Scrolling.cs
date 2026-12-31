using System.Linq;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    // Report view scrolls in whole rows (#9272, VB6 SP6 native and p-code).
    private const double BarSize = 17;
    private readonly ScrollBar verticalBar = new()
    {
        Orientation = Orientation.Vertical, SmallChange = 1, Focusable = false,
        MinWidth = 0, MinHeight = 0, UseLayoutRounding = false,
        AllowAutoHide = false, Visibility = ScrollBarVisibility.Visible, IsVisible = false,
    };
    private readonly ScrollBar horizontalBar = new()
    {
        Orientation = Orientation.Horizontal, SmallChange = 6, Focusable = false,
        MinWidth = 0, MinHeight = 0, UseLayoutRounding = false,
        AllowAutoHide = false, Visibility = ScrollBarVisibility.Visible, IsVisible = false,
    };
    private Vector scrollPosition;
    private bool arrangingBar;
    // A touchpad sends a notch in many small pieces.
    private Vector wheelRest;

    private bool HasReportHeader => Number("View") == 3 && !Flag("HideColumnHeaders") && Columns.Entries.Count > 0;

    // Width and Height are already available in Form_Load, before the first arrange, and while hidden.
    private Size ScrollSize => IsArrangeValid && IsEffectivelyVisible ? Bounds.Size
        : new(double.IsFinite(Width) ? Width : Bounds.Width, double.IsFinite(Height) ? Height : Bounds.Height);

    private readonly record struct ScrollAxis(double Maximum, double Page, double Step);
    private readonly record struct Viewport(Rect Content, Rect Rows, double RowHeight, int WholeRows,
        Vector Position, ScrollAxis Horizontal, ScrollAxis Vertical, double BarWidth, double BarHeight, ItemGrid Grid)
    {
        public int FirstRow => (int)Position.Y;
        public double ColumnLeft => Content.X - Position.X;
    }

    // A column's Single width has passed through HIMETRIC. Round back to pixels for layout and scrolling.
    private static double ColumnPixelWidth(ListViewColumn column) => Math.Round(column.Width / 15d);

    private Viewport GetViewport(Size size)
    {
        var inset = VBProps.GetClientInset(this);
        var width = Math.Max(0, size.Width - 2 * inset);
        var height = Math.Max(0, size.Height - 2 * inset);
        var header = HasReportHeader ? Math.Min(height, HeaderHeight) : 0;
        var rowHeight = RowHeight;
        var count = Items.Entries.Count;
        var view = Number("View");
        double right = 0;
        double bottom = 0;
        ScrollAxis horizontal = default;
        ScrollAxis vertical = default;
        ItemGrid grid = default;
        if (view == 3)
        {
            var extent = Columns.Entries.Sum(ColumnPixelWidth);
            // Either Report bar can take away just enough room to require the other.
            for (var pass = 0; pass < 2; pass++)
            {
                if (count > (int)(Math.Max(0, height - header - bottom) / rowHeight) && height > 0)
                    right = Math.Min(BarSize, width);
                if (extent > width - right + 2 && width > 0)
                    bottom = Math.Min(BarSize, height);
            }

            if (bottom > 0)
                horizontal = new(Math.Max(0, extent - (width - right)), width - right, 6);
            var rows = (int)(Math.Max(0, height - header - bottom) / rowHeight);
            vertical = new(Math.Max(0, count - rows), rows, 1);
        }
        else
        {
            if (view == 2)
            {
                var cell = ItemCellSize(view, rowHeight);
                // A column leaves room for the bar at the bottom also while there's none (measured, #9308).
                grid = GetItemGrid(view, cell, width, Math.Max(0, height - BarSize));
                var columns = (int)Math.Ceiling((double)count / grid.Down);
                if (columns > grid.Across && width > 0)
                    bottom = Math.Min(BarSize, height);
                horizontal = new(Math.Max(0, columns - grid.Across), grid.Across, 1);
            }
            else
            {
                // Small icons in a line are counted beside the bar at the right, icons as if there were none. Where it hides a part of
                // the last one, there's a bar at the bottom too (measured, #9272).
                // #9308 measures which bar matters: the one already there at insertion, in either icon view.
                grid = IconGrid(view, width, height);
                var extent = IconExtent;
                for (var pass = 0; pass < 2; pass++)
                {
                    if (extent.Height > height - bottom && height > 0)
                        right = Math.Min(BarSize, width);
                    if (extent.Width > width - right && width > 0)
                        bottom = Math.Min(BarSize, height);
                }
                vertical = new(Math.Max(0, extent.Height - (height - bottom)), height - bottom + 2, 21);
                horizontal = new(Math.Max(0, extent.Width - (width - right)), width - right + 2, 21);
            }
        }

        var content = new Rect(inset, inset, width - right, height - bottom);
        header = Math.Min(header, content.Height);
        var rowArea = new Rect(inset, inset + header, content.Width, content.Height - header);
        return new(content, rowArea, rowHeight, (int)(rowArea.Height / rowHeight),
            ClampPosition(scrollPosition, horizontal, vertical), horizontal, vertical, right, bottom, grid);
    }

    private static Vector ClampPosition(Vector position, ScrollAxis horizontal, ScrollAxis vertical) =>
        new(Math.Clamp(position.X, 0, horizontal.Maximum), Math.Clamp(position.Y, 0, vertical.Maximum));

    private void InitializeScrollBar()
    {
        VisualChildren.Add(verticalBar);
        LogicalChildren.Add(verticalBar);
        VisualChildren.Add(horizontalBar);
        LogicalChildren.Add(horizontalBar);
        verticalBar.ValueChanged += (_, e) =>
        {
            if (!arrangingBar)
                ScrollTo(new(scrollPosition.X, Math.Round(e.NewValue, MidpointRounding.AwayFromZero)), GetViewport(ScrollSize));
        };
        horizontalBar.ValueChanged += (_, e) =>
        {
            if (!arrangingBar)
                ScrollTo(new(Math.Round(e.NewValue, MidpointRounding.AwayFromZero), scrollPosition.Y), GetViewport(ScrollSize));
        };
        // A notch over the bar and one over the rows use the same step.
        AddHandler(PointerWheelChangedEvent, OnScrollWheel, RoutingStrategies.Tunnel);
    }

    private bool IsScrollBarInput(RoutedEventArgs e) =>
        e.Source is Visual source && (source == verticalBar || verticalBar.IsVisualAncestorOf(source)
            || source == horizontalBar || horizontalBar.IsVisualAncestorOf(source));

    internal void UpdateScrollAfterInsertion(int index)
    {
        var item = Items.Entries[index];
        if (widestLabel is { } known && widestFont == DrawingFont)
            widestLabel = Math.Max(known, TextWidth(item.Caption));
        var view = Number("View");
        if (view == 2)
            listWidthNeedsPaint |= SmallIconSize is not null || paintedListItems;
        if (index == 0 && view != 3)
            ResetScrollPosition();
        else
            SettleScroll();
    }

    internal void ItemLabelChanged()
    {
        widestLabel = null;
        ForgetReach();
        if (Number("View") != 3)
            UpdateScrollExtent();
    }

    internal void UpdateScrollExtent()
    {
        widestLabel = null;
        ForgetReach();
        SettleScroll();
    }

    private void SettleScroll()
    {
        // Where places are still to come, the layout that follows brings the position back to where it can be.
        if (scrollPosition != default && !AwaitsPlaces)
        {
            var viewport = GetViewport(ScrollSize);
            ScrollTo(viewport.Position, viewport);
        }
        InvalidateArrange();
        InvalidateVisual();
    }

    internal void ResetScrollPosition()
    {
        scrollPosition = default;
        wheelRest = default;
        UpdateScrollExtent();
    }

    private void ArrangeScrollBars(Viewport viewport)
    {
        if (scrollPosition != viewport.Position)
        {
            scrollPosition = viewport.Position;
            InvalidateVisual();
        }
        arrangingBar = true;
        try
        {
            var content = viewport.Content;
            ArrangeScrollBar(verticalBar, viewport.Vertical, scrollPosition.Y,
                new Rect(content.TopRight, new Size(viewport.BarWidth, content.Height)));
            ArrangeScrollBar(horizontalBar, viewport.Horizontal, scrollPosition.X,
                new Rect(content.BottomLeft, new Size(content.Width, viewport.BarHeight)));
        }
        finally { arrangingBar = false; }
    }

    private static void ArrangeScrollBar(ScrollBar bar, ScrollAxis axis, double position, Rect bounds)
    {
        bar.IsVisible = bounds.Width > 0 && bounds.Height > 0;
        bar.Maximum = axis.Maximum;
        bar.ViewportSize = axis.Page;
        bar.LargeChange = axis.Page;
        bar.SmallChange = axis.Step;
        bar.Value = position;
        if (bar.IsVisible)
        {
            bar.Width = bounds.Width;
            bar.Height = bounds.Height;
            bar.Measure(bounds.Size);
            bar.Arrange(bounds);
        }
    }

    private void ScrollTo(Vector position, Viewport viewport)
    {
        var next = ClampPosition(position, viewport.Horizontal, viewport.Vertical);
        arrangingBar = true;
        try
        {
            if (next.X <= horizontalBar.Maximum)
                horizontalBar.Value = next.X;
            if (next.Y <= verticalBar.Maximum)
                verticalBar.Value = next.Y;
        }
        finally { arrangingBar = false; }

        if (next == scrollPosition)
            return;
        scrollPosition = next;
        InvalidateVisual();
        // Only an open editor needs layout after scrolling. Defer it past the scrollbar's input update.
        if (labelEditor is not null)
            Dispatcher.UIThread.Post(InvalidateArrange, DispatcherPriority.Render);
    }

    private void OnScrollWheel(object? sender, PointerWheelEventArgs e)
    {
        var viewport = GetViewport(ScrollSize);
        var sideways = viewport.Horizontal.Maximum > 0 && viewport.Vertical.Maximum == 0;
        var axis = sideways ? viewport.Horizontal : viewport.Vertical;
        if (axis.Maximum == 0 || e.Delta.Y == 0)
            return;
        var view = Number("View");
        var step = view is 0 or 1 ? 63
            : view == 3 && sideways ? 18 // #9272 chose a step for the unmeasured bottom-bar-only wheel.
            : Math.Clamp(axis.Page - 1, 1, 3);
        var rest = (sideways ? wheelRest.X : wheelRest.Y) + e.Delta.Y;
        var notches = (int)Math.Round(rest, 6);
        rest -= notches;
        wheelRest = sideways ? new(rest, wheelRest.Y) : new(wheelRest.X, rest);
        ScrollTo(viewport.Position - (sideways ? new Vector(notches * step, 0) : new Vector(0, notches * step)), viewport);
        e.Handled = true;
    }

    internal void EnsureItemVisible(ListViewItem item)
    {
        var index = Items.Entries.IndexOf(item);
        if (index < 0)
            return;
        var viewport = GetViewport(ScrollSize);
        var position = viewport.Position;
        switch (Number("View"))
        {
            case 3:
                position = new(position.X, EnsureWholeCell(index, viewport.FirstRow, viewport.WholeRows));
                break;
            case 2:
                position = new(EnsureWholeCell(index / viewport.Grid.Down, (int)position.X, viewport.Grid.Across), position.Y);
                break;
            default:
                var cell = ItemGridCell(viewport.Grid, index);
                var label = ItemLabelBounds(item, cell);
                var (bottom, right) = (label.Bottom, Number("View") == 1 ? label.Right : cell.Right);
                var y = cell.Y < position.Y ? cell.Y : Math.Max(position.Y, bottom - viewport.Rows.Height);
                var x = cell.X < position.X ? cell.X : Math.Min(cell.X, Math.Max(position.X, right - viewport.Rows.Width));
                position = new(x, y);
                break;
        }
        ScrollTo(position, viewport);
    }

    private static int EnsureWholeCell(int index, int first, int capacity) =>
        Math.Clamp(first, Math.Max(0, index - Math.Max(1, capacity) + 1), index);

    private int ReportPageTarget(int selected, bool down)
    {
        var viewport = GetViewport(ScrollSize);
        var first = viewport.FirstRow;
        var edge = down ? first + Math.Max(0, viewport.WholeRows - 1) : first;
        var step = Math.Max(1, viewport.WholeRows - 1);
        return Math.Clamp(selected == edge ? edge + (down ? step : -step) : edge, 0, Items.Entries.Count - 1);
    }

    private int ListPageTarget(int selected, bool forward, ItemGrid grid)
    {
        var last = Items.Entries.Count - 1;
        var column = Math.Clamp(selected / grid.Down + (forward ? grid.Across : -grid.Across), 0, last / grid.Down);
        return Math.Min(last, column * grid.Down + selected % grid.Down);
    }

    private int IconKeyTarget(int selected, Key key, ItemGrid grid, double height)
    {
        var last = Items.Entries.Count - 1;
        if (key is not (Key.PageUp or Key.PageDown))
        {
            // The nearest one that's at least as far in the arrow's direction as it's to the side, or none (measured in 32 shapes, #9272).
            var from = ItemGridCell(grid, selected).Position;
            var (nearest, target) = (double.MaxValue, -1);
            for (var i = 0; i <= last; i++)
            {
                Vector way = ItemGridCell(grid, i).Position - from;
                var (ahead, aside) = key switch { Key.Left => (-way.X, way.Y), Key.Right => (way.X, way.Y), Key.Up => (-way.Y, way.X), _ => (way.Y, way.X) };
                if (ahead > 0 && Math.Abs(aside) <= ahead && way.SquaredLength < nearest)
                    (nearest, target) = (way.SquaredLength, i);
            }
            return target;
        }
        var at = iconPlaces[Items.Entries[selected]].At;
        var step = Math.Max(1, (int)(height / grid.Size.Height)) * grid.Size.Height;
        var goal = new Point(at.X, at.Y + (key == Key.PageUp ? -step : step));
        if (goal.Y < 0)
            return 0;
        if (goal.Y >= IconExtent.Height)
            return last;
        var pageTarget = Items.Entries.FindIndex(item => iconPlaces[item].At == goal);
        if (pageTarget >= 0)
            return pageTarget;
        var (column, row) = ((int)(goal.X / grid.Size.Width), (int)(goal.Y / grid.Size.Height));
        return Math.Min(grid.ColumnsFirst ? column * grid.Down + row : row * grid.Across + column, last);
    }

    private ListViewItem? FirstVisibleItem()
    {
        if (Items.Entries.Count == 0)
            return null;
        var viewport = GetViewport(ScrollSize);
        var grid = viewport.Grid;
        var view = Number("View");
        if (view is 0 or 1)
        {
            // At exactly half, the cut line still counts.
            var top = Math.Ceiling(viewport.Position.Y / grid.Size.Height - .5) * grid.Size.Height;
            ListViewItem? first = null;
            var best = new Point(double.MaxValue, double.MaxValue);
            foreach (var item in Items.Entries)
            {
                var at = iconPlaces[item].At;
                if (at.Y >= top && (at.Y < best.Y || at.Y == best.Y && at.X < best.X))
                    (first, best) = (item, at);
            }
            return first ?? Items.Entries[^1];
        }
        var index = view == 3 ? viewport.FirstRow : (int)viewport.Position.X * grid.Down;
        return index < Items.Entries.Count ? Items.Entries[index] : null;
    }
}
