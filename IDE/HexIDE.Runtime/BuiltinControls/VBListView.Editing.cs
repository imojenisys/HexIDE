using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    // Keep the scrollbars as siblings of a permanent host when the editor opens and closes.
    private readonly Decorator labelHost = new();
    private TextBox? labelEditor;
    private ListViewItem? editingItem;
    private string originalLabel = "";
    private Rect editorBounds;
    private DispatcherTimer? labelTimer;
    private bool startingLabelEdit;
    private bool endingLabelEdit;

    internal bool IsEditingLabel => labelEditor is not null;

    private sealed class EventArgument(Vb6Value value, Vb6Value.ValueType type, bool writable = true) : IByRefTarget
    {
        public Vb6Value.ValueType? DeclaredType => type;
        public bool IsVariant => false;
        public Vb6Value Read() => value;
        public void Write(Vb6Value next)
        {
            if (!writable)
                throw new NotImplementedException("ListView event argument mutation is unmeasured (#1085)");
            value = next;
        }
    }

    private async Task<bool> LabelEvent(string name, string? text = null)
    {
        var cancel = new EventArgument(new Vb6Value(0), Vb6Value.ValueType.Integer);
        foreach (var handler in ControlEvents.Handlers(this, this.FindLogicalAncestorOfType<IModuleExecutionRoot>(), name))
        {
            var args = new List<CallArg>();
            if (handler.Own && VBProps.GetIndex(this) is { } index)
                args.Add(new(new Vb6Value(index), null));
            args.Add(new(cancel.Read(), null, cancel));
            if (text is not null)
                args.Add(new(new Vb6Value(text), null, new EventArgument(new Vb6Value(text), Vb6Value.ValueType.String, false)));
            await handler.Root.ExecuteControlEventAsync(handler.Name, args);
        }
        return Convert.ToInt32(cancel.Read().Value, System.Globalization.CultureInfo.InvariantCulture) != 0;
    }

    internal async Task StartLabelEdit()
    {
        labelTimer?.Stop();
        if (startingLabelEdit || endingLabelEdit)
            return;
        await FinishLabelEdit();
        if (SelectedItem is not { } item || !Items.Entries.Contains(item))
            return;
        startingLabelEdit = true;
        try
        {
            if (await LabelEvent("BeforeLabelEdit") || !Items.Entries.Contains(item))
                return;
        }
        finally { startingLabelEdit = false; }
        EnsureItemVisible(item);
        editingItem = item;
        originalLabel = item.Caption;
        labelEditor = new TextBox
        {
            Text = originalLabel, AcceptsReturn = false,
            FontFamily = DrawnTypeface().FontFamily, FontSize = DrawnFontSize,
            FontWeight = DrawnTypeface().Weight, FontStyle = DrawnTypeface().Style,
        };
        if (Number("View") == 3)
        {
            // Report-view edit box before/after typing, measured in the ListView oracle (#2729).
            labelEditor.Padding = new Thickness(0);
            labelEditor.BorderThickness = new Thickness(1);
            labelEditor.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center;
            labelEditor.Height = 17 + FontHeightGrowth;
            labelEditor.TextChanged += (sender, _) =>
            {
                var editor = (TextBox)sender!;
                if (editor.Text != originalLabel)
                    editor.Height = 21 + FontHeightGrowth;
            };
        }
        UpdateLabelEditorFont();
        ScrollViewer.SetHorizontalScrollBarVisibility(labelEditor, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(labelEditor, ScrollBarVisibility.Disabled);
        labelEditor.AddHandler(KeyDownEvent, (_, e) =>
        {
            // Editing keys belong to the child, including Enter/Escape, never to the ListView.
            if (e.Key is Key.Enter or Key.Escape)
            {
                e.Handled = true;
                DispatchMouse(() => FinishLabelEdit(e.Key == Key.Enter));
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        labelHost.Child = labelEditor;
        InvalidateMeasure();
        labelEditor.Focus();
        labelEditor.SelectAll();
    }

    private void UpdateLabelEditorFont()
    {
        if (labelEditor is { } editor)
        {
            editor.FontFamily = DrawnTypeface().FontFamily;
            editor.FontSize = DrawnFontSize;
            editor.FontWeight = DrawnTypeface().Weight;
            editor.FontStyle = DrawnTypeface().Style;
            Avalonia.Controls.Documents.Inline.SetTextDecorations(editor, LabelTextDecorations);
            if (Number("View") == 3)
                editor.Height = (editor.Text == originalLabel ? 17 : 21) + FontHeightGrowth;
        }
        InvalidateMeasure();
        UpdateScrollExtent();
    }

    internal Task FinishLabelEditForRemoval(ListViewItem item) => ReferenceEquals(editingItem, item)
        ? FinishLabelEdit(keepText: false) : Task.CompletedTask;

    internal async Task FinishLabelEdit(bool commit = true, bool keepText = true, bool validate = false)
    {
        if (endingLabelEdit || labelEditor is not { } editor || editingItem is not { } item)
            return;
        endingLabelEdit = true;
        try
        {
            if (validate)
                await FocusMoves.ValidateBeforeDisablingEditor(this);
            if (!ReferenceEquals(labelEditor, editor))
                return;
            var text = editor.Text ?? "";
            var changed = text != originalLabel;
            CloseLabelEditor();
            if (commit && changed && !await LabelEvent("AfterLabelEdit", text) && keepText && Items.Entries.Contains(item))
                ((ICSharpPropertyBag)item).TrySetProperty("Text", new Vb6Value(text));
        }
        finally { endingLabelEdit = false; }
    }

    private void CloseLabelEditor()
    {
        if (labelEditor is not { } editor)
            return;
        // The list has the focus before its box goes, so that it neither loses nor gets it (measured, #8035).
        if (editor.IsKeyboardFocusWithin)
            Focus();
        labelHost.Child = null;
        labelEditor = null;
        editingItem = null;
        InvalidateVisual();
    }

    private void ScheduleLabelEdit(ListViewItem item)
    {
        labelTimer?.Stop();
        labelTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        labelTimer.Tick += (_, _) =>
        {
            labelTimer.Stop();
            if (ReferenceEquals(SelectedItem, item) && IsFocused)
                DispatchMouse(StartLabelEdit);
        };
        labelTimer.Start();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        labelHost.Measure(Size.Infinity);
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var viewport = GetViewport(finalSize);
        ArrangeScrollBars(viewport);
        var editorVisible = true;
        if (editingItem is { } item)
        {
            var cell = ItemCells(viewport).FirstOrDefault(entry => ReferenceEquals(entry.Item, item)).Cell;
            editorVisible = cell.Height > 0 || Columns.Entries.Count == 0;
            editorBounds = ItemLabel(item, cell);
            if (Checkboxes)
                editorBounds = new Rect(editorBounds.X + 16, editorBounds.Y, Math.Max(0, editorBounds.Width - 16), editorBounds.Height);
        }
        if (labelEditor is { } editor)
        {
            var centered = SmallIconSize is not null && Number("View") is 2 or 3;
            var height = centered ? editor.DesiredSize.Height : Math.Max(editor.DesiredSize.Height, editorBounds.Height);
            var position = centered ? new Point(editorBounds.X, editorBounds.Center.Y - height / 2) : editorBounds.Position;
            var bounds = new Rect(position, new Size(Math.Max(editor.DesiredSize.Width, editorBounds.Width), height));
            labelHost.Arrange(bounds);
            var arranged = editor.Bounds.Translate(new Vector(labelHost.Bounds.X, labelHost.Bounds.Y));
            editor.Clip = new Avalonia.Media.RectangleGeometry(editorVisible
                ? arranged.Intersect(viewport.Rows).Translate(new Vector(-arranged.X, -arranged.Y))
                : default);
        }
        return finalSize;
    }
}
