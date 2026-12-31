using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Threading;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

// Where the items stand in Icon and SmallIcon view, and how wide a small icon's cell and a column in List are (measured, #9308).
public sealed partial class VBListView
{
    private readonly record struct CellRange(int FirstColumn, int LastColumn, int FirstRow, int LastRow);

    // The place of an item's cell in pixels, and the cells of today's size that its picture and name take from the next new items.
    private readonly record struct IconPlace(Point At, CellRange Taken);

    private readonly Dictionary<ListViewItem, IconPlace> iconPlaces = [];
    private readonly Dictionary<(int Column, int Row), int> takenCells = [];
    private int nextIconCell;
    private int placementAcross;
    private int placementDown;
    private double iconLayoutWidth;
    private Size iconSpacing;
    private Size layoutSmallPicture;
    private long iconLayoutView = -1;
    private bool rebuildIconLayout;
    private bool iconsFromReport;

    /// <summary>
    /// Whether an item still has no place, or all get theirs anew. VB6 gives a place when the list is next painted, when a place is read, or when the view changes, and then in the
    /// items' order, not theirs of arriving (measured, #9308). So nothing here asks for one just because an item came or went.
    /// </summary>
    private bool AwaitsPlaces => Number("View") is 0 or 1 && (rebuildIconLayout || iconPlaces.Count != Items.Entries.Count);

    private ItemGrid IconGrid(long view, double width, double height, bool barAtTheRight = false)
    {
        var arrange = Number("Arrange");
        var smallPicture = SmallIconSize ?? default;
        // Small pictures that take the place of narrower ones place all anew (#9271). The first ones a list gets don't.
        var largerSmallPicture = view == 1 && layoutSmallPicture != default
            && (smallPicture.Width > layoutSmallPicture.Width || smallPicture.Height > layoutSmallPicture.Height);
        var size = ItemCellSize(view, RowHeight);
        var available = barAtTheRight && view == 1 || IsOnScreen && verticalBar.IsVisible ? Math.Max(0, width - BarSize) : width;
        var grid = GetItemGrid(view, size, available, height);
        if (rebuildIconLayout || iconPlaces.Count == 0 || largerSmallPicture
            || arrange == 2 && iconLayoutWidth != width || arrange == 1 && (placementDown != grid.Down || iconSpacing != size))
        {
            ClearIconCells();
            iconLayoutWidth = width;
            placementDown = grid.Down;
        }
        else if (iconLayoutView != view)
        {
            // From one of the two views to the other each item keeps its column and row.
            var (across, down) = (size.Width / iconSpacing.Width, size.Height / iconSpacing.Height);
            foreach (var (item, place) in iconPlaces)
                iconPlaces[item] = place with { At = new(Math.Round(place.At.X * across), Math.Round(place.At.Y * down)) };
            TakeCellsAnew(view, size);
        }
        else if (iconSpacing != size)
            TakeCellsAnew(view, size);
        if (placementAcross != grid.Across)
        {
            placementAcross = grid.Across;
            nextIconCell = 0;
        }
        iconLayoutView = view;
        iconSpacing = size;
        layoutSmallPicture = smallPicture;

        // Items added in Report take one cell each in Icon view, however long a name is, and two each with boxes (measured, #9308).
        var dense = view == 0 && iconsFromReport;
        if (iconPlaces.Count != Items.Entries.Count)
        {
            var stands = dense ? iconPlaces.Values.Select(place => place.At).ToHashSet() : null;
            var next = dense ? 0 : iconPlaces.Count;
            foreach (var item in Items.Entries)
                if (!iconPlaces.ContainsKey(item))
                    PlaceIcon(item, grid, dense, ref next, stands);
        }
        iconsFromReport = false;
        rebuildIconLayout = false;
        return grid;
    }

    /// <param name="next">The first place in the line that hasn't been tried yet.</param>
    /// <param name="stands">Where items stand already. One from Report takes the first place that a removal has left empty (measured, #9308).</param>
    private void PlaceIcon(ListViewItem item, ItemGrid grid, bool dense, ref int next, HashSet<Point>? stands)
    {
        (int Column, int Row) cell;
        if (dense || grid.ColumnsFirst)
        {
            do
            {
                var inALine = (grid.Across + 1) / 2;
                cell = dense && Checkboxes && !grid.ColumnsFirst ? (next % inALine * 2, next / inALine) : grid.Place(next);
                next++;
            }
            while (stands?.Add(new(cell.Column * grid.Size.Width, cell.Row * grid.Size.Height)) == false);
        }
        else
        {
            do
            {
                cell = (nextIconCell % grid.Across, nextIconCell / grid.Across);
                nextIconCell++;
            }
            while (takenCells.ContainsKey(cell));
        }

        var at = new Point(cell.Column * grid.Size.Width, cell.Row * grid.Size.Height);
        var place = new IconPlace(at, CellsTakenBy(item, at, Number("View"), grid.Size, Flag("LabelWrap")));
        iconPlaces.Add(item, place);
        CountCells(place.Taken, 1);
        iconExtent = iconExtent is { } extent && iconExtentFont == DrawingFont ? Farther(extent, Reach(item, at)) : null;
    }

