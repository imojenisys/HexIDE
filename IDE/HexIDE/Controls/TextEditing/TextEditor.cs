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
            EndInputUndoRun();
            selections.Clear();
            if (e.NewDocument is { } document)
                RememberWeakly(document);
        };
        Caret.PositionChanged += (_, _) => EndInputUndoRun();
        SelectionChanged += (_, _) => EndInputUndoRun();
        LostFocus += (_, _) => EndInputUndoRun();
    }

    private enum UndoInput { Typing, Backspace, Delete }

    private sealed class InputUndoRun(UndoInput input)
    {
        public UndoInput Input { get; } = input;
        public ITextSourceVersion? Version { get; set; }
    }

    private InputUndoRun? inputUndoRun;
    internal bool GroupTypingUndo { get; set; }

    internal void EndInputUndoRun() => inputUndoRun = null;

    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (!GroupTypingUndo || e.Handled || e.Text is not { Length: > 0 } text
            || text is "\x1b" or "\b" or "\u007f")
        {
            base.OnTextInput(e);
            return;
        }

        if (OverstrikeMode || text.AsSpan().IndexOfAny('\r', '\n', '\t') >= 0)
        {
            EndInputUndoRun();
            base.OnTextInput(e);
        }
        else
            RunInputEdit(UndoInput.Typing, () => base.OnTextInput(e));
    }

    internal void DeleteCharacter(bool backwards)
    {
        var command = backwards ? EditingCommands.Backspace : EditingCommands.Delete;
        RunInputEdit(backwards ? UndoInput.Backspace : UndoInput.Delete, () => command.Execute(null, this));
    }

    private InputUndoRun? CurrentInputRun(TextDocument document) =>
        inputUndoRun is { } run && ReferenceEquals(document.UndoStack.LastGroupDescriptor, run)
            && ReferenceEquals(document.Version, run.Version) ? run : null;

    private void RunInputEdit(UndoInput input, Action edit)
    {
        if (Document is not { IsInUpdate: false } document || !Selection.IsEmpty || Selection is RectangleSelection)
        {
            EndInputUndoRun();
            edit();
            return;
        }

        var previous = CurrentInputRun(document);
        var continues = previous?.Input == input;
        RunUndoGroup(document, continues ? previous : new InputUndoRun(input), continues, edit);
    }

    // The reply can continue the typing that requested it, provided that run is still current. Enter and
    // typing over a selection have no run to carry forward, but their own group still takes the reply.
    internal void ContinueOnTypeUndoGroup(Action edit)
    {
        var document = Document;
        RunUndoGroup(document, CurrentInputRun(document), continues: true, edit);
    }

    private void RunUndoGroup(TextDocument document, InputUndoRun? run, bool continues, Action edit)
    {
        var before = document.Version;
        var line = run?.Input == UndoInput.Typing ? document.GetLineByOffset(Caret.Offset) : null;
        var stack = document.UndoStack;
        // Wrap just the synchronous edit. Caret and selection movement inside it can be part of the edit,
        // and linked mirrors written during TextChanged go into the same group.
        if (continues) stack.StartContinuedUndoGroup(run);
        else stack.StartUndoGroup(run);
        try { edit(); }
        finally { stack.EndUndoGroup(); }

        if (run is not null && ReferenceEquals(document, Document) && !ReferenceEquals(document.Version, before)
            && (line is null || ReferenceEquals(line, document.GetLineByOffset(Caret.Offset))))
        {
            run.Version = document.Version;
            inputUndoRun = run;
        }
        else
            EndInputUndoRun();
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
        if (down && args.Key is Key.Enter or Key.Tab)
            EndInputUndoRun();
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
