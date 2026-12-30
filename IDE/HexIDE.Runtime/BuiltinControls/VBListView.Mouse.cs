using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.LogicalTree;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    private bool headerPress;
    private bool secondPress;
    private ListViewItem? anchor;

    private double RowHeight
    {
        get
        {
            var growth = Number("View") == 3 ? FontHeightGrowth : 0;
            return SmallIconSize is { } size ? Math.Max(14 + growth, size.Height + 1) : 18 + growth;
        }
    }

    private double HeaderHeight => (ImageSize("ColumnHeaderIcons") is { } size
        ? size.Height + 4 : SmallIconSize is not null ? 17 : 18) + FontHeightGrowth;

    private IEnumerable<(ListViewItem Item, Rect Cell, Rect Row)> ItemCells() => ItemCells(GetViewport(Bounds.Size));

    private IEnumerable<(ListViewItem Item, Rect Cell, Rect Row)> ItemCells(Viewport viewport)
    {
        var content = viewport.Rows;
        if (content.Width <= 0 || content.Height <= 0)
            yield break;
        var view = Number("View");
        var rowHeight = viewport.RowHeight;
        if (view == 3)
        {
            if (Columns.Entries.Count == 0)
                yield break;
            var x = ReportMainLeft(viewport);
            var first = viewport.FirstRow;
            var visible = (int)Math.Ceiling(content.Height / rowHeight);
            for (var index = first; index < Math.Min(Items.Entries.Count, first + visible); index++)
            {
                var cell = ReportItemCell(viewport, x, index);
                yield return (Items.Entries[index], cell, new Rect(content.X, cell.Y, content.Width, rowHeight));
            }
            yield break;
        }
        var icon = view == 0;
        var size = icon ? IconSize : SmallIconSize;
        var width = icon ? (size?.Width + 43 ?? 76)
            : Math.Max(40, Items.Entries.Select(i => TextWidth(i.Caption) + (Checkboxes ? 24 : 8) + (size?.Width ?? 0)).DefaultIfEmpty(40).Max());
        // VB6's small-icon cell is the picture's width + 96. That waits until this view scrolls: it would put items out of reach (#9272).
        var height = icon ? (size?.Height + 43 ?? 64) : rowHeight;
        var across = Math.Max(1, (int)(content.Width / (view == 1 && size is not null ? Math.Max(59, width) : width)));
        var down = Math.Max(1, (int)(content.Height / height));
        var columnsFirst = view == 2 || Number("Arrange") == 1;
        for (var index = 0; index < Items.Entries.Count; index++)
        {
            var col = columnsFirst ? index / down : index % across;
            var row = columnsFirst ? index % down : index / across;
            var cell = new Rect(content.X + col * width, content.Y + row * height, width, height);
            yield return (Items.Entries[index], cell, cell);
        }
    }

    private double ReportMainLeft(Viewport viewport)
    {
        var x = viewport.Rows.X;
        var main = Columns.Entries[0];
        foreach (var column in Columns.DisplayOrder)
        {
            if (ReferenceEquals(column, main))
                break;
            x += column.Width / 15d;
        }
        return x;
    }

    private Rect ReportItemCell(Viewport viewport, double x, int index) =>
        new(x, viewport.Rows.Y + (index - viewport.FirstRow) * viewport.RowHeight, Columns.Entries[0].Width / 15d, viewport.RowHeight);

    private Rect ItemLabel(ListViewItem item, Rect cell)
    {
        var icon = Number("View") == 0;
        var labelTop = IconSize?.Height + 6 ?? 32;
        var size = SmallIconSize;
        var label = icon ? new Rect(cell.X, cell.Y + labelTop, cell.Width, cell.Height - labelTop)
            : cell.Deflate(new Thickness(size is not null && Number("View") != 3 ? 0 : 2, 1));
        if (!icon && size is { } small)
            label = new Rect(label.X + small.Width, label.Y, Math.Max(0, label.Width - small.Width), label.Height);
        if (icon && !Flag("LabelWrap"))
        {
            var width = Math.Max(label.Width, TextWidth(item.Caption) + 4);
            label = new Rect(cell.Center.X - width / 2, label.Y, width, label.Height);
        }
        return label;
    }

    private Rect CheckboxBounds(ListViewItem item, Rect cell)
    {
        var label = Number("View") == 0 ? ItemLabel(item, cell) : cell.Deflate(new Thickness(2, 1));
        var centered = SmallIconSize is not null && Number("View") is 2 or 3;
        return new Rect(label.X, centered ? cell.Center.Y - 6 : label.Y + 1, 12, 12);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.Handled || IsScrollBarInput(e) || e.GetCurrentPoint(this).Properties.PointerUpdateKind is not
            (PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed or PointerUpdateKind.MiddleButtonPressed))
            return;
        DispatchMouse(() => PressMouse(e));
        e.Handled = true;
    }

    private void DispatchMouse(Func<Task> work)
    {
        if (this.FindLogicalAncestorOfType<IModuleExecutionRoot>()?.Events is { } pump)
        {
            var posting = pump.Posting();
            try
            {
                pump.Raise("(ListView mouse)", () =>
                {
                    posting.Dispose();
                    return work();
                });
            }
            finally { posting.Dispose(); }
        }
        else
            work().GetAwaiter().GetResult();
    }

    private ValueTask WaitForMouseEvents() =>
        this.FindLogicalAncestorOfType<IModuleExecutionRoot>()?.Events?.WaitForRaised() ?? ValueTask.CompletedTask;

    private async Task PressMouse(PointerPressedEventArgs e)
    {
        labelTimer?.Stop();
        var point = e.GetPosition(this);
        headerPress = false;
        secondPress = e.ClickCount % 2 == 0;
        var viewport = GetViewport(Bounds.Size);
        if (HasReportHeader && viewport.Content.Contains(point) && point.Y < viewport.Rows.Y)
        {
            var x = viewport.Content.X;
            foreach (var column in Columns.DisplayOrder)
            {
                var cell = new Rect(x, viewport.Content.Y, column.Width / 15d, HeaderHeight);
                if (cell.Contains(point))
                {
                    headerPress = true;
                    if (!secondPress)
                        RaiseItemEvent("ColumnClick", column);
                    e.Handled = true;
                    return;
                }
                x += cell.Width;
            }
        }
        Focus();
        e.Pointer.Capture(this);
        if (secondPress)
            this.ExecuteSub(ComponentBaseClass.DblClickEvent);
        else
        {
            AttachedEvents.RaiseMouse(this, e, ComponentBaseClass.MouseDownEvent);
            await WaitForMouseEvents();
            var hit = false;
            var report = Number("View") == 3;
            viewport = GetViewport(Bounds.Size);
            var rows = !report || viewport.Rows.Contains(point) ? ItemCells(viewport) : [];
            foreach (var (item, cell, row) in rows)
            {
                var box = CheckboxBounds(item, cell);
                if (Checkboxes && item.HasCheckbox && cell.Contains(point) && box.Contains(point))
                {
                    item.Checked = !item.Checked;
                    RaiseItemEvent("ItemCheck", item);
                    hit = true;
                    break;
                }
                var target = report && Flag("FullRowSelect") ? row : ItemLabelBounds(item, cell);
                if (!(target.Contains(point) || Images(Number("View") == 0 ? "Icons" : "SmallIcons") is not null && ItemIconBounds(cell).Contains(point)) || !new Rect(Bounds.Size).Contains(point))
                    continue;
                var edit = ItemLabelBounds(item, cell).Contains(point) && ReferenceEquals(SelectedItem, item) && item.IsSelected
                    && Number("LabelEdit") == 0 && e.KeyModifiers == KeyModifiers.None
                    && e.GetCurrentPoint(this).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed;
                await MouseSelect(item, e.KeyModifiers);
                if (edit)
                    ScheduleLabelEdit(item);
                hit = true;
                break;
            }
            if (!hit)
            {
                var besideItem = rows.Any(entry => entry.Row.Contains(point));
                foreach (var item in Items.Entries)
                    item.IsSelected = !besideItem && ReferenceEquals(item, SelectedItem);
            }
        }
        InvalidateVisual();
        e.Handled = true;
    }

    private async Task MouseSelect(ListViewItem item, KeyModifiers modifiers)
    {
        var shift = MultiSelect && modifiers.HasFlag(KeyModifiers.Shift);
        var control = MultiSelect && (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        var previous = anchor is not null && Items.Entries.Contains(anchor) ? anchor : SelectedItem;
        if (shift && previous is not null)
        {
            var start = Items.Entries.IndexOf(previous);
            var end = Items.Entries.IndexOf(item);
            for (var i = 0; i < Items.Entries.Count; i++)
                Items.Entries[i].IsSelected = i >= Math.Min(start, end) && i <= Math.Max(start, end);
        }
        else if (control)
            item.IsSelected = true;
        else
        {
            foreach (var other in Items.Entries)
                other.IsSelected = false;
            item.IsSelected = true;
        }
        SelectedItem = shift || control ? null : item;
        try
        {
            if (shift && previous is not null)
            {
                RaiseItemEvent("ItemClick", previous);
                await WaitForMouseEvents();
                RaiseItemEvent("ItemClick", item);
                await WaitForMouseEvents();
            }
            RaiseItemEvent("ItemClick", item);
            await WaitForMouseEvents();
        }
        finally { SelectedItem = item; anchor = item; }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!IsScrollBarInput(e))
            AttachedEvents.RaiseMouse(this, e, ComponentBaseClass.MouseMoveEvent);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (IsScrollBarInput(e))
            return;
        DispatchMouse(async () =>
        {
            if (headerPress)
            {
                headerPress = false;
                return;
            }
            AttachedEvents.RaiseMouse(this, e, ComponentBaseClass.MouseUpEvent);
            await WaitForMouseEvents();
            if (!secondPress && e.InitialPressMouseButton is MouseButton.Left or MouseButton.Right or MouseButton.Middle)
                this.ExecuteSub(ComponentBaseClass.ClickEvent);
            e.Pointer.Capture(null);
        });
        e.Handled = true;
    }
}
