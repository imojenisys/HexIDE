using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.Threading;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Running;

namespace HexIDE.Runtime;

internal sealed class MdiWorkspace : Canvas
{
    // The 60-twip difference between the MDI form's client rectangle and workspace (#6569).
    internal const double InsetTwips = 60;
    private const double Inset = InsetTwips / VBScaleModeExtensions.PixelToTwips;
    private const int CascadeStep = 26;
    // #7090 inferred 17-DIP scroll bars from the 255-twip loss per axis.
    private const double ScrollBarSize = 17;
    private readonly List<MdiChildFrame> activationOrder = [];
    private readonly List<MdiChildFrame> minimizedOrder = [];
    private readonly List<MdiChildFrame> windowListOrder = [];
    // When the last shown child hides, its Deactivate waits for another child to take over (#7256).
    private MdiChildFrame? pendingDeactivate;
    private readonly IReadOnlyList<MdiWindowListMenu> windowListMenus;
    private readonly VBMenuBar menuBar;
    private readonly Menu ownMenus = new();
    private Menu displayedMenus;
    private readonly bool scrollBarsEnabled;
    private bool horizontalBar;
    private bool verticalBar;
    private bool barUpdatePending;
    private Vector scrollOrigin;
    private int created;
    private int zOrder;

    internal MdiWorkspace(VBFormRuntime parent, bool scrollBarsEnabled, IReadOnlyList<MdiWindowListMenu> windowListMenus, VBMenuBar menuBar)
    {
        ParentForm = parent;
        this.scrollBarsEnabled = scrollBarsEnabled;
        this.windowListMenus = windowListMenus;
        this.menuBar = menuBar;
        displayedMenus = ownMenus;
        UseLayoutRounding = false;
        ClipToBounds = true;
        Background = Avalonia.Media.Brushes.Transparent;
        Viewport = new ScrollViewer
        {
            Content = this,
            AllowAutoHide = false,
            BringIntoViewOnFocusChange = false,
            UseLayoutRounding = false,
            ClipToBounds = true,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            ZIndex = int.MinValue,
        };
        Viewport.Styles.Add(new Style(x => x.OfType<ScrollViewer>().Template().OfType<ScrollBar>()
            .PropertyEquals(ScrollBar.OrientationProperty, Orientation.Vertical))
        {
            Setters = { new Setter(WidthProperty, ScrollBarSize) },
        });
        Viewport.Styles.Add(new Style(x => x.OfType<ScrollViewer>().Template().OfType<ScrollBar>()
            .PropertyEquals(ScrollBar.OrientationProperty, Orientation.Horizontal))
        {
            Setters = { new Setter(HeightProperty, ScrollBarSize) },
        });
    }

    internal ScrollViewer Viewport { get; }
    internal VBFormRuntime ParentForm { get; }
    internal Size ClientSize { get; private set; }

    internal MdiChildFrame? FocusedChild
    {
        get
        {
            for (var element = VBMenuBar.Underlying(ParentForm.FocusManager?.GetFocusedElement()) as ILogical;
                element is not null; element = element.LogicalParent)
            {
                if (element is MdiChildFrame child)
                    return ReferenceEquals(child, ActiveChild) ? child : null;
            }
            return null;
        }
    }

    internal void SetArea(Rect area, bool preserveScrollBars)
    {
        SetLeft(Viewport, area.X + Inset / 2);
        SetTop(Viewport, area.Y + Inset / 2);
        Viewport.Width = Math.Max(0, area.Width - Inset);
        Viewport.Height = Math.Max(0, area.Height - Inset);
        UpdateScrollBars(preserveScrollBars);
    }

    internal void UpdateScrollBars(bool preserveScrollBars = false)
    {
        if (scrollBarsEnabled)
            UpdateScrollableArea(preserveScrollBars);
        else
        {
            // #7238: Keeping negative child positions and clipping at the workspace edge are reasoned.
            ClientSize = new Size(Viewport.Width, Viewport.Height);
            Width = ClientSize.Width;
            Height = ClientSize.Height;
        }

        foreach (var child in Children.OfType<MdiChildFrame>())
            if (child.State == WindowState.Minimized)
                child.RepositionMinimized();
    }

