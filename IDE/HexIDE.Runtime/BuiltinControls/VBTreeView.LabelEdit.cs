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
    private TreeNode? editOnRelease;
    private System.IDisposable? pendingLabelEdit;
    private bool startingLabelEdit;
    private bool raisingAfterLabelEdit;

    internal bool IsEditingLabel => editor is not null;

    private void CancelPendingLabelEdit()
    {
        pendingLabelEdit?.Dispose();
        pendingLabelEdit = null;
        editOnRelease = null;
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
        if (startingLabelEdit || raisingAfterLabelEdit) return;
        await FinishLabelEdit();
        if (editor is not null || Nodes.SelectedItem is not { } node) return;
        _ = LabelBounds(node);
        var pending = new LabelEditor(this, node.Text, async text =>
        {
            var args = new[] { new Vb6Value((short)0), new Vb6Value(text) };
            raisingAfterLabelEdit = true;
            try { await RaiseEditAsync("AfterLabelEdit", args); }
            finally { raisingAfterLabelEdit = false; }
            return Cancelled(args[0]) ? null : InBoxValues.Text(args[1]);
        }, text =>
        {
            if (node.Alive) node.Text = text;
        }, () =>
        {
            if (editor is { } current)
            {
                if (current.IsKeyboardFocusWithin) Focus();
                labelHost.Children.Remove(current);
            }
            editor = null;
            editingNode = null;
        });
        editor = pending;
        labelHost.Children.Add(pending);
        var before = new[] { new Vb6Value((short)0) };
        startingLabelEdit = true;
        try { await RaiseEditAsync("BeforeLabelEdit", before); }
        catch
        {
            await pending.FinishAsync(discard: true);
            throw;
        }
        finally { startingLabelEdit = false; }
        if (editor != pending) return;
        if (Cancelled(before[0]) || !node.Alive)
        {
            await pending.FinishAsync(discard: true);
            return;
        }
        var bounds = LabelBounds(node);
        editingNode = node;
        ApplyEditorFont(pending, node);
        pending.Open(bounds, 2);
    }

    internal Task FinishLabelEdit(bool keepText = true, bool validate = false) =>
        editor?.FinishAsync(keepText: keepText, validate: validate ? () => FocusMoves.ValidateBeforeDisablingEditor(this) : null)
        ?? Task.CompletedTask;

    internal Task FinishLabelEditForRemoval(TreeNode removed)
    {
        for (var node = editingNode; node is not null; node = node.ParentNode)
            if (node == removed)
                return FinishLabelEdit(keepText: false);
        return Task.CompletedTask;
    }

    internal void RepositionLabelEditor()
    {
        if (editor is { } current && editingNode is { } node && TryLabelBounds(node) is { } bounds)
            current.MoveTo(bounds);
    }

    private void UpdateLabelEditorFont()
    {
        if (editor is not { } current || editingNode is not { } node)
            return;
        ApplyEditorFont(current, node);
        EnsureNodeVisible(node);
        RepositionLabelEditor();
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
        foreach (var handler in ControlEvents.Handlers(this, this.FindLogicalAncestorOfType<IModuleExecutionRoot>(), name))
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