    // A name counts in one line, though Icon view draws it in two: about the cell's middle there, and from the picture on in SmallIcon.
    private CellRange CellsTakenBy(ListViewItem item, Point at, long view, Size cell, bool wrap)
    {
        var (left, right) = (at.X, at.X + 1);
        var arrange = Number("Arrange");
        if (arrange != 1 && (view == 1 || arrange == 0 && wrap))
        {
            var width = TextWidth(item.Caption) + 4 + (view == 1 && item.HasRoomForBox ? 16 : 0);
            var nameLeft = at.X + (view == 0 ? 21 + (IconSize?.Width ?? 0) / 2 - width / 2 : SmallIconSize?.Width ?? 0);
            (left, right) = (Math.Max(0, Math.Min(left, nameLeft)), Math.Max(right, nameLeft + width));
            // With boxes an icon takes two cells at least (measured, #9308).
            if (view == 0 && Checkboxes)
                right = Math.Max(right, at.X + cell.Width + 1);
        }
        return new((int)Math.Floor(left / cell.Width), (int)Math.Ceiling(right / cell.Width) - 1,
            (int)Math.Floor(at.Y / cell.Height), (int)Math.Ceiling((at.Y + 1) / cell.Height - 1 + (at.Y % cell.Height == 0 ? 0 : 1)));
    }

    private void TakeCellsAnew(long view, Size cell, bool? wrap = null)
    {
        takenCells.Clear();
        nextIconCell = 0;
        ForgetReach();
        foreach (var (item, place) in iconPlaces)
        {
            var taken = CellsTakenBy(item, place.At, view, cell, wrap ?? Flag("LabelWrap"));
            iconPlaces[item] = place with { Taken = taken };
            CountCells(taken, 1);
        }
    }

    private void CountCells(CellRange range, int change)
    {
        for (var row = range.FirstRow; row <= range.LastRow; row++)
            for (var column = range.FirstColumn; column <= range.LastColumn; column++)
            {
                var count = takenCells.GetValueOrDefault((column, row)) + change;
                if (count == 0)
                    takenCells.Remove((column, row));
                else
                    takenCells[(column, row)] = count;
            }
    }

    private void UpdateIconLabelReservations(bool wrap)
    {
        if (iconLayoutView == 0)
            TakeCellsAnew(0, iconSpacing, wrap);
    }

    // How far the items reach, which is what the two bars go by, and not the cells (measured, #9308): in SmallIcon the picture and the name, in Icon the wider of the name and the
    // picture + 16 about the cell's middle, and down to the name's last line.
    private Size? iconExtent;
    private VBFont? iconExtentFont;
    // Each item's own, so that a removal doesn't measure all the names again.
    private readonly Dictionary<ListViewItem, Size> reaches = [];

    private void ForgetReach()
    {
        iconExtent = null;
        reaches.Clear();
    }

    private Size IconExtent
    {
        get
        {
            if (iconExtent is { } known && iconExtentFont == DrawingFont)
                return known;
            if (iconExtentFont != DrawingFont)
                reaches.Clear();
            iconExtentFont = DrawingFont;
            var extent = default(Size);
            foreach (var (item, place) in iconPlaces)
                extent = Farther(extent, Reach(item, place.At));
            iconExtent = extent;
            return extent;
        }
    }

    private static Size Farther(Size one, Size other) => new(Math.Max(one.Width, other.Width), Math.Max(one.Height, other.Height));

    private Size Reach(ListViewItem item, Point at)
    {
        if (reaches.TryGetValue(item, out var known))
            return known;
        var cell = new Rect(at, iconSpacing);
        var label = ItemLabelBounds(item, cell);
        var (right, bottom) = (label.Right - (Checkboxes ? 16 : 0) + (item.HasRoomForBox ? 16 : 0), cell.Bottom);
        if (iconLayoutView == 0)
        {
            right = cell.Center.X + Math.Max(label.Width, (IconSize?.Width ?? 0) + 16) / 2;
            // A name that's cut to two lines and would need a third counts for it.
            bottom = label.Bottom + (Flag("LabelWrap") && LinesNeeded(item.Caption, cell.Width - 4) > 2 ? 14 : 0);
        }
        return reaches[item] = new(right, bottom);
    }

