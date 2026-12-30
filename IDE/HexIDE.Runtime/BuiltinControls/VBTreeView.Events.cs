using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

internal sealed partial class VBTreeView
{
    static VBTreeView()
    {
        // Expansion precedes DblClick, so the control raises it after toggling the node.
        AttachedEvents.AttachMouse<VBTreeView>((tree, e) => tree.ReleaseMouse(e),
            AttachedEvents.DblClick.InPlaceOfMouseDown, raiseDoubleClick: false);
        AttachedEvents.AttachFocusEvents<VBTreeView>();
    }

    private void Raise(string name, params Vb6Value[] arguments)
    {
        foreach (var handler in ControlEvents.Handlers(this, this.FindLogicalAncestorOfType<IModuleExecutionRoot>(), name))
        {
            var args = new List<Vb6Value>();
            if (handler.Own && VBProps.GetIndex(this) is { } index) args.Add(new(index));
            args.AddRange(arguments);
            handler.Root.ExecuteSub(handler.Name, args);
        }
    }

    private void SelectFromInput(TreeNode node, bool labelClick = false)
    {
        if (singleSel && labelClick)
        {
            var old = Nodes.SelectedItem;
            var ancestor = false;
            for (var parent = node.ParentNode; parent is not null; parent = parent.ParentNode)
                if (ReferenceEquals(parent, old)) ancestor = true;
            if (old is not null && !ReferenceEquals(old, node) && !ancestor && old.Expanded)
                old.Expanded = false;
            if (!node.Expanded) node.Expanded = true;
        }
        Nodes.SelectedItem = node;
        Raise("NodeClick", new Vb6Value(node));
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (e.NavigationMethod != NavigationMethod.Pointer && Nodes.SelectedItem is null && Nodes.Roots.FirstOrDefault() is { } first)
        {
            var top = vertical.Value;
            Nodes.SelectedItem = first;
            vertical.Value = top;
        }
    }

    private IEnumerable<(TreeNode Node, int Depth)> VisibleNodes()
    {
        foreach (var root in Nodes.Roots)
            foreach (var row in Descend(root, 0)) yield return row;

        static IEnumerable<(TreeNode, int)> Descend(TreeNode node, int depth)
        {
            yield return (node, depth);
            if (node.Expanded)
                foreach (var child in node.ChildNodes)
                    foreach (var row in Descend(child, depth + 1)) yield return row;
        }
    }

    private Point? pressAt;
    private TreeNode? pressedLabel;
    private bool dragged;

