using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Reactive;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using Avalonia.Threading;
using HexIDE.IDE;
using HexIDE.Language;

namespace HexIDE.Controls;

internal sealed class BracketDepthColorizer : DocumentColorizingTransformer, IDisposable
{
    private readonly TextEditor _editor;
    private readonly ISettingsService _settings;
    private readonly IBracketReader _reader;
    private readonly TextDocument _document;
    private readonly List<IDisposable> _subscriptions = [];
    private readonly IBrush?[] _brushes = new IBrush?[4];
    private IReadOnlyList<BracketMark>? _marks;
    private List<BracketMark>? _carried;   // What the lines are coloured by that the edit didn't touch. Null when that isn't known.
    private int _insertedFrom, _insertedTo;
    private bool _checking;
    private bool _disposed;

    public BracketDepthColorizer(TextEditor editor, Control owner, ISettingsService settings, IBracketReader reader)
    {
        _editor = editor;
        _settings = settings;
        _reader = reader;
        _document = editor.Document;
        _document.Changed += OnChanged;
        settings.PropertyChanged += OnSettingsChanged;
        string[] keys = ["BracketDepth1Brush", "BracketDepth2Brush", "BracketDepth3Brush", "BracketUnmatchedBrush"];
        for (var i = 0; i < keys.Length; i++)
        {
            var index = i;
            _subscriptions.Add(owner.GetResourceObservable(keys[i]).Subscribe(new AnonymousObserver<object?>(value =>
            {
                _brushes[index] = value as IBrush;
                editor.TextArea.TextView.Redraw();
            })));
        }
    }

    // An edit can change the pairing on lines that AvaloniaEdit keeps as they were drawn. It seldom does, and drawing every line anew
    // for each letter was a good part of what typing cost (#8672). So the brackets are read before the next draw, and only a change
    // beside the edit itself has every line drawn again.
    private void OnChanged(object? sender, DocumentChangeEventArgs e)
    {
        var marks = _marks;
        _marks = null;
        _carried = marks is null || _checking ? null : Moved(marks, e);
        _insertedFrom = e.Offset;
        _insertedTo = e.Offset + e.InsertionLength;
        if (_checking) return;
        _checking = true;
        Dispatcher.UIThread.Post(RedrawIfPairedAnew, DispatcherPriority.Normal);
    }

    private static List<BracketMark> Moved(IReadOnlyList<BracketMark> marks, DocumentChangeEventArgs e)
    {
        var moved = new List<BracketMark>(marks.Count);
        foreach (var mark in marks)
        {
            if (mark.Offset < e.Offset) moved.Add(mark);
            else if (mark.Offset >= e.Offset + e.RemovalLength) moved.Add(mark with { Offset = mark.Offset + e.InsertionLength - e.RemovalLength });
        }
        return moved;
    }

    private void RedrawIfPairedAnew()
    {
        _checking = false;
        var carried = _carried;
        _carried = null;
        if (_disposed || !_settings.ColorBracketsByDepth) return;
        if (carried is not null)
        {
            _marks ??= _reader.Brackets(_document.Text);
            if (_marks.Where(mark => mark.Offset < _insertedFrom || mark.Offset >= _insertedTo).SequenceEqual(carried)) return;
        }
        _editor.TextArea.TextView.Redraw();
    }

    /// <summary>
    /// Reads the brackets again at the next draw, after the reader's language gains or loses its registered helper (#5403).
    /// </summary>
    internal void Invalidate()
    {
        _marks = null;
        _carried = null;
        _editor.TextArea.TextView.Redraw();
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ISettingsService.ColorBracketsByDepth))
            _editor.TextArea.TextView.Redraw();
    }

    protected override void ColorizeLine(DocumentLine line)
    {
        if (!_settings.ColorBracketsByDepth) return;
        _marks ??= _reader.Brackets(_document.Text);
        foreach (var mark in _marks)
        {
            if (mark.Offset >= line.EndOffset) break;
            if (mark.Offset < line.Offset) continue;
            var brush = _brushes[mark.Depth < 0 ? 3 : mark.Depth % 3];
            if (brush is not null)
                ChangeLinePart(mark.Offset, mark.Offset + 1, element => element.TextRunProperties.SetForegroundBrush(brush));
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _document.Changed -= OnChanged;
        _settings.PropertyChanged -= OnSettingsChanged;
        foreach (var subscription in _subscriptions) subscription.Dispose();
    }
}