    private int LinesNeeded(string text, double width)
    {
        if (TextWidth(text) <= width)
            return 1;
        var (lines, line) = (1, "");
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && TextWidth(longer) > width)
                (lines, line) = (lines + 1, word);
            else
                line = longer;
        }
        return lines;
    }

    private void ClearIconCells()
    {
        ForgetReach();
        iconPlaces.Clear();
        takenCells.Clear();
        nextIconCell = 0;
    }

    internal Point IconPosition(int index)
    {
        PlaceIconsAtCurrentSize();
        return iconPlaces[Items.Entries[index]].At;
    }

    private void PlaceIconsAtCurrentSize(bool barAtTheRight = false)
    {
        var view = Number("View");
        var size = ScrollSize;
        var inset = 2 * VBProps.GetClientInset(this);
        if (view is 0 or 1 && size.Width > inset && size.Height > inset)
            IconGrid(view, size.Width - inset, size.Height - inset, barAtTheRight);
    }

    internal void ItemRemoved(ListViewItem item)
    {
        if (iconPlaces.Remove(item, out var place))
        {
            CountCells(place.Taken, -1);
            nextIconCell = 0;
            if (!reaches.Remove(item, out var reach) || iconExtent is not { } extent || reach.Width >= extent.Width || reach.Height >= extent.Height)
                iconExtent = null;
        }
        rebuildIconLayout |= Number("Arrange") != 0;
        widestLabel = null;
        SettleScroll();
    }

    internal void ItemsCleared()
    {
        ClearIconCells();
        if (Number("View") == 2)
            ResetCellWidth();
        listWidthNeedsPaint = false;
        paintedListItems = false;
        ResetScrollPosition();
    }

    // VB6 keeps room for the header without columns too (measured, #9308).
    private bool ReportHasBarAtTheRight => Items.Entries.Count > (int)((ScrollSize.Height - 2 * VBProps.GetClientInset(this)
        - (Flag("HideColumnHeaders") ? 0 : HeaderHeight)) / RowHeight) || GetViewport(ScrollSize).BarWidth > 0;

    private Rect ItemGridCell(ItemGrid grid, int index) => Number("View") == 2
        ? grid.Cell(index) : new(iconPlaces[Items.Entries[index]].At, grid.Size);

    /// <param name="barAtTheRight">Report had its bar at the right, which counts for the items that get their first place now.</param>
    private void ChangeLayoutView(long previous, long view, bool barAtTheRight)
    {
        var fitted = Items.Entries.Count == 0 ? 8 + (SmallIconSize?.Width ?? 0) + (Checkboxes ? 16 : 0) : FittedCellWidth;
        if (previous == 0 || view == 2 && cellsByCode)
            (cellWidth, cellsByCode, widthIsPassing) = (fitted, true, SmallIconSize is null);
        if (view is 0 or 1)
        {
            iconsFromReport = previous == 3 && Items.Entries.Count > 0;
            PlaceIconsAtCurrentSize(barAtTheRight: barAtTheRight);
            // Without pictures the narrow cell places only the items that are there when SmallIcon is first shown.
            if (view == 1 && SmallIconSize is null && !hasShownSmallIcons)
                cellWidth = null;
        }
        hasShownSmallIcons |= previous == 1 || view == 1;
        if (previous == 2)
            paintedListItems = false;
    }

    // One number for SmallIcon and for List, as in VB6. Null is the first one, 16 zeros and the picture wide. Only leaving Icon view by code makes it another.
    private double? cellWidth;
    private bool cellsByCode;
    // Without pictures such a width lasts until the list is painted, and longer only in SmallIcon.
    private bool widthIsPassing;
    private bool hasShownSmallIcons;
    private bool listWidthNeedsPaint;
    private bool paintedListItems;

    /// <summary>What VB6's list says of a small icon's cell: how wide it is.</summary>
    internal double CellWidth => cellWidth ?? FirstCellWidth;

    // The boxes count only where the width is worked out from the names (measured, #9308).
    private double FirstCellWidth => 16 * ZeroWidth + (SmallIconSize?.Width ?? 0);

    private double FittedCellWidth => Math.Ceiling(WidestLabel + 12 + (SmallIconSize?.Width ?? 0) + (Checkboxes ? 16 : 0));

    private void ResetCellWidth() => (cellWidth, cellsByCode, widthIsPassing) = (null, false, false);

    private void PaintListColumns()
    {
        var view = Number("View");
        var hasPictures = SmallIconSize is not null;
        var before = CellWidth;
        if (widthIsPassing && view != 1)
            (cellWidth, widthIsPassing) = (null, false);
        if (view == 2 && Items.Entries.Count > 0)
        {
            if (listWidthNeedsPaint)
            {
                cellWidth = cellsByCode && hasPictures ? FittedCellWidth
                    : Math.Max(FirstCellWidth, FittedCellWidth);
                listWidthNeedsPaint = false;
            }
            paintedListItems = true;
        }
        if (before != CellWidth)
            Dispatcher.UIThread.Post(InvalidateArrange, DispatcherPriority.Render);
    }
}
