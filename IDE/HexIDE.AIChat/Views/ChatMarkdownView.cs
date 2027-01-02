using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using HexIDE.Shared;

namespace HexIDE.AIChat.Views;

internal sealed class ChatMarkdownView : StackPanel
{
    private const RegexOptions Linear = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;
    private static readonly Regex Heading = new(@"^#{1,6}[ \t]+(.*)$", Linear);
    private static readonly Regex ClosingHashes = new(@"[ \t]+#+[ \t]*$", Linear);
    private static readonly Regex ListItem = new(@"^([ \t]*)([-+*]|[0-9]+\.)[ \t]+(.*)$", Linear);
    private static readonly Regex TableSeparator = new(@"^\s*\|?\s*:?-+:?\s*(\|\s*:?-+:?\s*)+\|?\s*$", Linear);
    private static readonly Regex Html = new(@"</?[A-Za-z][A-Za-z0-9-]*(?:[ \t]+[^<>]*)?/?>|<!--|<![A-Za-z]|<\?", Linear);
    private static readonly Regex InlineTokens = new(@"!?\[[^\[\]]*\]\(|`+|\*+|_+", Linear);

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Children.Clear();
        if (DataContext is MessagePart { IsText: true } part)
            Render(part.Content);
    }

    private void Render(string markdown)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        var paragraph = new List<string>();
        bool literal = false, table = false, html = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.TrimStart();
            if (trimmed.Length == 0)
            {
                FlushParagraph();
                table = html = false;
                continue;
            }

            table = line.Contains('|') && (table || i + 1 < lines.Length && TableSeparator.IsMatch(lines[i + 1]));
            var containsHtml = Html.IsMatch(line);
            html |= trimmed.StartsWith('<') && containsHtml;
            var verbatim = table || html || containsHtml || trimmed.StartsWith('>') || trimmed.StartsWith('|');
            if (html && (trimmed.Contains("</", StringComparison.Ordinal) || trimmed.EndsWith("/>", StringComparison.Ordinal)
                         || trimmed.EndsWith("-->", StringComparison.Ordinal)))
                html = false;

            if (!verbatim)
            {
                if (trimmed.TrimEnd() == "---")
                {
                    FlushParagraph();
                    var rule = new Border
                    {
                        Height = 1, MinWidth = 32, Margin = new Thickness(0, 5),
                        [!Border.BackgroundProperty] = new DynamicResourceExtension("ThemeForegroundBrush")
                    };
                    rule.ContextMenu = new ContextMenu { Items = { ChatTextBlock.CreateReplyCopyItem(rule) } };
                    Children.Add(rule);
                    continue;
                }
                var heading = Heading.Match(trimmed);
                if (heading.Success)
                {
                    FlushParagraph();
                    var block = AddText(ClosingHashes.Replace(heading.Groups[1].Value, ""));
                    block.FontWeight = FontWeight.Bold;
                    continue;
                }
                var item = ListItem.Match(line);
                if (item.Success)
                {
                    FlushParagraph();
                    var marker = item.Groups[2].Value;
                    var block = AddText((marker.Length == 1 ? "• " : marker + " ") + item.Groups[3].Value);
                    var indent = 0;
                    foreach (var c in item.Groups[1].ValueSpan)
                        indent += c == '\t' ? 4 - indent % 4 : 1;
                    block.Margin = new Thickness(Math.Min(80, 8 + indent * 6.0), 2, 0, 2);
                    continue;
                }
            }

            if (literal != verbatim)
                FlushParagraph();
            literal = verbatim;
            paragraph.Add(line);
        }
        FlushParagraph();

        void FlushParagraph()
        {
            if (paragraph.Count == 0)
                return;
            var text = string.Join("\n", paragraph);
            if (literal)
                Children.Add(new ChatTextBlock { Text = text, Margin = new Thickness(0, 2) });
            else
                AddText(text);
            paragraph.Clear();
        }
    }

    private ChatTextBlock AddText(string text)
    {
        var block = new ChatTextBlock { Margin = new Thickness(0, 2) };
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                block.Inlines!.Add(new Run("\n"));
            AddInlines(block.Inlines!, lines[i]);
        }
        Children.Add(block);
        return block;
    }

    private readonly record struct InlineEdit(int Start, int Length, string? Text = null, int Bold = 0, int Italic = 0, bool Code = false);

    private static void AddInlines(InlineCollection inlines, string line)
    {
        var edits = new List<InlineEdit>();
        var openMarks = new Stack<(int Edit, char Mark, int Length)>();
        Dictionary<int, int>? parentheses = null;
        var consumed = 0;
        foreach (Match match in InlineTokens.Matches(line))
        {
            var start = match.Index;
            if (start < consumed)
                continue;
            var end = start + match.Length;
            var mark = line[start];
            if (mark is '[' or '!')
            {
                parentheses ??= MatchParentheses(line);
                if (!parentheses.TryGetValue(end - 1, out var close))
                    continue;
                // Images are literal, and addresses are characters in a run. No reply creates a navigable control.
                var shown = mark == '!' ? line[start..(close + 1)]
                    : line[(start + 1)..(end - 2)] + " " + line[(end - 1)..(close + 1)];
                edits.Add(new InlineEdit(start, close + 1 - start, shown));
                consumed = close + 1;
                continue;
            }
            if (mark == '`')
            {
                var close = NextCodeMark(line, end, match.Length);
                if (close < 0)
                    continue;
                consumed = close + match.Length;
                edits.Add(new InlineEdit(start, consumed - start, line[end..close], Code: true));
                continue;
            }

            var before = start > 0 ? line[start - 1] : ' ';
            var after = end < line.Length ? line[end] : ' ';
            if (match.Length > 3 || char.IsLetterOrDigit(before) && char.IsLetterOrDigit(after))
                continue;
            if (!char.IsWhiteSpace(before) && openMarks.TryPeek(out var open)
                && open.Mark == mark && open.Length == match.Length)
            {
                openMarks.Pop();
                var bold = match.Length >= 2 ? 1 : 0;
                var italic = match.Length % 2;
                edits[open.Edit] = edits[open.Edit] with { Text = "", Bold = bold, Italic = italic };
                edits.Add(new InlineEdit(start, match.Length, "", -bold, -italic));
            }
            else if (!char.IsWhiteSpace(after))
            {
                openMarks.Push((edits.Count, mark, match.Length));
                edits.Add(new InlineEdit(start, match.Length));
            }
        }

        int offset = 0, boldDepth = 0, italicDepth = 0;
        foreach (var edit in edits)
        {
            if (edit.Text is null)
                continue;
            AddRun(line[offset..edit.Start]);
            AddRun(edit.Text, edit.Code);
            boldDepth += edit.Bold;
            italicDepth += edit.Italic;
            offset = edit.Start + edit.Length;
        }
        AddRun(line[offset..]);

        void AddRun(string text, bool code = false)
        {
            if (text.Length == 0)
                return;
            var run = new Run(text);
            if (boldDepth > 0) run.FontWeight = FontWeight.Bold;
            if (italicDepth > 0) run.FontStyle = FontStyle.Italic;
            if (code) run.FontFamily = CodeFont.Code;
            inlines.Add(run);
        }
    }

    private static Dictionary<int, int> MatchParentheses(string line)
    {
        var opens = new Stack<int>();
        var closes = new Dictionary<int, int>();
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '(') opens.Push(i);
            else if (line[i] == ')' && opens.TryPop(out var open)) closes.Add(open, i);
        }
        return closes;
    }

    private static int NextCodeMark(string line, int start, int length)
    {
        for (var cursor = start; cursor < line.Length;)
        {
            var mark = line.IndexOf('`', cursor);
            if (mark < 0)
                break;
            cursor = mark + 1;
            while (cursor < line.Length && line[cursor] == '`')
                cursor++;
            if (cursor - mark == length)
                return mark;
        }
        return -1;
    }
}