    private void HandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (editor is not null && (ReferenceEquals(e.Source, editor)
            || e.Source is Visual source && editor.IsVisualAncestorOf(source))) return;
        CancelPendingLabelEdit();
        if (!ReferenceEquals(e.Source, this) || AttachedEvents.IsPressHeld(this)) return;
        UpdateScroll();
        var point = e.GetCurrentPoint(this);
        if (point.Properties.PointerUpdateKind is not (PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed)) return;
        var selected = Nodes.SelectedItem;
        Focus(NavigationMethod.Pointer);
        e.Pointer.Capture(this);
        pressAt = point.Position;
        pressedLabel = null;
        dragged = false;
        var left = point.Properties.IsLeftButtonPressed;
        var secondPress = e.ClickCount % 2 == 0;
        if (RowAt(point.Position) is not { } hit)
        {
            if (secondPress && left) this.ExecuteSub(ComponentBaseClass.DblClickEvent);
            return;
        }
        var (node, depth, layout, position) = hit;
        if (left && (depth > 0 || lineStyle == 1) && (style & 2) != 0 && node.ChildNodes.Count > 0
            && position.X >= layout.Start - layout.Step && position.X < layout.Start)
        {
            node.Expanded = !node.Expanded;
            return;
        }
        if (left && layout.Box.Width > 0 && layout.Box.Contains(position))
        {
            node.Checked = !node.Checked;
            Raise("NodeCheck", new Vb6Value(node));
            return;
        }
        var labelHit = HitsLabel(node, layout, position);
        if (secondPress)
        {
            if (labelHit && left && node.ChildNodes.Count > 0)
                node.Expanded = !node.Expanded;
            if (left || labelHit)
                this.ExecuteSub(ComponentBaseClass.DblClickEvent);
            return;
        }
        if (!labelHit) return;
        pressedLabel = node;
        if (left && ReferenceEquals(selected, node) && labelEdit == 0) editOnRelease = node;
    }

    private (TreeNode Node, int Depth, RowLayout Layout, Point Position)? RowAt(Point point)
    {
        var position = point - new Vector(ClientEdge, ClientEdge);
        if (position.X < 0 || position.Y < 0 || position.X >= ClientWidth
            || position.Y >= ClientHeight) return null;
        position += new Vector(horizontal.Value, vertical.Value * RowHeight);
        var row = (int)(position.Y / RowHeight);
        var rows = VisibleNodes().ToArray();
        if (row >= rows.Length) return null;
        var (node, depth) = rows[row];
        return (node, depth, LayoutRow(depth, row), position);
    }

    private static bool HitsLabel(TreeNode node, RowLayout layout, Point position)
    {
        var text = new FormattedText(node.Text, CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal,
                node.Bold ? FontWeight.Bold : FontWeight.Normal), 13, Brushes.Black);
        var label = layout.Label.WithWidth(text.Width + 4);
        return layout.Picture.ContainsExclusive(position) || label.ContainsExclusive(position);
    }

    internal Func<Action, TimeSpan, IDisposable> ScheduleLabelEdit { get; set; } =
        (action, delay) => Avalonia.Threading.DispatcherTimer.RunOnce(action, delay);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        dragged |= MovedAway(e.GetPosition(this));
    }

    // #9302 measured 2 pixels as a click and 6 as a drag. Use the issue's 4-pixel threshold.
    private bool MovedAway(Point point)
    {
        if (pressAt is not { } start) return false;
        var delta = point - start;
        return Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) * (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1) >= 4;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        pressAt = null;
        pressedLabel = editOnRelease = null;
    }

    private void ReleaseMouse(PointerReleasedEventArgs e)
    {
        if (!AttachedEvents.OwnsThePointerEvent(this, e.Source) || AttachedEvents.IsPressHeld(this))
            return;
        var point = e.GetPosition(this);
        var shortMove = !dragged && !MovedAway(point);
        var pressed = pressedLabel;
        var edit = editOnRelease;
        var tracked = pressAt is not null;
        pressAt = null;
        pressedLabel = editOnRelease = null;
        dragged = false;
        if (ReferenceEquals(e.Pointer.Captured, this))
            e.Pointer.Capture(null);
        if (tracked)
        {
            var hit = AttachedEvents.ReleaseTarget(this, e);
            if (!AttachedEvents.OwnsThePointerEvent(this, hit))
            {
                AttachedEvents.RaiseFormMouseUp(this, e, hit);
                return;
            }
            if (pressed is not null)
            {
                if (RowAt(point) is not { } target || !HitsLabel(target.Node, target.Layout, target.Position))
                    return;
                SelectFromInput(target.Node, labelClick: true);
                if (!shortMove || !ReferenceEquals(pressed, target.Node))
                    return;
            }
        }
        AttachedEvents.RaiseMouse(this, e, ComponentBaseClass.MouseUpEvent);
        if (!e.Handled && !AttachedEvents.IsSecondPress(this))
            this.ExecuteSub(ComponentBaseClass.ClickEvent);
        if (edit is { } node && e.InitialPressMouseButton == MouseButton.Left)
        {
            pendingLabelEdit = ScheduleLabelEdit(async () =>
            {
                pendingLabelEdit = null;
                if (IsFocused && labelEdit == 0 && editor is null && ReferenceEquals(Nodes.SelectedItem, node))
                    await StartLabelEditAsync();
            }, Application.Current!.PlatformSettings!.GetDoubleTapTime(PointerType.Mouse));
        }
    }

    private readonly KeyboardPrefixSearch keySearch = new(spaceBegins: true);

    private void BeforeKeyDown(Key key)
    {
        CancelPendingLabelEdit();
        if (key == Key.Enter && Nodes.SelectedItem is { } node)
            node.Expanded = !node.Expanded;
    }

    private void MoveFromKey(Key key, KeyModifiers modifiers)
    {
        if (Nodes.SelectedItem is not { } node || key == Key.Down && modifiers == KeyModifiers.Control)
            return;
        switch (key)
        {
            case Key.Home:
                if (Nodes.Roots.FirstOrDefault() is { } first) SelectFromInput(first);
                break;
            case Key.Up:
            case Key.End:
            case Key.PageDown:
            case Key.PageUp:
            case Key.Down:
                var visible = VisibleNodes().Select(r => r.Node).ToList();
                var at = visible.IndexOf(node);
                var page = Math.Max(0, (int)GetVisibleCount() - 1);
                var target = key switch
                {
                    Key.Up => at - 1,
                    Key.End => visible.Count - 1,
                    Key.PageDown => at < vertical.Value + page ? (int)vertical.Value + page : at + page,
                    Key.PageUp => at > vertical.Value ? (int)vertical.Value : at - page,
                    _ => at + 1,
                };
                target = Math.Clamp(target, 0, visible.Count - 1);
                if (at >= 0 && target != at) SelectFromInput(visible[target]);
                break;
            case Key.Right:
                if (node.ChildNodes.Count == 0) break;
                if (!node.Expanded) node.Expanded = true;
                else if (node.Child is { } child) SelectFromInput(child);
                break;
            case Key.Left:
                if (node.Expanded) node.Expanded = false;
                else if (node.Parent is { } parent) SelectFromInput(parent);
                break;
            case Key.Add:
            case Key.Multiply: node.Expanded = true; break;
            case Key.Subtract: node.Expanded = false; break;
            case Key.Space when Nodes.Checkboxes:
                node.Checked = !node.Checked;
                Raise("NodeCheck", new Vb6Value(node));
                break;
        }
    }

    private void TypeFromKey(int ascii, KeyModifiers modifiers, long timestamp)
    {
        var visible = VisibleNodes().Select(row => row.Node).ToArray();
        var selected = Nodes.SelectedItem;
        if (keySearch.Match(TextBoxKeyEvents.ReplacementText(ascii), timestamp, visible, selected, node => node.Text) is { } match && !ReferenceEquals(match, selected))
            SelectFromInput(match);
    }
}
