using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Threading;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    private readonly record struct IconCell(int Column, int Row)
    {
        public Rect Bounds(Size size) => new(Column * size.Width, Row * size.Height, size.Width, size.Height);
    }

    private readonly record struct IconPlacement(IconCell Cell, int FirstBlocked, int LastBlocked);

    // #9308: collection indices and icon cells have separate lifetimes. Remember the occupied cell and
    // the cells its one-line label covered, so a remove can release just that item's space.
    private readonly Dictionary<ListViewItem, IconPlacement> iconPlaces = [];
    private readonly Dictionary<IconCell, int> occupiedIconCells = [];
    private int nextIconCell;
    private int placementAcross;
    private int placementDown;
    private int iconColumns;
    private int iconRows;
    private double iconLayoutWidth;
    private Size iconSpacing;
    private Size layoutSmallPicture;
    private double layoutFontHeight = 13;
    private long iconLayoutView = -1;
    private bool rebuildIconLayout;
    private bool iconsFromReport;
    private bool compactSmallIcons;

    private ItemGrid IconGrid(long view, double width, double height, ListViewItem? added = null)
    {
        var arrange = Number("Arrange");
        var smallPicture = SmallIconSize ?? default;
        var widerSmallPicture = view == 1 && (smallPicture.Width > layoutSmallPicture.Width || smallPicture.Height > layoutSmallPicture.Height);
        var reflow = rebuildIconLayout || iconLayoutView != view || arrange == 2 && iconLayoutWidth != width || widerSmallPicture;
        // #9271 measures that larger small pictures reflow, smaller ones and changed large pictures keep their places.
        var size = reflow || iconPlaces.Count == 0 ? ItemCellSize(view, RowHeight) : iconSpacing;
        var available = IsOnScreen && verticalBar.IsVisible ? Math.Max(0, width - BarSize) : width;
        var grid = GetItemGrid(view, size, available, height);
        if (reflow || iconSpacing != size || arrange == 1 && placementDown != grid.Down)
        {
            var dense = iconsFromReport;
            ClearIconCells();
            iconLayoutView = view;
            iconSpacing = size;
            layoutSmallPicture = smallPicture;
            layoutFontHeight = FontPixelHeight;
            iconLayoutWidth = width;
            placementAcross = grid.Across;
            placementDown = grid.Down;
            foreach (var item in Items.Entries)
                PlaceIcon(item, grid, dense);
            iconsFromReport = false;
            rebuildIconLayout = false;
        }
        else
        {
            if (placementAcross != grid.Across)
            {
                placementAcross = grid.Across;
                nextIconCell = 0;
            }
            if (added is not null && iconPlaces.Count == Items.Entries.Count - 1)
                PlaceIcon(added, grid);
            else if (iconPlaces.Count != Items.Entries.Count)
            {
                // Items built before the first layout, or added while another view was displayed.
                foreach (var item in Items.Entries)
                    if (!iconPlaces.ContainsKey(item))
                        PlaceIcon(item, grid);
            }
        }
        return grid;
    }

    private void PlaceIcon(ListViewItem item, ItemGrid grid, bool dense = false)
    {
        IconCell cell;
        if (dense || grid.ColumnsFirst)
        {
            var (column, row) = grid.Place(iconPlaces.Count);
            cell = new IconCell(column, row);
        }
        else
        {
            do
            {
                cell = new(nextIconCell % grid.Across, nextIconCell / grid.Across);
                nextIconCell++;
            }
            while (occupiedIconCells.ContainsKey(cell));
        }

        var first = cell.Column;
        var last = cell.Column;
        if (ReservesLabelSpace && cell.Column < grid.Across)
        {
            var left = cell.Column * grid.Size.Width;
            var width = TextWidth(item.Caption) + 4;
            left += Number("View") == 0 ? 21 + (IconSize?.Width ?? 0) / 2 - width / 2 : SmallIconSize?.Width ?? 0;
            first = Math.Min(first, Math.Max(0, (int)Math.Floor(left / grid.Size.Width)));
            last = Math.Max(last, Math.Min(grid.Across - 1, (int)Math.Ceiling((left + width) / grid.Size.Width) - 1));
        }
        var placement = new IconPlacement(cell, first, last);
        iconPlaces.Add(item, placement);
        namesEnd = namesEnd is { } end && namesEndFont == DrawingFont ? Math.Max(end, NameEnd(item, cell)) : null;
        ReserveIconCells(placement, 1);
        iconColumns = Math.Max(iconColumns, cell.Column + 1);
        iconRows = Math.Max(iconRows, cell.Row + 1);
    }

    private bool ReservesLabelSpace => Number("Arrange") != 1
        && (Number("View") == 1 || Number("Arrange") == 0 && Flag("LabelWrap"));

    private void UpdateIconLabelReservations(bool wrap)
    {
        if (iconLayoutView != 0)
            return;
        occupiedIconCells.Clear();
        nextIconCell = 0;
        foreach (var place in iconPlaces.Values)
            ReserveIconCells(place, 1, wrap);
    }

    private void ReserveIconCells(IconPlacement placement, int change, bool? wrap = null)
    {
        var includeLabel = wrap ?? (iconLayoutView != 0 || Flag("LabelWrap"));
        var first = includeLabel ? placement.FirstBlocked : placement.Cell.Column;
        var last = includeLabel ? placement.LastBlocked : placement.Cell.Column;
        for (var column = first; column <= last; column++)
        {
            var cell = new IconCell(column, placement.Cell.Row);
            var count = occupiedIconCells.GetValueOrDefault(cell) + change;
            if (count == 0)
                occupiedIconCells.Remove(cell);
            else
                occupiedIconCells[cell] = count;
        }
    }

    // Where the names of the small icons end, counted without the picture. A bar comes at the bottom only for a name that goes over the edge, not for a cell (measured, #9308).
    private double? namesEnd;
    private VBFont? namesEndFont;

    private double NameEnd(ListViewItem item, IconCell cell) => cell.Column * iconSpacing.Width + TextWidth(item.Caption) + 4;

    private double SmallIconsEnd
    {
        get
        {
            if (namesEnd is not { } end || namesEndFont != DrawingFont)
            {
                namesEndFont = DrawingFont;
                namesEnd = end = iconPlaces.Select(place => NameEnd(place.Key, place.Value.Cell)).DefaultIfEmpty(0).Max();
            }
            return end + (SmallIconSize?.Width ?? 0) + (Checkboxes ? 16 : 0);
        }
    }

    private void ClearIconCells()
    {
        namesEnd = null;
        iconPlaces.Clear();
        occupiedIconCells.Clear();
        iconColumns = iconRows = nextIconCell = 0;
    }

    private void PlaceIconsAtCurrentSize(ListViewItem? added = null)
    {
        var view = Number("View");
        var size = ScrollSize;
        var inset = 2 * VBProps.GetClientInset(this);
        if (view is 0 or 1 && size.Width > inset && size.Height > inset)
            IconGrid(view, size.Width - inset, size.Height - inset, added);
    }

    internal void ItemRemoved(ListViewItem item)
    {
        if (iconPlaces.Remove(item, out var placement))
        {
            ReserveIconCells(placement, -1);
            nextIconCell = 0;
            if (placement.Cell.Column + 1 == iconColumns)
                iconColumns = iconPlaces.Values.Select(place => place.Cell.Column + 1).DefaultIfEmpty().Max();
            if (placement.Cell.Row + 1 == iconRows)
                iconRows = iconPlaces.Values.Select(place => place.Cell.Row + 1).DefaultIfEmpty().Max();
        }
        rebuildIconLayout |= Number("Arrange") != 0;
        UpdateScrollExtent();
    }

    internal void ItemsCleared()
    {
        ClearIconCells();
        listColumnWidth = null;
        listWidthByCode = false;
        listWidthNeedsPaint = false;
        paintedListItems = false;
        ResetScrollPosition();
    }

    private Rect ItemGridCell(ItemGrid grid, int index) => Number("View") == 2
        ? grid.Cell(index) : iconPlaces[Items.Entries[index]].Cell.Bounds(grid.Size);

    private void ChangeLayoutView(long previous, long view)
    {
        if (view is 0 or 1 && iconLayoutView != view)
        {
            iconsFromReport = previous == 3 && Items.Entries.Count > 0;
            compactSmallIcons = view == 1 && SmallIconSize is not null;
            rebuildIconLayout = true;
            if (iconsFromReport)
                PlaceIconsAtCurrentSize();
        }
        if (previous == 2)
            paintedListItems = false;
    }

    private double? listColumnWidth;
    private bool listWidthByCode;
    private bool listWidthNeedsPaint;
    private bool paintedListItems;

    private double DefaultListColumnWidth => 16 * ZeroWidth + (SmallIconSize?.Width ?? 0);

    private void UpdateListColumnWidth()
    {
        var minimum = DefaultListColumnWidth;
        var fitted = Math.Ceiling(WidestLabel + 12 + (SmallIconSize?.Width ?? 0));
        listColumnWidth = listWidthByCode && SmallIconSize is not null ? fitted : Math.Max(minimum, fitted);
        listWidthNeedsPaint = false;
    }

    private void PaintListColumns()
    {
        if (Number("View") != 2 || Items.Entries.Count == 0)
            return;
        if (listWidthNeedsPaint)
        {
            var previousWidth = listColumnWidth ?? DefaultListColumnWidth;
            UpdateListColumnWidth();
            if (previousWidth != listColumnWidth)
                Dispatcher.UIThread.Post(InvalidateArrange, DispatcherPriority.Render);
        }
        paintedListItems = true;
    }
}
