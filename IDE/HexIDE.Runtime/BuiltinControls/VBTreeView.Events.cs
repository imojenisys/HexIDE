using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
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

    private async ValueTask SelectFromInput(TreeNode node, bool labelClick = false)
    {
        if (singleSel && labelClick)
        {
            var old = Nodes.SelectedItem;
            var ancestor = false;
            for (var parent = node.ParentNode; parent is not null; parent = parent.ParentNode)
                if (ReferenceEquals(parent, old)) ancestor = true;
            if (old is not null && !ReferenceEquals(old, node) && !ancestor && old.Expanded)
            {
                old.Expanded = false;
                await ControlTurns.HandlersDone(this);
            }
            if (node.Alive && !node.Expanded)
            {
                node.Expanded = true;
                await ControlTurns.HandlersDone(this);
            }
        }
        // The program's Collapse or Expand can have taken it away.
        if (!node.Alive) return;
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

    /// <summary>A mouse button on the tree, from its press until it's let go there, or the tree loses the pointer.</summary>
    private sealed class MousePress(Point at, bool ended)
    {
        internal Point At => at;
        internal bool Dragged;

        /// <summary>A box or a modal form has opened, and the tree won't hear of the release.</summary>
        internal bool Ended = ended;

        internal TreeNode? Label;
        internal TreeNode? Edit;
    }

    private MousePress? press;

    private void HandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (editor is not null && (ReferenceEquals(e.Source, editor)
            || e.Source is Visual source && editor.IsVisualAncestorOf(source))) return;
        CancelPendingLabelEdit();
        if (!ReferenceEquals(e.Source, this) || FocusMoves.IsPressRefused(this)) return;
        var point = e.GetCurrentPoint(this);
        if (point.Properties.PointerUpdateKind is not (PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed)) return;
        Focus(NavigationMethod.Pointer);
        e.Pointer.Capture(this);
        var secondPress = e.ClickCount % 2 == 0;
        var left = point.Properties.IsLeftButtonPressed;
        var mine = press = new MousePress(point.Position, FocusMoves.IsInputTaken(this));
        // After MouseDown, and on what's there once that is through (#9108).
        ControlTurns.Raise(this, () => PressAt(mine, left, secondPress));
    }

    private async ValueTask PressAt(MousePress mine, bool left, bool secondPress)
    {
        UpdateScroll();
        if (RowAt(mine.At) is not { } hit)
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
        var onLabel = HitsLabel(node, layout, position);
        if (secondPress)
        {
            if (onLabel && left && node.ChildNodes.Count > 0)
                node.Expanded = !node.Expanded;
            if (left || onLabel)
                this.ExecuteSub(ComponentBaseClass.DblClickEvent);
            return;
        }
        if (!onLabel) return;
        mine.Label = node;
        if (mine.Ended)
            await SelectFromInput(node, labelClick: true);
        else if (left && ReferenceEquals(Nodes.SelectedItem, node) && labelEdit == 0)
            mine.Edit = node;
    }

    private (TreeNode Node, int Depth, RowLayout Layout, Point Position)? RowAt(Point point)
    {
        var position = point - new Avalonia.Vector(ClientEdge, ClientEdge);
        if (position.X < 0 || position.Y < 0 || position.X >= ClientWidth
            || position.Y >= ClientHeight) return null;
        position += new Avalonia.Vector(horizontal.Value, vertical.Value * RowHeight);
        var row = (int)(position.Y / RowHeight);
        var rows = VisibleNodes().ToArray();
        if (row >= rows.Length) return null;
        var (node, depth) = rows[row];
        return (node, depth, LayoutRow(depth, row), position);
    }

    private bool HitsLabel(TreeNode node, RowLayout layout, Point position) =>
        layout.Picture.ContainsExclusive(position) || layout.Label.WithWidth(LabelWidth(node)).ContainsExclusive(position);

    internal Func<Action, TimeSpan, IDisposable> ScheduleLabelEdit { get; set; } =
        (action, delay) => Avalonia.Threading.DispatcherTimer.RunOnce(action, delay);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (press is { } mine) mine.Dragged |= MovedAway(mine, e.GetPosition(this));
    }

    // #9302 measured 2 pixels as a click and 6 as a drag. 4 is Windows' own distance for one.
    private bool MovedAway(MousePress mine, Point point)
    {
        var delta = point - mine.At;
        return Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) * (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1) >= 4;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        press = null;
    }

    // The release goes to the box, so the node is chosen without it, as where MouseDown has opened the box (#9108).
    void IHeldControl.LetGo()
    {
        if (press is not { } mine) return;
        press = null;
        mine.Ended = true;
        if (mine.Label is { } node)
            ControlTurns.Raise(this, () => SelectFromInput(node, labelClick: true));
    }

    // NodeClick comes when the button is let go, for the node under it then. MouseUp and Click follow only where it's the pressed one and hardly moved (measured, #9302).
    private void ReleaseMouse(PointerReleasedEventArgs e)
    {
        if (!AttachedEvents.OwnsThePointerEvent(this, e.Source)) return;
        var mine = press;
        press = null;
        if (AttachedEvents.IsPressHeld(this))
        {
            if (mine is not null) mine.Ended = true;
            return;
        }
        var at = e.GetPosition(this);
        var moved = mine is not null && (mine.Dragged || MovedAway(mine, at));
        var hit = mine is null ? null : AttachedEvents.ReleaseTarget(this, e);
        var elsewhere = mine is not null && !AttachedEvents.OwnsThePointerEvent(this, hit);
        var clicks = !e.Handled && !AttachedEvents.IsSecondPress(this);
        if (ReferenceEquals(e.Pointer.Captured, this))
            e.Pointer.Capture(null);
        ControlTurns.Raise(this, async () =>
        {
            if (elsewhere)
            {
                AttachedEvents.RaiseFormMouseUp(this, e, hit);
                return;
            }
            if (mine?.Label is { } pressed)
            {
                if (RowAt(at) is not { } target || !HitsLabel(target.Node, target.Layout, target.Position)) return;
                await SelectFromInput(target.Node, labelClick: true);
                if (moved || !ReferenceEquals(pressed, target.Node)) return;
            }
            AttachedEvents.RaiseMouse(this, e, ComponentBaseClass.MouseUpEvent);
            if (clicks) this.ExecuteSub(ComponentBaseClass.ClickEvent);
            if (mine?.Edit is { } edit) EditOnceReleased(edit);
        });
    }

    private void EditOnceReleased(TreeNode node) =>
        pendingLabelEdit = ScheduleLabelEdit(async () =>
        {
            pendingLabelEdit = null;
            if (IsFocused && labelEdit == 0 && editor is null && ReferenceEquals(Nodes.SelectedItem, node))
                await StartLabelEditAsync();
        }, Application.Current!.PlatformSettings!.GetDoubleTapTime(PointerType.Mouse));

    private readonly KeyboardPrefixSearch keySearch = new(spaceBegins: true);

    private void BeforeKeyDown(Key key)
    {
        CancelPendingLabelEdit();
        if (key == Key.Enter)
            ToggleSelectedNode();
    }

    /// <summary>What Enter does here, also where a Default button is clicked by it (measured, #9305).</summary>
    internal void ToggleSelectedNode()
    {
        CancelPendingLabelEdit();
        if (Nodes.SelectedItem is { } node)
            node.Expanded = !node.Expanded;
    }

    // From the node that is selected once KeyDown is through (#9108).
    private async ValueTask MoveFromKey(Key key, KeyModifiers modifiers)
    {
        if (Nodes.SelectedItem is not { } node || key == Key.Down && modifiers == KeyModifiers.Control)
            return;
        switch (key)
        {
            case Key.Home:
                if (Nodes.Roots.FirstOrDefault() is { } first) await SelectFromInput(first);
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
                if (at >= 0 && target != at) await SelectFromInput(visible[target]);
                break;
            case Key.Right:
                if (node.ChildNodes.Count == 0) break;
                if (!node.Expanded) node.Expanded = true;
                else if (node.Child is { } child) await SelectFromInput(child);
                break;
            case Key.Left:
                if (node.Expanded) node.Expanded = false;
                else if (node.Parent is { } parent) await SelectFromInput(parent);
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

    private async ValueTask TypeFromKey(int ascii, KeyModifiers modifiers, long timestamp)
    {
        var visible = VisibleNodes().Select(row => row.Node).ToArray();
        var selected = Nodes.SelectedItem;
        if (keySearch.Match(TextBoxKeyEvents.ReplacementText(ascii), timestamp, visible, selected, node => node.Text) is { } match && !ReferenceEquals(match, selected))
            await SelectFromInput(match);
    }
}
