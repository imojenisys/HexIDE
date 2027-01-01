using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit.Document;
using AvaloniaEdit.Utils;
using HexIDE.Forms.ViewModels;
using HexIDE.Runtime.Debugging;
using Serilog;
using EditorArea = HexIDE.Controls.TextEditing.TextArea;

namespace HexIDE.Forms.Views;

public partial class CodeEditorView
{
    private static readonly DataFormat<string> EditorDragOrigin = DataFormat.CreateStringApplicationFormat("hexide-code-drag");
    private static EditorDrag? activeEditorDrag;
    private PointerPressedEventArgs? dragPress;
    private DropEdit? _dropEdit;
    private (DropEdit Edit, IDisposable Watch)? _dropInRoute;

    static CodeEditorView()
    {
        // Drag events only bubble. The class handlers run before AvaloniaEdit's per-area handlers.
        DragDrop.DragEnterEvent.AddClassHandler<EditorArea>(BeforeTextDrop);
        DragDrop.DragOverEvent.AddClassHandler<EditorArea>(BeforeTextDrop);
        DragDrop.DropEvent.AddClassHandler<EditorArea>(BeforeTextDrop);
    }

    private void InstallTextDropHandlers()
    {
        var area = TextEditor.TextArea;
        area.AddHandler(PointerPressedEvent, (_, e) => dragPress = e, RoutingStrategies.Tunnel);
        area.AddHandler(DataObjectEx.DataObjectCopyingEvent, OnStartingTextDrag);
        area.AddHandler(DragDrop.DropEvent, AfterTextDrop, handledEventsToo: true);
    }

    private void OnStartingTextDrag(object? sender, DataObjectCopyingEventArgs e)
    {
        if (!e.IsDragDrop || DataContext is not CodeEditorViewModel { IsProjectRunning: true } vm)
            return;
        if (e.CommandCancelled || e.DataObject is not DataTransfer transfer || dragPress is not { } press)
            return;

        e.CancelCommand();
        if (activeEditorDrag is not null || IsResetPromptOpen)
            return;

        // Keep AvaloniaEdit's gesture, payload and drop handler. Own the platform call so the reset
        // waits for its completion, including Win32's synchronous OLE loop, and for the source deletion.
        StartTextDragAsync(vm, press, transfer).ListenErrors();
    }

    private async Task StartTextDragAsync(CodeEditorViewModel vm, PointerPressedEventArgs press, DataTransfer transfer)
    {
        var area = TextEditor.TextArea;
        var drag = new EditorDrag(this, vm, transfer);
        var allowed = DragDropEffects.Copy | DragDropEffects.Link;
        if (drag.CanRemoveSource()) allowed |= DragDropEffects.Move;

        var result = DragDropEffects.None;
        using (area.AllowCaretOutsideSelection())
        {
            var caret = area.Caret.Position;
            activeEditorDrag = drag;
            try { result = await DragDrop.DoDragDropAsync(press, transfer, allowed); }
            catch (Exception ex) { Log.Debug(ex, "Code editor drag failed"); }
            finally { activeEditorDrag = null; }
            if (result == DragDropEffects.None) area.Caret.Position = caret;
        }

        var target = drag.Target;
        if (result == DragDropEffects.None || (result == DragDropEffects.Move && !drag.CanRemoveSource()))
        {
            target?.Finish(keep: false);
            return;
        }

        DropEdit? source = null;
        try
        {
            if (result == DragDropEffects.Move)
            {
                if (target is not null && target.Vm.Document != vm.Document)
                    source = new DropEdit(this, vm);
                var edit = source ?? target;
                using (edit?.Watch(this))
                using (vm.Document.RunUpdate())
                    foreach (var (span, _) in drag.Selection)
                        vm.Document.Remove(span.Offset, span.Length);
            }
        }
        catch
        {
            source?.Finish(keep: false);
            target?.Finish(keep: false);
            throw;
        }

        if (target is not null)
            ScheduleDropAnswer(target, source);
    }

    private static void BeforeTextDrop(EditorArea area, DragEventArgs e)
    {
        if (area.FindAncestorOfType<CodeEditorView>() is not { DataContext: CodeEditorViewModel vm } view
            || !e.DataTransfer.Contains(DataFormat.Text))
            return;

        if (view.IsResetPromptOpen)
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        if (!vm.IsProjectRunning)
            return;

        // An outside source could delete its text on Move, and Cancel cannot restore it there.
        if (EditorDrag.For(e.DataTransfer) is null)
            e.DragEffects &= DragDropEffects.Copy;
        if (e.RoutedEvent == DragDrop.DropEvent && e.DragEffects != DragDropEffects.None)
        {
            var drop = new DropEdit(view, vm);
            view._dropInRoute = (drop, drop.Watch(view));
        }
    }

