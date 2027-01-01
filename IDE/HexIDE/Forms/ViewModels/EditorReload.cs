using System;
using AvaloniaEdit.Document;

namespace HexIDE.Forms.ViewModels;

/// <summary>Preserves a document's positions while a reload replaces its text.</summary>
internal sealed class EditorReload
{
    private (int Caret, int Start, int Length) mappedNavigation;

    internal Pane Primary { get; } = new();
    internal Pane Secondary { get; } = new();
    internal bool IsReplacing { get; private set; }

    internal static (int Caret, int Start, int Length) NavigationOf(ISearchableDocument editor) =>
        (editor.CaretOffset, editor.SelectionStart, editor.SelectionLength);

    internal bool HasMappedNavigation(ISearchableDocument editor) => NavigationOf(editor) == mappedNavigation;

    internal void Replace(ISearchableDocument editor, Func<int, int> map, Action replace)
    {
        var caret = map(editor.CaretOffset);
        var start = map(editor.SelectionStart);
        var end = map(editor.SelectionStart + editor.SelectionLength);
        var document = editor.Document;
        var selected = TextOf(document, editor.SelectionStart, editor.SelectionStart + editor.SelectionLength);
        Primary.Map(document, map);
        Secondary.Map(document, map);
        IsReplacing = true;
        try
        {
            replace();
            if (TextOf(document, start, end) != selected) start = end = caret;
            editor.CaretOffset = caret;
            editor.SelectionStart = start >= end ? caret : start;
            editor.SelectionLength = Math.Max(0, end - start);
        }
        finally { IsReplacing = false; }
        Primary.Replaced(document);
        Secondary.Replaced(document);
        mappedNavigation = NavigationOf(editor);
    }

    // A selection stays only where it covers the same text afterwards. Stretched over what another program wrote, it would cover text that
    // nobody selected, and the next key would replace it (#8746, #8771).
    private static string? TextOf(TextDocument document, int start, int end)
    {
        if (start > end) (start, end) = (end, start);
        return start >= 0 && start < end && end <= document.TextLength ? document.GetText(start, end - start) : null;
    }

    internal sealed record Position(int Caret, int Start, int End, bool Box, Viewport? View)
    {
        internal Position Map(Func<int, int> map)
        {
            var (caret, start, end) = (map(Caret), map(Start), map(End));
            if ((Start < End && start > end) || (Start > End && start < end))
                start = end = caret;
            return new Position(caret, start, end, Box, View is { } view ? view with { Offset = map(view.Offset) } : null);
        }
    }

    internal readonly record struct Viewport(int Offset, double Inset, double HorizontalOffset);

    // A tab can lose its actual views while behind another tab. Keep their positions with the document
    // until it is shown. A non-reload edit while hidden still takes the ordinary tab-return path.
    internal sealed class Pane
    {
        private ITextSourceVersion? version;
        private Position? remembered;
        private string? selected;
        private bool reloaded;

        internal Func<Position?>? Capture { get; set; }
        internal Action<Position>? Restore { get; set; }

        internal void Remember(ITextSourceVersion textVersion, Position? position, bool wasReloaded)
        {
            version = textVersion;
            remembered = position;
            reloaded = wasReloaded;
        }

        internal void Map(TextDocument before, Func<int, int> map)
        {
            remembered = Capture?.Invoke() ?? (version == before.Version ? remembered : null);
            selected = remembered is { } position ? TextOf(before, position.Start, position.End) : null;
            remembered = remembered?.Map(map);
        }

        internal void Replaced(TextDocument document)
        {
            var after = document.Version;
            if (remembered is { } mapped && TextOf(document, mapped.Start, mapped.End) != selected)
                remembered = mapped with { Start = mapped.Caret, End = mapped.Caret, Box = false };
            version = after;
            reloaded = true;
            if (Restore is { } restore && TakeReloaded(after) is { } position)
                restore(position);
        }

        internal Position? TakeReloaded(ITextSourceVersion current)
        {
            var position = reloaded && version == current ? remembered : null;
            Forget();
            return position;
        }

        internal void Forget()
        {
            remembered = null;
            version = null;
            reloaded = false;
        }
    }
}
