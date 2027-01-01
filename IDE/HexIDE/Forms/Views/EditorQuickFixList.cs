using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using HexIDE.Utils;

namespace HexIDE.Forms.Views;

internal sealed class EditorQuickFixList : IDisposable
{
    private readonly Control view;
    private readonly TextEditor editor;
    private readonly Canvas layer;
    private readonly Control anchor;
    private readonly IQuickFixDocument document;
    private readonly Func<CompletionWindow?> completionWindow;
    private MenuFlyout? _quickFixes;
    private bool disposed;

    // Where the last request for the list was made that has no answer yet.
    private sealed record FixesAsked(int Caret, ITextSourceVersion Version);
    private FixesAsked? _fixesAsked;

    // Enter was the last key pressed here, and is still down.
    private bool _enterIsDown;
    private void NoteKeyDown(object? sender, KeyEventArgs e) => _enterIsDown = e.Key == Key.Enter;
    private void NoteKeyUp(object? sender, KeyEventArgs e) => _enterIsDown &= e.Key != Key.Enter;

    internal QuickFixBulb Bulb { get; }

    internal EditorQuickFixList(Control view, TextEditor editor, Canvas layer, Control anchor, Control? headers,
        IQuickFixDocument document, Func<CompletionWindow?> completionWindow)
    {
        this.view = view;
        this.editor = editor;
        this.layer = layer;
        this.anchor = anchor;
        this.document = document;
        this.completionWindow = completionWindow;
        Bulb = new QuickFixBulb(editor, layer, headers, document, ShowQuickFixes);
        // On the whole view: the command takes its keys on their way to the editor.
        view.AddHandler(InputElement.KeyDownEvent, NoteKeyDown, RoutingStrategies.Tunnel);
        view.AddHandler(InputElement.KeyUpEvent, NoteKeyUp, RoutingStrategies.Tunnel);
    }

    public void Dispose()
    {
        disposed = true;
        _fixesAsked = null;
        view.RemoveHandler(InputElement.KeyDownEvent, NoteKeyDown);
        view.RemoveHandler(InputElement.KeyUpEvent, NoteKeyUp);
        view.RemoveHandler(InputElement.KeyDownEvent, OnKeyWithNothingToChoose);
        var open = _quickFixes;
        _quickFixes = null;
        open?.Hide();
        FlyoutBase.SetAttachedFlyout(anchor, null);
        Bulb.Dispose();
    }

    /// <summary>Opens the quick fixes for the caret's line, at the caret. The key's, the bulb's and the Edit menu's.</summary>
    public void ShowQuickFixes()
    {
        if (editor.TextArea.IsKeyboardFocusWithin)
        {
            ShowQuickFixesAsync().ListenErrors();
            return;
        }
        // The menu still has the keyboard, and closes only after this. The list opens for whoever is in the code.
        Dispatcher.UIThread.Post(() =>
        {
            if (disposed || !ReferenceEquals(view.DataContext, document)) return;
            editor.TextArea.Focus();
            ShowQuickFixesAsync().ListenErrors();
        });
    }

    internal async Task ShowQuickFixesAsync()
    {
        if (disposed || !ReferenceEquals(view.DataContext, document)) return;
        var mine = new FixesAsked(editor.CaretOffset, editor.Document.Version);
        if (_fixesAsked == mine) return;   // the key again, before the answer came
        _fixesAsked = mine;
        var members = completionWindow();
        IReadOnlyList<MenuItem> items;
        MenuItem? first = null;
        try
        {
            (items, first) = CodeActionMenu.Fixes(document, await document.RequestCodeActionsAsync(mine.Caret));
        }
        catch (Exception ex)
        {
            items = [new MenuItem { Header = ex.Message.Replace("_", "__"), IsEnabled = false }];
        }

        if (!ReferenceEquals(_fixesAsked, mine)) return;   // asked for another place since
        _fixesAsked = null;
        // Somebody who has typed, gone elsewhere or closed the tab meanwhile isn't waiting for it any more.
        if (!ReferenceEquals(view.DataContext, document) || editor.CaretOffset != mine.Caret || editor.Document.Version != mine.Version
            || !editor.TextArea.IsKeyboardFocusWithin) return;
        // Nor is somebody who has opened the member list since: an Enter meant for that would apply a fix.
        if (completionWindow() is { } currentMembers && !ReferenceEquals(currentMembers, members)) return;

        if (items.Count == 0) items = [new MenuItem { Header = document.NoCodeActionsMenuLabel, IsEnabled = false }];
        var flyout = new KeyboardMenuFlyout(_enterIsDown) { Placement = PlacementMode.BottomEdgeAlignedLeft };
        foreach (var item in items) flyout.Items.Add(item);
        PutAnchorAtCaret();
        flyout.Closed += (_, _) =>
        {
            view.RemoveHandler(InputElement.KeyDownEvent, OnKeyWithNothingToChoose);
            if (!ReferenceEquals(_quickFixes, flyout)) return;
            _quickFixes = null;
            editor.TextArea.Focus();
        };
        completionWindow()?.Close();   // it opens at the same place
        _quickFixes?.Hide();
        _quickFixes = flyout;
        FlyoutBase.SetAttachedFlyout(anchor, flyout);
        flyout.ShowAt(anchor);
        if (!flyout.IsOpen) return;
        // Opening it has moved the focus to whatever comes next, which can be outside it. So it's put in its place only now.
        if (first is not null)
        {
            first.Focus(NavigationMethod.Directional);
            return;
        }
        editor.TextArea.Focus();
        view.AddHandler(InputElement.KeyDownEvent, OnKeyWithNothingToChoose, RoutingStrategies.Tunnel);
    }

    // With nothing to choose the keyboard stays in the code, and the next key takes the message away. Esc does no more than that.
    // The keys that brought it, held down, would only bring it again: somebody who presses them anew starts with Ctrl or Alt.
    private void OnKeyWithNothingToChoose(object? sender, KeyEventArgs e)
    {
        if (ApplicationCommands.QuickFixCommand.Gestures.Any(gesture => gesture.Matches(e)))
        {
            e.Handled = true;
            return;
        }
        _quickFixes?.Hide();
        e.Handled = e.Key == Key.Escape;
    }

    private void PutAnchorAtCaret()
    {
        var area = editor.TextArea;
        area.Caret.BringCaretToView();
        view.UpdateLayout();
        var caret = area.Caret.CalculateCaretRectangle();
        var textView = area.TextView;
        var origin = textView.TranslatePoint(default, layer) ?? default;
        anchor.Height = caret.Height;
        Canvas.SetLeft(anchor, origin.X + caret.X - textView.HorizontalOffset);
        Canvas.SetTop(anchor, origin.Y + caret.Y - textView.VerticalOffset);
        layer.UpdateLayout();
    }
}
