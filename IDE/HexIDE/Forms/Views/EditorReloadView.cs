using System;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Editing;
using HexIDE.Forms.ViewModels;

namespace HexIDE.Forms.Views;

/// <summary>Captures and restores the positions that belong to one editor pane.</summary>
internal sealed class EditorReloadView : IDisposable
{
    private readonly TextEditor editor;
    private readonly ISearchableDocument owner;
    private readonly EditorReload.Pane pane;
    private readonly Action<int> openFoldsOver;
    private readonly Func<int, int, bool>? canRestoreBox;
    private readonly Action? onPlaced;
    private readonly Func<bool>? ownsNavigation;
    private EditorReload.Position? pending;

    internal bool IsRestoring => pending is not null;

    internal EditorReloadView(TextEditor editor, ISearchableDocument owner, EditorReload.Pane pane,
        Action<int> openFoldsOver, Func<int, int, bool>? canRestoreBox = null, Action? onPlaced = null,
        Func<bool>? ownsNavigation = null, bool restoreOnAttach = true)
    {
        this.editor = editor;
        this.owner = owner;
        this.pane = pane;
        this.openFoldsOver = openFoldsOver;
        this.canRestoreBox = canRestoreBox;
        this.onPlaced = onPlaced;
        this.ownsNavigation = ownsNavigation;
        pane.Capture = Capture;
        pane.Restore = saved => Restore(saved, afterAttach: false);
        if (pane.TakeReloaded(owner.Document.Version) is { } position && restoreOnAttach)
            Restore(position, afterAttach: true);
    }

    private EditorReload.Position? Capture()
    {
        if (editor.Document != owner.Document) return pending;
        var area = editor.TextArea;
        var selection = area.Selection;
        var caret = area.Caret.Offset;
        var start = selection.IsEmpty ? caret : editor.Document.GetOffset(selection.StartPosition.Location);
        var end = selection.IsEmpty ? caret : editor.Document.GetOffset(selection.EndPosition.Location);
        var view = area.TextView;
        var viewport = pending?.View;
        if (viewport is null && view.Bounds.Height > 0)
        {
            var line = view.GetDocumentLineByVisualTop(view.ScrollOffset.Y);
            viewport = new EditorReload.Viewport(line.Offset,
                view.ScrollOffset.Y - view.GetVisualTopByDocumentLine(line.LineNumber), view.ScrollOffset.X);
        }
        return new EditorReload.Position(caret, start, end, selection is RectangleSelection, viewport);
    }

    private void Restore(EditorReload.Position position, bool afterAttach)
    {
        pending = position;
        if (!afterAttach && editor.Document == owner.Document) PlaceSelection(position);
        var version = owner.Document.Version;
        var navigation = EditorReload.NavigationOf(owner);
        // The text view has to lay out the new lines (and, on tab return, bind the document) before it can scroll.
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(pending, position)) return;
            pending = null;
            if (editor.Document != owner.Document || owner.Document.Version != version) return;
            // A destination placed while layout was pending takes precedence in the active pane.
            if (ownsNavigation?.Invoke() != false && navigation != EditorReload.NavigationOf(owner)) return;
            if (afterAttach) PlaceSelection(position);
            if (position.View is not { } viewport) return;
            var view = editor.TextArea.TextView;
            var line = owner.Document.GetLineByOffset(viewport.Offset);
            var top = view.GetVisualTopByDocumentLine(line.LineNumber);
            ((IScrollable)view).Offset = new Vector(viewport.HorizontalOffset, top + viewport.Inset);
        }, DispatcherPriority.Loaded);
    }

    private void PlaceSelection(EditorReload.Position position)
    {
        var area = editor.TextArea;
        openFoldsOver(position.Caret);
        area.Caret.Offset = position.Caret;
        if (position.Box)
        {
            if (canRestoreBox?.Invoke(position.Start, position.End) == true)
                area.Selection = new RectangleSelection(area,
                    new TextViewPosition(owner.Document.GetLocation(position.Start)),
                    new TextViewPosition(owner.Document.GetLocation(position.End)));
            else
                area.ClearSelection();
        }
        else
            area.Selection = Selection.Create(area, position.Start, position.End);
        onPlaced?.Invoke();
    }

    public void Dispose()
    {
        if (pane.Capture == Capture)
        {
            pane.Remember(owner.Document.Version, Capture(), pending is not null);
            pane.Capture = null;
            pane.Restore = null;
        }
        pending = null;
    }
}
