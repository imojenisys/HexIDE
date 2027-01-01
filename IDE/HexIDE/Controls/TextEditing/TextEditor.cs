using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;

namespace HexIDE.Controls.TextEditing;

// AvaloniaEdit 12.0.0 re-enters MakeVisible through selection's ScrollOffsetChanged handler when the
// caret rectangle (including its border) cannot fit in the viewport (#3273, AvaloniaEdit#596).
public class TextEditor : AvaloniaEdit.TextEditor
{
    public TextEditor() : base(new TextArea()) { }

    protected override Type StyleKeyOverride => typeof(AvaloniaEdit.TextEditor);
}

internal sealed class TextArea : AvaloniaEdit.Editing.TextArea
{
    public TextArea() : base(new TextView())
    {
        // The protected constructor omits the public constructor's key forwarding to stacked handlers.
        AddHandler(KeyDownEvent, (_, args) => ForwardKey(args, down: true), RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, args) => ForwardKey(args, down: false), RoutingStrategies.Tunnel);
        DocumentChanged += (_, e) =>
        {
            selections.Clear();
            if (e.NewDocument is { } document)
                RememberWeakly(document);
        };
    }

    // The selections that an Undo brings back, by its step. They hold this text area, so they're kept here and not in the step.
    private readonly Dictionary<CaretAndSelection, Selection> selections = [];

    // AvaloniaEdit puts a step of its own into the document's undo list for this. That one is weak about the text area, but holds its selection, which holds the area. So every code
    // window that somebody had typed in stayed in memory as long as its document, one with each run (#8553). A handler is taken off by whose it is, so the library's goes here.
    private void RememberWeakly(TextDocument document)
    {
        TextDocumentWeakEventManager.UpdateStarted.RemoveHandler(document, Remember);
        TextDocumentWeakEventManager.UpdateStarted.AddHandler(document, Remember);
    }

    private void Remember(object? sender, EventArgs e) => Document.UndoStack.PushOptional(new CaretAndSelection(this));

    private sealed class CaretAndSelection : IUndoableOperation
    {
        private readonly WeakReference<TextArea> area;
        private readonly TextViewPosition caret;

        public CaretAndSelection(TextArea area)
        {
            this.area = new(area);
            // Only a box has its caret past the end of a line. Elsewhere the place in the text is enough, and asking for more would lay the line out.
            var box = area.Selection is RectangleSelection;
            caret = box ? area.Caret.Position : new TextViewPosition(area.Caret.Location);
            if (box || !area.Selection.IsEmpty)
                area.selections.Add(this, area.Selection);
        }

        public void Undo()
        {
            if (!area.TryGetTarget(out var target))
                return;
            if (caret.VisualColumn >= 0 || target.Caret.Location != caret.Location)
                target.Caret.Position = caret;
            if (target.selections.TryGetValue(this, out var selection))
                target.Selection = selection;
            else
                target.ClearSelection();
        }

        public void Redo() => Undo();
    }

    // Tab and Shift+Tab change a selection's lines one after another, which hangs over a closed fold (#8598).
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Tab) HexIDE.Forms.Views.CodeEditorView.WithTheFoldsUnderItsBoxOpen(this, () => base.OnKeyDown(e));
        else base.OnKeyDown(e);
    }

    // AvaloniaEdit handles indentation in OnKeyDown, not EditingCommands.TabForward/TabBackward.
    internal void Indent(bool backwards)
    {
        Focus();
        OnKeyDown(new KeyEventArgs
        {
            RoutedEvent = KeyDownEvent,
            Key = Key.Tab,
            KeyModifiers = backwards ? KeyModifiers.Shift : KeyModifiers.None
        });
    }

    private void ForwardKey(KeyEventArgs args, bool down)
    {
        foreach (var handler in StackedInputHandlers)
        {
            if (args.Handled) return;
            if (down) handler.OnPreviewKeyDown(args);
            else handler.OnPreviewKeyUp(args);
        }
    }

    protected override Type StyleKeyOverride => typeof(AvaloniaEdit.Editing.TextArea);
}

internal sealed class TextView : AvaloniaEdit.Rendering.TextView
{
    private bool makingVisible;

    protected override Type StyleKeyOverride => typeof(AvaloniaEdit.Rendering.TextView);

    public override void MakeVisible(Rect rectangle)
    {
        if (makingVisible) return;
        makingVisible = true;
        try { base.MakeVisible(rectangle); }
        finally { makingVisible = false; }
    }
}
