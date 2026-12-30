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
    private int firstReportRow;
    private bool arrangingBar;
    // A touchpad sends a notch in many small pieces.
    private double wheelRest;

    private bool HasReportHeader => Number("View") == 3 && !Flag("HideColumnHeaders") && Columns.Entries.Count > 0;

    // Width and Height are already available in Form_Load, before the first arrange, and while hidden.
    private Size ScrollSize => IsArrangeValid && IsEffectivelyVisible ? Bounds.Size
        : new(double.IsFinite(Width) ? Width : Bounds.Width, double.IsFinite(Height) ? Height : Bounds.Height);

    private readonly record struct Viewport(Rect Content, Rect Rows, double RowHeight, int WholeRows,
        int FirstRow, int LastFirstRow, double BarWidth);

    private Viewport GetViewport(Size size)
    {
        var inset = VBProps.GetClientInset(this);
        var width = Math.Max(0, size.Width - 2 * inset);
        var height = Math.Max(0, size.Height - 2 * inset);
        var header = HasReportHeader ? Math.Min(height, HeaderHeight) : 0;
        var rowHeight = RowHeight;
        var rows = (int)((height - header) / rowHeight);
        var report = Number("View") == 3;
        var bar = report && Items.Entries.Count > rows && height > 0 ? Math.Min(BarSize, width) : 0;
        var last = report ? Math.Max(0, Items.Entries.Count - rows) : 0;
        return new(new Rect(inset, inset, width - bar, height),
            new Rect(inset, inset + header, width - bar, height - header), rowHeight, rows,
            Math.Min(firstReportRow, last), last, bar);
    }

    private void InitializeScrollBar()
    {
        VisualChildren.Add(verticalBar);
        LogicalChildren.Add(verticalBar);
        verticalBar.ValueChanged += (_, e) =>
        {
            if (!arrangingBar)
                ScrollTo((int)Math.Round(e.NewValue, MidpointRounding.AwayFromZero), GetViewport(ScrollSize));
        };
        // A notch over the bar and one over the rows use the same step.
        AddHandler(PointerWheelChangedEvent, OnReportWheel, RoutingStrategies.Tunnel);
    }

    private bool IsScrollBarInput(RoutedEventArgs e) =>
        e.Source is Visual source && (source == verticalBar || verticalBar.IsVisualAncestorOf(source));

    internal void UpdateScrollExtent()
    {
        if (firstReportRow != 0)
            ScrollTo(firstReportRow, GetViewport(ScrollSize));
        if (Number("View") == 3 || verticalBar.IsVisible || labelEditor is not null)
            InvalidateArrange();
        InvalidateVisual();
    }

    private void ArrangeVerticalBar(Viewport viewport)
    {
        if (firstReportRow != viewport.FirstRow)
        {
            firstReportRow = viewport.FirstRow;
            InvalidateVisual();
        }
        arrangingBar = true;
        try
        {
            verticalBar.IsVisible = viewport.BarWidth > 0;
            verticalBar.Maximum = viewport.LastFirstRow;
            verticalBar.ViewportSize = viewport.WholeRows;
            verticalBar.LargeChange = viewport.WholeRows;
            verticalBar.Value = firstReportRow;
            if (verticalBar.IsVisible)
            {
                var bounds = new Rect(viewport.Content.TopRight, new Size(viewport.BarWidth, viewport.Content.Height));
                verticalBar.Width = bounds.Width;
                verticalBar.Measure(bounds.Size);
                verticalBar.Arrange(bounds);
            }
        }
        finally { arrangingBar = false; }
    }

    private void ScrollTo(int row, Viewport viewport)
    {
        var next = Math.Clamp(row, 0, viewport.LastFirstRow);
        if (next == firstReportRow)
            return;
        firstReportRow = next;
        if (next <= verticalBar.Maximum)
            verticalBar.Value = next;
        InvalidateVisual();
        // Only an open editor needs layout after scrolling. Defer it past the scrollbar's input update.
        if (labelEditor is not null)
            Dispatcher.UIThread.Post(InvalidateArrange, DispatcherPriority.Render);
    }

    private void OnReportWheel(object? sender, PointerWheelEventArgs e)
    {
        if (Number("View") != 3 || e.Delta.Y == 0)
            return;
        var viewport = GetViewport(ScrollSize);
        if (viewport.LastFirstRow == 0)
            return;
        var step = Math.Clamp(viewport.WholeRows - 1, 1, 3);
        wheelRest += e.Delta.Y * step;
        var delta = (int)Math.Round(wheelRest, 6);
        wheelRest -= delta;
        ScrollTo(viewport.FirstRow - delta, viewport);
        e.Handled = true;
    }

    internal void EnsureItemVisible(ListViewItem item)
    {
        if (Number("View") != 3)
            return;
        var index = Items.Entries.IndexOf(item);
        if (index < 0)
            return;
        var viewport = GetViewport(ScrollSize);
        var first = viewport.FirstRow;
        var last = first + Math.Max(1, viewport.WholeRows) - 1;
        ScrollTo(index < first ? index : index > last ? index - (last - first) : first, viewport);
    }

    private int ReportPageTarget(int selected, bool down)
    {
        var viewport = GetViewport(ScrollSize);
        var first = viewport.FirstRow;
        var edge = down ? first + Math.Max(0, viewport.WholeRows - 1) : first;
        var step = Math.Max(1, viewport.WholeRows - 1);
        return Math.Clamp(selected == edge ? edge + (down ? step : -step) : edge, 0, Items.Entries.Count - 1);
    }

    private ListViewItem? FirstVisibleItem()
    {
        var index = firstReportRow == 0 ? 0 : GetViewport(ScrollSize).FirstRow;
        return index < Items.Entries.Count ? Items.Entries[index] : null;
    }
}