    private void AfterTextDrop(object? sender, DragEventArgs e)
    {
        if (_dropInRoute is not { } pending)
            return;
        _dropInRoute = null;
        var (target, watch) = pending;
        watch.Dispose();
        if (!target.Changed)
        {
            // AvaloniaEdit found a protected position, an empty payload or a drop onto its own selection.
            target.Finish(keep: true);
            e.DragEffects = DragDropEffects.None;
        }
        else if (EditorDrag.For(e.DataTransfer) is { } drag)
        {
            if (e.DragEffects == DragDropEffects.Move && !drag.CanRemoveSource())
            {
                // A drop into the source selection in the other split pane can overlap the insertion.
                // Refuse it before returning a Move to the platform.
                e.DragEffects = DragDropEffects.None;
                target.Finish(keep: false);
            }
            else
                drag.Target = target;
        }
        else
            ScheduleDropAnswer(target, null);
    }

    private static void ScheduleDropAnswer(DropEdit target, DropEdit? source)
    {
        if (!(target.NeedsReset || source?.NeedsReset == true) || !target.Vm.IsProjectRunning)
        {
            source?.Finish(keep: true);
            target.Finish(keep: true);
            return;
        }

        // For a foreign drag this is outside the target callback. For an editor drag the
        // platform call has already returned and the source document has finished changing.
        Dispatcher.UIThread.Post(() => ConfirmDropResetAsync(target, source).ListenErrors());
    }

    private static async Task ConfirmDropResetAsync(DropEdit target, DropEdit? source)
    {
        var view = target.View;
        var owner = view.BeginResetPrompt();
        var sourceOwner = source?.View.BeginResetPrompt();
        var keep = false;
        try
        {
            keep = !target.Vm.IsProjectRunning || await target.Vm.ConfirmResetWhileRunningAsync(
                TopLevel.GetTopLevel(view) is Window { IsVisible: true, WindowState: not WindowState.Minimized } window
                    ? window : null);
        }
        finally
        {
            // Restore the original selection's text before taking away the inserted copy.
            source?.Finish(keep);
            target.Finish(keep);
            owner._resetPromptOpen = false;
            if (sourceOwner is not null) sourceOwner._resetPromptOpen = false;
        }
    }

    private sealed class EditorDrag(CodeEditorView view, CodeEditorViewModel vm, DataTransfer transfer)
    {
        private readonly string id = MarkOrigin(transfer);
        internal (AnchorSegment Span, string Text)[] Selection { get; } = view.TextEditor.TextArea.Selection.Segments
            .Where(span => span.Length > 0)
            .Select(span => (new AnchorSegment(vm.Document, span), vm.Document.GetText(span))).ToArray();
        internal DropEdit? Target { get; set; }

        private static string MarkOrigin(DataTransfer transfer)
        {
            var id = Guid.NewGuid().ToString("N");
            transfer.Add(DataTransferItem.Create(EditorDragOrigin, id));
            return id;
        }

        internal static EditorDrag? For(IDataTransfer data) =>
            activeEditorDrag is { } drag && data.TryGetValue(EditorDragOrigin) == drag.id ? drag : null;

        internal bool CanRemoveSource() => Selection.Length > 0 && view.DataContext == vm
            && Selection.All(entry =>
            {
                if (vm.Document.GetText(entry.Span) != entry.Text) return false;
                var deletable = view.TextEditor.TextArea.ReadOnlySectionProvider.GetDeletableSegments(entry.Span).ToArray();
                return deletable is [var part] && part.Offset == entry.Span.Offset && part.Length == entry.Span.Length;
            });
    }

    private sealed class DropEdit
    {
        internal CodeEditorView View { get; }
        internal CodeEditorViewModel Vm { get; }
        internal bool NeedsReset { get; private set; }
        internal bool Changed { get; private set; }
        private readonly CodeEditorView owner;
        private readonly (TextAnchor First, TextAnchor Last, bool LineCountMayChange)? anchors;
        private readonly EditableLineRange? range;

        internal DropEdit(CodeEditorView view, CodeEditorViewModel vm)
        {
            View = view;
            Vm = vm;
            owner = view._splitOwner ?? view;
            anchors = owner._editableLines;
            if (anchors is { First.IsDeleted: false, Last.IsDeleted: false } lines)
                range = new EditableLineRange(lines.First.Line, lines.Last.Line, lines.LineCountMayChange);
            vm.Document.UndoStack.StartUndoGroup();
            owner._dropEdit = this;
        }

        internal IDisposable Watch(CodeEditorView view)
        {
            Vm.Document.Changing += Changing;
            return new ActionDisposable(() => Vm.Document.Changing -= Changing);

            void Changing(object? sender, DocumentChangeEventArgs e)
            {
                Changed = true;
                NeedsReset |= !Vm.TakesEditsAtCurrentStop
                    && !view.CanEditWithoutReset(e.Offset, e.RemovalLength, e.RemovedText.Text, e.InsertedText.Text);
            }
        }

        internal void Finish(bool keep)
        {
            Vm.Document.UndoStack.EndUndoGroup();
            owner._dropEdit = null;
            if (keep || !Changed) return;

            owner._languageFeatures?.EndSnippet();
            owner._secondPane?._languageFeatures?.EndSnippet();
            Vm.UndoCancelledDrop();
            if (owner._editableLines == anchors && range is not null && View.DataContext == Vm)
                owner.TrackEditableLines(range);
        }
    }
}
