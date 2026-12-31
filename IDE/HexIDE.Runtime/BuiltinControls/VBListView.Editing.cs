using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    // Keep the scrollbars as siblings of a permanent host when the editor opens and closes.
    private readonly Decorator labelHost = new();
    private LabelEditor? labelEditor;
    private ListViewItem? editingItem;
    private DispatcherTimer? labelTimer;
    private bool raisingAfterLabelEdit;

    internal bool IsEditingLabel => labelEditor?.IsKeyboardFocusWithin == true;
    internal bool HasLabelEdit => labelEditor is { IsOpen: true };

    private sealed class EventArgument(Vb6Value value, Vb6Value.ValueType type) : IByRefTarget
    {
        public Vb6Value.ValueType? DeclaredType => type;
        public bool IsVariant => false;
        public Vb6Value Read() => value;
        public void Write(Vb6Value next) => value = next;
    }

    private async Task<(bool Cancelled, string? Text)> LabelEvent(string name, string? text = null)
    {
        var cancel = new EventArgument(new Vb6Value(0), Vb6Value.ValueType.Integer);
        var replacement = text is null ? null : new EventArgument(new Vb6Value(text), Vb6Value.ValueType.String);
        foreach (var handler in ControlEvents.Handlers(this, this.FindLogicalAncestorOfType<IModuleExecutionRoot>(), name))
        {
            var args = new List<CallArg>();
            if (handler.Own && VBProps.GetIndex(this) is { } index)
                args.Add(new(new Vb6Value(index), null));
            args.Add(new(cancel.Read(), null, cancel));
            if (replacement is not null)
                args.Add(new(replacement.Read(), null, replacement));
            await handler.Root.ExecuteControlEventAsync(handler.Name, args);
        }
        return (Convert.ToInt32(cancel.Read().Value, CultureInfo.InvariantCulture) != 0,
            replacement is null ? null : InBoxValues.Text(replacement.Read()));
    }

    internal async Task StartLabelEdit()
    {
        labelTimer?.Stop();
        // Inside its own AfterLabelEdit it does nothing, unlike a TreeView's (measured, #9337).
        if (raisingAfterLabelEdit)
            return;
        // One that's open ends first, and its text is taken (measured, #9337).
        await FinishLabelEdit();
        if (!IsKeyboardFocusWithin || labelEditor is not null || SelectedItem is not { } item || !Items.Entries.Contains(item))
            return;

        var original = item.Caption;
        var pending = new LabelEditor(this, original, async text =>
        {
            raisingAfterLabelEdit = true;
            try
            {
                var result = await LabelEvent("AfterLabelEdit", text);
                return result.Cancelled ? null : result.Text;
            }
            finally { raisingAfterLabelEdit = false; }
        }, text =>
        {
            if (Items.Entries.Contains(item))
                ((ICSharpPropertyBag)item).TrySetProperty("Text", new Vb6Value(text));
        }, () =>
        {
            labelHost.Child = null;
            labelEditor = null;
            editingItem = null;
            InvalidateVisual();
        });
        labelEditor = pending;
        labelHost.Child = pending;
        try
        {
            if ((await LabelEvent("BeforeLabelEdit")).Cancelled
                || !pending.CanOpen || !IsKeyboardFocusWithin || !Items.Entries.Contains(item))
                return;

            EnsureItemVisible(item);
            editingItem = item;
            pending.Width = double.NaN;
            pending.ClearValue(TextBox.BackgroundProperty);
            pending.ClearValue(TextBox.ForegroundProperty);
            pending.ClearValue(TextBox.BorderBrushProperty);
            pending.ClearValue(TextBox.BorderThicknessProperty);
            pending.ClearValue(TextBox.PaddingProperty);
            ScrollViewer.SetHorizontalScrollBarVisibility(pending, ScrollBarVisibility.Disabled);
            if (Number("View") == 3)
            {
                // Report-view edit box before/after typing, measured in the ListView oracle (#2729).
                pending.Padding = new Thickness(0);
                pending.BorderThickness = new Thickness(1);
                pending.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center;
                pending.PropertyChanged += (_, change) =>
                {
                    if (change.Property == TextBox.TextProperty && pending.Text != original)
                        pending.Height = 21 + FontHeightGrowth;
                };
            }
            else
            {
                var icon = Number("View") == 0;
                pending.Padding = new Thickness(icon ? 1 : 0, 0);
                if (!icon)
                    pending.BorderThickness = new Thickness(1);
                pending.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center;
            }
            UpdateLabelEditorFont();
            pending.Open();
        }
        finally
        {
            if (ReferenceEquals(labelEditor, pending) && !pending.IsOpen)
                pending.Discard();
        }
    }

    internal Task FinishLabelEdit(bool validate = false) =>
        labelEditor?.FinishNow(validate: validate ? () => AvaloniaInterop.FocusMoves.ValidateBeforeDisablingEditor(this) : null) ?? Task.CompletedTask;

    /// <summary>Ends the edit before an item goes, whichever that is, or before all go. The text is kept where the edited one stays (measured, #9337).</summary>
    internal Task FinishLabelEditBefore(ListViewItem? removed) =>
        labelEditor?.FinishNow(keepText: removed is not null && !ReferenceEquals(editingItem, removed)) ?? Task.CompletedTask;

    private void UpdateLabelEditorFont()
    {
        if (labelEditor is { } editor && editingItem is not null)
        {
            editor.FontFamily = DrawnTypeface().FontFamily;
            editor.FontSize = DrawnFontSize;
            editor.FontWeight = DrawnTypeface().Weight;
            editor.FontStyle = DrawnTypeface().Style;
            Avalonia.Controls.Documents.Inline.SetTextDecorations(editor, LabelTextDecorations);
            editor.Height = Number("View") switch
            {
                3 => (editor.TextHasChanged ? 21 : 17) + FontHeightGrowth,
                0 => EditorLineHeight(editor),
                _ => FontPixelHeight + 4,
            };
        }
        InvalidateMeasure();
        UpdateScrollExtent();
    }

    private static double EditorLineHeight(TextBox editor)
    {
        var text = new FormattedText("Mg", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(editor.FontFamily, editor.FontStyle, editor.FontWeight), editor.FontSize, Brushes.Black);
        var border = editor.BorderThickness;
        return text.Height + border.Top + border.Bottom;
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
        if (labelEditor is { } editor && editingItem is { } item)
        {
            var cell = ItemCells(viewport).FirstOrDefault(entry => ReferenceEquals(entry.Item, item)).Cell;
            var editorVisible = cell.Height > 0 || Columns.Entries.Count == 0;
            var editorBounds = ItemLabel(item, cell);
            if (Checkboxes)
                editorBounds = new Rect(editorBounds.X + 16, editorBounds.Y, Math.Max(0, editorBounds.Width - 16), editorBounds.Height);

            var view = Number("View");
            var centered = view != 3 || SmallIconSize is not null;
            var height = centered ? editor.DesiredSize.Height : Math.Max(editor.DesiredSize.Height, editorBounds.Height);
            var position = centered ? new Point(editorBounds.X, editorBounds.Center.Y - height / 2) : editorBounds.Position;
            var width = Math.Max(editor.DesiredSize.Width, editorBounds.Width);
            if (view is 1 or 2 && DrawingFont.FontFamilyName.Equals("MS Sans Serif", StringComparison.OrdinalIgnoreCase))
            {
                width = Math.Max(editor.DesiredSize.Width, Math.Max(36, TextWidth(item.Caption) + 18));
                position -= new Vector(1, 0);
            }
            var bounds = new Rect(position, new Size(width, height));
            labelHost.Arrange(bounds);
            var arranged = editor.Bounds.Translate(new Vector(labelHost.Bounds.X, labelHost.Bounds.Y));
            editor.Clip = new Avalonia.Media.RectangleGeometry(editorVisible
                ? arranged.Intersect(viewport.Rows).Translate(new Vector(-arranged.X, -arranged.Y))
                : default);
        }
        return finalSize;
    }
}