    private void UpdateScrollableArea(bool preserveScrollBars)
    {
        double left = 0, top = 0, right = 0, bottom = 0;
        foreach (var child in Children.OfType<MdiChildFrame>())
        {
            if (!child.IsShown || child.State == WindowState.Minimized)
                continue;
            // In whole pixels, as the windows are: 7 twips past the edge bring no scroll bar and 8 do (measured, #7839).
            var x = Math.Round(GetLeft(child));
            var y = Math.Round(GetTop(child));
            left = Math.Min(left, x);
            top = Math.Min(top, y);
            right = Math.Max(right, x + Math.Round(child.Width));
            bottom = Math.Max(bottom, y + Math.Round(child.Height));
        }

        var (across, down) = (Math.Round(Viewport.Width), Math.Round(Viewport.Height));
        var horizontal = left < 0 || right > across;
        var vertical = top < 0 || bottom > down - (horizontal ? ScrollBarSize : 0);
        horizontal |= right > across - (vertical ? ScrollBarSize : 0);
        vertical |= bottom > down - (horizontal ? ScrollBarSize : 0);

        // In #7090 step 6 Resize sees the old horizontal bar, and DoEvents sees the space it gave back.
        if (preserveScrollBars && (horizontalBar && !horizontal || verticalBar && !vertical))
        {
            horizontal |= horizontalBar;
            vertical |= verticalBar;
            if (!barUpdatePending)
            {
                barUpdatePending = true;
                Dispatcher.UIThread.Post(() =>
                {
                    barUpdatePending = false;
                    UpdateScrollBars();
                }, DispatcherPriority.Background);
            }
        }

        horizontalBar = horizontal;
        verticalBar = vertical;
        Viewport.HorizontalScrollBarVisibility = horizontal ? ScrollBarVisibility.Visible : ScrollBarVisibility.Disabled;
        Viewport.VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Visible : ScrollBarVisibility.Disabled;
        ClientSize = new Size(Math.Max(0, Viewport.Width - (vertical ? ScrollBarSize : 0)),
            Math.Max(0, Viewport.Height - (horizontal ? ScrollBarSize : 0)));
        Width = Math.Max(ClientSize.Width, right) - left;
        Height = Math.Max(ClientSize.Height, bottom) - top;
        var origin = new Vector(-left, -top);
        if (scrollOrigin != origin)
        {
            scrollOrigin = origin;
            InvalidateArrange();
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // Include negative positions in the scroll extent while leaving the child's VB Left and Top alone.
        foreach (var child in Children)
        {
            var origin = new Point(GetLeft(child), GetTop(child)) + scrollOrigin;
            child.Arrange(new Rect(origin, child.DesiredSize));
        }
        return finalSize;
    }

    internal MdiChildFrame? ActiveChild { get; private set; }
    internal bool Unloading { get; set; }

    internal void Add(MdiChildFrame child)
    {
        // Oracle PR #7076 fitted this size and the first three positions. Wrapping is reasoned.
        child.Place(this, CascadeBounds(ClientSize, created++));
        Children.Add(child);
    }

    private static Rect CascadeBounds(Size size, int index)
    {
        var k = (int)(size.Height / (3 * CascadeStep));
        var offset = index % (k + 1) * CascadeStep;
        return new Rect(offset, offset, Math.Max(0, size.Width - k * CascadeStep), Math.Max(0, size.Height - k * CascadeStep));
    }

    internal void ArrangeChildren(int mode)
    {
        const int cascade = 0, tileHorizontal = 1, tileVertical = 2, arrangeIcons = 3;
        if (mode is not (cascade or tileHorizontal or tileVertical or arrangeIcons))
            throw new VBRunTimeException(VBStandardError.InvalidProcedureCall);
        // #7850 excludes hidden children by design. SP6 measured the shown normal and minimized children.
        var shown = Children.OfType<MdiChildFrame>().Where(child => child.IsShown).ToArray();
        if (shown.Any(child => child.State == WindowState.Maximized))
            throw MDIFormRunRefusal.For("MDIForm.Arrange (maximized child)", 7850);
        var minimized = shown.Where(child => child.State == WindowState.Minimized).OrderBy(child => child.IconPlace).ToArray();
        if (mode == arrangeIcons)
        {
            // Three side by side stay as they are (measured). That a gap closes is reasoned.
            for (var place = 0; place < minimized.Length; place++)
                minimized[place].IconPlace = place;
            return;
        }

        // SP6 oracle, an-mdi-form-and-its-child-at-run-time.md, "Arrange": both go by which child is in front, a cascade from the last one and tiles from the active one.
        // The icons keep their places below the normal children.
        // They take the room there is without scroll bars, which go with it (measured).
        var size = new Size(Math.Round(Viewport.Width), Math.Max(0, Math.Round(Viewport.Height) - (minimized.Length == 0 ? 0 : minimized.Max(child => child.IconsHeight))));
        var normal = shown.Where(child => child.State == WindowState.Normal);
        var children = (mode == cascade ? normal.OrderBy(child => child.ZIndex) : normal.OrderByDescending(child => child.ZIndex)).ToArray();
        const double twips = VBScaleModeExtensions.PixelToTwips;
        for (var i = 0; i < children.Length; i++)
        {
            var child = children[i];
            // A preceding Resize handler can close, hide or minimize a child.
            if (child.Workspace != this || !child.IsShown || child.State != WindowState.Normal)
                continue;
            var bounds = mode == cascade ? CascadeBounds(size, i) : TileBounds(size, mode == tileHorizontal, i, children.Length);
            // One with a fixed border is only moved (measured).
            if (child.IsSizable)
                child.SetGeometry(bounds.X * twips, bounds.Y * twips, bounds.Width * twips, bounds.Height * twips);
            else
                child.SetGeometry(bounds.X * twips, bounds.Y * twips, null, null);
        }
    }

    // Down the first column, then the next. As many columns as the root of the number, or for vertical tiles as many rows, and the last columns take one more each until
    // all have a place (measured for one to five children, and reasoned from there on). What doesn't divide stays free at the far edge.
    private static Rect TileBounds(Size size, bool horizontal, int index, int count)
    {
        var root = (int)Math.Sqrt(count);
        var columns = horizontal ? root : count / root;
        var (rows, longer) = (count / columns, count % columns);
        var column = 0;
        for (; index >= RowsIn(column); column++)
            index -= RowsIn(column);
        var (width, height) = (Math.Floor(size.Width / columns), Math.Floor(size.Height / RowsIn(column)));
        return new Rect(column * width, index * height, width, height);

        int RowsIn(int which) => which >= columns - longer ? rows + 1 : rows;
    }

    internal void Activate(MdiChildFrame next)
    {
        if (Unloading || ReferenceEquals(ActiveChild, next))
            return;
        activationOrder.Remove(next);
        activationOrder.Add(next);
        next.ZIndex = ++zOrder;
        SwitchTo(next);
    }

    internal void ChildShown(MdiChildFrame child)
    {
        windowListOrder.Add(child);
        UpdateWindowList();
    }

    internal void ChildCaptionChanged(MdiChildFrame child)
    {
        if (windowListOrder.Contains(child))
            UpdateWindowList();
    }

    private void UpdateWindowList()
    {
        foreach (var list in windowListMenus)
            UpdateWindowList(list);
        foreach (var child in Children.OfType<MdiChildFrame>())
            foreach (var list in child.WindowListMenus)
                UpdateWindowList(list);
    }

    internal void UpdateWindowList(MdiWindowListMenu list) => list.Update(windowListOrder, ActiveChild);

    internal void ChildStateChanged(MdiChildFrame child)
    {
        minimizedOrder.Remove(child);
        if (child.State != WindowState.Minimized)
            return;
        // Beside the others at the bottom (measured), in the first place that's free.
        var taken = minimizedOrder.Select(frame => frame.IconPlace).ToHashSet();
        child.IconPlace = Enumerable.Range(0, taken.Count + 1).First(place => !taken.Contains(place));
        minimizedOrder.Add(child);
    }

    internal void Minimized(MdiChildFrame child)
    {
        child.ZIndex = 0;
        // Where no other is left the child minimized first is active, and if that's this one, it stays active (three measured, 2026-12-31).
        if (ReferenceEquals(ActiveChild, child) && (NextChild(child) ?? minimizedOrder.First(frame => frame.IsShown)) is var next && !ReferenceEquals(next, child))
            SwitchTo(next);
    }

    private MdiChildFrame? FirstMinimized(MdiChildFrame leaving) =>
        minimizedOrder.FirstOrDefault(frame => frame.IsShown && !ReferenceEquals(frame, leaving));

    internal void RemoveFromActivation(MdiChildFrame child, bool unloading)
    {
        // #7744 ua–ud measured that only unloading the child that owes Deactivate discards it.
        if (unloading && ReferenceEquals(pendingDeactivate, child))
            pendingDeactivate = null;
        activationOrder.Remove(child);
        var removed = windowListOrder.Remove(child);
        if (ReferenceEquals(ActiveChild, child))
        {
            var next = Unloading ? null : NextChild(child);
            // #7744 mn1–mo3: Hide falls back to the child minimized first, and so does Unload (measured 2026-12-25).
            if (next is null && !Unloading)
                next = FirstMinimized(child);
            if (!unloading && !Unloading && next is null)
                pendingDeactivate = child;
            SwitchTo(next, unloading);
        }
        else if (removed)
            UpdateWindowList();
    }

    internal void Detach(MdiChildFrame child)
    {
        if (ReferenceEquals(pendingDeactivate, child))
            pendingDeactivate = null;
        activationOrder.Remove(child);
        minimizedOrder.Remove(child);
        var removed = windowListOrder.Remove(child);
        if (ReferenceEquals(ActiveChild, child))
        {
            ActiveChild = null;
            UpdateMenuBar();
            removed = true;
        }
        if (removed)
            UpdateWindowList();
        Children.Remove(child);
        UpdateScrollBars();
    }

    private MdiChildFrame? NextChild(MdiChildFrame leaving) => activationOrder.LastOrDefault(child =>
        !ReferenceEquals(child, leaving) && child.IsShown && child.State != WindowState.Minimized);

    internal void ActivateAfterCancelledUnload(MdiChildFrame previous)
    {
        // If an earlier child was active and is already gone, use the normal child-unload handoff.
        if (ActiveChild is null && NextChild(previous) is { } next)
            Activate(next);
    }

    private void SwitchTo(MdiChildFrame? next, bool unloading = false)
    {
        var previous = ActiveChild;
        ActiveChild = next;
        previous?.SetActive(false);
        next?.SetActive(true);
        // #7254 measures the persistent swap, but doing it on activation is reasoned from the Windows MDI client.
        var index = next is null ? -1 : windowListOrder.IndexOf(next);
        const int ninth = MdiWindowListMenu.ChildLimit - 1;
        if (index > ninth)
            (windowListOrder[ninth], windowListOrder[index]) = (windowListOrder[index], windowListOrder[ninth]);
        UpdateWindowList();
        UpdateMenuBar();
        if (Unloading)
            return;
        // As from one form to another: a LostFocus that gives the focus back comes once the other child has it, and not in the middle.
        var events = (next ?? previous)?.Context.Events;
        using var together = events?.Together();
        using var posting = events?.PostingWithFocus();
        if (next is not null)
            UserControlFocus.Entering(next);
        Action? leaving = null;
        if (previous is not null && !unloading)
        {
            leaving = previous.BlurForAnotherChild();
            previous.Context.BlurForm();
            if (!ReferenceEquals(previous, pendingDeactivate))
            {
                if (!previous.IsShown && next is { State: WindowState.Normal })
                    previous.Context.ExecuteMdiDeactivateAfterHide();
                else
                    previous.Context.ExecuteFormEvent("Deactivate");
            }
        }
        if (next is not null)
        {
            var deferred = pendingDeactivate;
            pendingDeactivate = null;
            if (ReferenceEquals(deferred, next))
            {
                ParentForm.BlurControl();
                next.RestoreControlFocus();
                next.Context.FocusFormWithoutControl(raiseEvent: false);
                leaving?.Invoke();
                return;
            }
            deferred?.Context.ExecuteFormEvent("Deactivate");
            ParentForm.BlurControl();
            if (next.State != WindowState.Minimized)
                next.Context.EnterFirstControl();
            next.Context.ExecuteFormEvent("Activate");
            if (next.State != WindowState.Minimized)
                FocusChild(next);
        }
        leaving?.Invoke();
    }

    internal void FocusChild(MdiChildFrame child)
    {
        child.Context.FocusFirstControl();
        child.RestoreControlFocus();
        child.Context.FocusFormWithoutControl();
    }

    private void UpdateMenuBar()
    {
        var next = ActiveChild?.Menus ?? ownMenus;
        if (ReferenceEquals(displayedMenus, next))
            return;

        if (ParentForm.Context.MdiLayout?.HasRightPictureBox == true)
            MenuMembers.CheckRightBoxMenuChange(menuBar, menuBar.RowCount(source: next));
        menuBar.Close();
        MoveItems(menuBar, displayedMenus);
        MoveItems(next, menuBar);
        displayedMenus = next;

        // Swapping one visible row for another needs layout of the new items, with no change in client size.
        foreach (var item in menuBar.Items.OfType<Control>())
            menuBar.PrepareItem(item);
        MenuMembers.ChangeRows(menuBar);
    }

    private static void MoveItems(Menu from, Menu to)
    {
        var items = from.Items.ToArray();
        from.Items.Clear();
        foreach (var item in items)
            to.Items.Add(item);
    }
}
