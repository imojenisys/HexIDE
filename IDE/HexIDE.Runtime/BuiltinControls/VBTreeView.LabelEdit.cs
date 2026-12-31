using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.Documents;
using Avalonia.LogicalTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Components.InBox;

namespace HexIDE.Runtime.BuiltinControls;

internal sealed partial class VBTreeView
{
    private LabelEditor? editor;
    private TreeNode? editingNode;
    private System.IDisposable? pendingLabelEdit;

    internal bool IsEditingLabel => editor?.IsKeyboardFocusWithin == true;
    internal bool HasLabelEdit => editor is { IsOpen: true };

    private void CancelPendingLabelEdit()
    {
        pendingLabelEdit?.Dispose();
        pendingLabelEdit = null;
        if (press is { } held) held.Edit = null;
    }

    protected override void OnLostFocus(Avalonia.Input.FocusChangedEventArgs e)
    {
        CancelPendingLabelEdit();
        base.OnLostFocus(e);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelPendingLabelEdit();
        base.OnDetachedFromVisualTree(e);
    }

    internal async Task StartLabelEditAsync()
    {
        CancelPendingLabelEdit();
        // One that's open ends first, and its text is taken (measured, #9337). Its handler can have begun another, and then that's the one.
        await FinishLabelEdit();
        if (editor is not null || Nodes.SelectedItem is not { } node) return;
        _ = LabelBounds(node);
        var pending = new LabelEditor(this, node.Text, async text =>
        {
            var args = new[] { new Vb6Value((short)0), new Vb6Value(text) };
            await RaiseEditAsync("AfterLabelEdit", args);
            return Cancelled(args[0]) ? null : InBoxValues.Text(args[1]);
        }, text =>
        {
            if (node.Alive)
                node.Text = text;
        }, () =>
        {
            if (editor is { } current) labelHost.Children.Remove(current);
            editor = null;
            editingNode = null;
        });
        editor = pending;
        labelHost.Children.Add(pending);
        try
        {
            var before = new[] { new Vb6Value((short)0) };
            await RaiseEditAsync("BeforeLabelEdit", before);
            if (Cancelled(before[0]) || !pending.CanOpen || !node.Alive)
                return;
            var bounds = LabelBounds(node);
            editingNode = node;
            ApplyEditorFont(pending, node);
            // An unfocused TreeView can edit before taking VB focus. Enter subsequently gives it the focus (#9306).
            var deferOwnerFocus = !IsKeyboardFocusWithin && FocusMoves.ViewOf(this)?.Context.Program is not null;
            pending.Open(bounds, 2, deferOwnerFocus);
        }
        finally
        {
            if (ReferenceEquals(editor, pending) && !pending.IsOpen)
                pending.Discard();
        }
    }

    internal Task FinishLabelEdit(bool validate = false) =>
        editor?.FinishNow(validate: validate ? () => FocusMoves.ValidateBeforeDisablingEditor(this) : null) ?? Task.CompletedTask;

    /// <summary>Ends the edit before a node goes, whichever that is, or before all go. The text is kept where the edited one stays (measured, #9337).</summary>
    internal Task FinishLabelEditBefore(TreeNode? removed)
    {
        var stays = removed is not null;
        for (var node = editingNode; node is not null && stays; node = node.ParentNode)
            stays = node != removed;
        return editor?.FinishNow(keepText: stays) ?? Task.CompletedTask;
    }

    /// <summary>
    /// AfterLabelEdit can begin another edit. On a node that has gone since, that ends without a word, where VB6 leaves a box that belongs to nothing. Any other goes along with its node.
    /// </summary>
    internal void AfterNodesWent()
    {
        if (editor is not { } current || editingNode is not { } node)
            return;
        if (!node.Alive)
            current.Discard();
        else if (TryLabelBounds(node) is { } bounds)
            current.MoveTo(bounds);
    }

    private void UpdateLabelEditorFont()
    {
        if (editor is not { } current || editingNode is not { } node)
            return;
        ApplyEditorFont(current, node);
        EnsureNodeVisible(node);
        if (TryLabelBounds(node) is { } bounds)
            current.MoveTo(bounds);
    }

    private void ApplyEditorFont(LabelEditor target, TreeNode node)
    {
        var font = NodeFont(node);
        var typeface = NodeTypeface(font);
        target.FontFamily = typeface.FontFamily;
        target.FontSize = NodeFontSize(font);
        target.FontStyle = typeface.Style;
        target.FontWeight = typeface.Weight;
        Inline.SetTextDecorations(target, FontDecorationDrawing.For(font));
    }

    // Positioning an invisible selected node has not been measured.
    private Rect LabelBounds(TreeNode node) => TryLabelBounds(node) ?? throw new System.NotImplementedException();

    private Rect? TryLabelBounds(TreeNode node)
    {
        var row = 0;
        foreach (var (visible, depth) in VisibleNodes())
        {
            if (ReferenceEquals(visible, node))
            {
                if (row >= GetVisibleCount()) return null;
                return LayoutRow(depth, row).Label.Translate(
                    new Vector(ClientEdge - horizontal.Value, ClientEdge - vertical.Value * RowHeight));
            }
            row++;
        }
        return null;
    }

    private static bool Cancelled(Vb6Value value) =>
        System.Convert.ToDouble(value.Value, CultureInfo.InvariantCulture) != 0;

    private async Task RaiseEditAsync(string name, Vb6Value[] arguments)
    {
        var root = ControlEvents.DeclaringRoot(this) ?? this.FindLogicalAncestorOfType<IModuleExecutionRoot>();
        var handlers = ControlEvents.Handlers(this, root, name);
        if (handlers.Count > 1 && ControlEvents.ContextOf(root) is { } context)
        {
            await context.RunEditEvent(handlers[0].Name,
                () => ControlEvents.Invoke(handlers, VBProps.GetIndex(this), arguments, writableFrom: 0));
            return;
        }
        foreach (var handler in handlers)
        {
            var indexed = handler.Own && VBProps.GetIndex(this) is { };
            var args = new System.Collections.Generic.List<Vb6Value>();
            if (indexed) args.Add(new Vb6Value(VBProps.GetIndex(this)!.Value));
            args.AddRange(arguments);
            await handler.Root.ExecuteEditEventAsync(handler.Name, args);
            for (var i = 0; i < arguments.Length; i++) arguments[i] = args[i + (indexed ? 1 : 0)];
        }
    }
}
