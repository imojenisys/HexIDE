// SPDX-License-Identifier: MIT
// Copyright (C) 2026 The HexIDE Authors

using System.Text;
using System.Text.RegularExpressions;
using Antlr4.Runtime;
using Antlr4.Runtime.Misc;

namespace HexIDE.VbLspServer;

/// <summary>
/// Formats VB6/VBA source code: normalizes keyword casing to PascalCase
/// and applies canonical indentation (4-space indent per block depth).
/// </summary>
public static class VbFormatter
{
    private const int IndentSize = 4;

    // ── Keyword casing table ──────────────────────────────────────────────────

    private static readonly Dictionary<string, string> KeywordMap = BuildKeywordMap();

    private static Dictionary<string, string> BuildKeywordMap()
    {
        // Single-word keywords and built-ins in canonical PascalCase.
        // Multi-word completions like "End Sub" are handled by the multi-word list.
        string[] keywords =
        [
            "Dim", "ReDim", "Preserve", "Static", "Public", "Private", "Friend",
            "Global", "Const", "Enum", "Type", "Implements", "As", "New",
            "ByVal", "ByRef", "Optional", "ParamArray",
            "Sub", "Function", "Property", "Get", "Let", "Set",
            "Exit", "End",
            "If", "Then", "Else", "ElseIf",
            "Select", "Case",
            "For", "To", "Step", "Next", "Each", "In",
            "Do", "Loop", "While", "Until", "Wend",
            "With", "GoTo", "GoSub", "Return", "Resume", "On", "Error",
            "Call", "Nothing",
            "True", "False", "Empty", "Null",
            "Boolean", "Byte", "Integer", "Long", "Single", "Double",
            "Currency", "Date", "String", "Object", "Variant",
            "Not", "And", "Or", "Xor", "Mod", "Like", "Is",
            "Option", "Explicit", "Base",
            // Common built-ins
            "MsgBox", "InputBox", "Print", "Debug", "Err",
            "Len", "Left", "Right", "Mid", "Trim", "LTrim", "RTrim",
            "UCase", "LCase", "InStr", "InStrRev", "Replace", "Split", "Join",
            "CStr", "CInt", "CLng", "CDbl", "CBool", "CDate",
            "Int", "Fix", "Abs", "Sqr", "Rnd",
            "Now", "Time", "Timer", "Array", "UBound", "LBound",
            "TypeName", "VarType", "Chr", "Asc", "Format",
            "IsNull", "IsEmpty", "IsObject", "IsNumeric", "IsMissing",
        ];

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kw in keywords)
            map[kw] = kw;
        return map;
    }

    // ── Block indent patterns (reuse same logic as VbFoldingProvider) ─────────

    private static readonly Regex RxOpenerSub = new(
        @"^\s*(private\s+|public\s+|friend\s+)?(static\s+)?sub\s+\w",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerFunction = new(
        @"^\s*(private\s+|public\s+|friend\s+)?(static\s+)?function\s+\w",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerProperty = new(
        @"^\s*(private\s+|public\s+|friend\s+)?property\s+(get|let|set)\s+\w",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // NB: matches `If … Then` only — NOT `ElseIf … Then`. ElseIf is a mid-block line (RxElseIf) that dedents its own
    // line then re-indents its body; also treating it as an opener would add a SECOND indent level, double-indenting
    // the ElseIf body (and pushing End If in with it). A block-If opener is `If <cond> Then` with nothing after Then.
    private static readonly Regex RxOpenerIf = new(
        @"^\s*if\b.+\bthen\s*('.*)?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerFor = new(
        @"^\s*for\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerDo = new(
        @"^\s*do(\s+(while|until)\b.*)?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerWhile = new(
        @"^\s*while\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerWith = new(
        @"^\s*with\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerSelect = new(
        @"^\s*select\s+case\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerEnum = new(
        @"^\s*(private\s+|public\s+)?enum\s+\w",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxOpenerType = new(
        @"^\s*(private\s+|public\s+)?type\s+\w",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Closers
    private static readonly Regex RxCloserEndSub      = new(@"^\s*end\s+sub\b",      RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserEndFunction  = new(@"^\s*end\s+function\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserEndProperty  = new(@"^\s*end\s+property\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserEndIf        = new(@"^\s*end\s+if\b",       RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserNext         = new(@"^\s*next\b",           RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserLoop         = new(@"^\s*loop\b",           RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserWend         = new(@"^\s*wend\b",           RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserEndWith      = new(@"^\s*end\s+with\b",     RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserEndSelect    = new(@"^\s*end\s+select\b",   RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserEndEnum      = new(@"^\s*end\s+enum\b",     RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCloserEndType      = new(@"^\s*end\s+type\b",     RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Mid-block lines that dedent then re-indent (Else, ElseIf, Case)
    private static readonly Regex RxElse    = new(@"^\s*else\s*$",     RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxElseIf  = new(@"^\s*elseif\b",    RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxCase    = new(@"^\s*case\b",      RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RxIfStart = new(@"^if\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxLineNumber = new(@"^\s*[0-9]+(?=\s|:|$)\s*:?", RegexOptions.Compiled);
    private static readonly Regex RxLabel = new(@"^\s*(\[[^\]\r\n]+\]|\p{L}\w*)\s*:(?!=)", RegexOptions.Compiled);
    private static readonly Regex RxStatementParts = new(
        """ "(?:""|[^"])*"? | \[[^\]\r\n]*\]? | \#[^#\r\n]*\# | (?:'|\bRem\b).* | := | : """,
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex RxHead = new(
        @"^((public|private|friend|static|global|declare|ptrsafe)\s+)*(sub|function|event|property\s+(get|let|set))\s",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxParameter = new(
        @"[(,]\s*((optional|byval|byref|paramarray)\s+)*(?<name>\p{L}\w*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    // Only a Type's field has its name in front of As with nothing before it.
    private static readonly Regex RxField = new(
        @"^(?<name>\p{L}\w*)\s*(\([^)]*\))?\s*\bas\s", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Formats the given VB6/VBA source code. Returns <c>null</c> if the
    /// formatted text is identical to the input (no edits needed).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The header and every member's attribute lines come back exactly as they were</b>
    /// (<see cref="VbProtectedRegions"/>; hexide-io/HexIDE#273 task 3.10). They are copied through untrimmed,
    /// and they are not classified, so they cannot move the indent either: a member attribute line sits inside
    /// a procedure, and the body after it must still be indented as the body. Formatting them would rewrite a
    /// form's layout on every save — its designer block is indented by three spaces, VB6 writes a trailing
    /// space after each <c>Begin</c> line, and a class header's <c>END</c> would be re-cased.
    /// </para>
    /// <para>
    /// <b>Every line keeps its own terminator.</b> The formatter used to join its output with <c>\n</c>, so a
    /// CRLF file came back LF on every line, and no VB6 file was ever "already formatted".
    /// </para>
    /// </remarks>
    public static string? Format(string source)
    {
        var lines = FormatLines(source);
        var sb = new StringBuilder(source.Length);
        foreach (var line in lines)
            sb.Append(line.Formatted).Append(line.Terminator);

        var result = sb.ToString();
        return result == source ? null : result;
    }

    /// <summary>
    /// The formatting answer as edits: one per run of consecutive lines whose text changes, each covering
    /// those lines' text and not their terminators. Empty when nothing changes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why not one edit spanning the document</b>, which is what this server used to send: a whole-document
    /// edit points inside the header even when the text it carries leaves the header alone, and the
    /// requirement is that no answer changes or points inside it. The formatter maps lines one to one — it
    /// never adds or removes a line — so the changed lines are found by comparing them in place, and a
    /// protected line is never changed, so no edit can cover one.
    /// </para>
    /// <para>
    /// A client applies the edits together, so the whole format is still one undo step in any client that
    /// groups an answer's edits, as the IDE does.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<VbFormattingEdit> Edits(string source)
    {
        var lines = FormatLines(source);
        var edits = new List<VbFormattingEdit>();

        var i = 0;
        while (i < lines.Count)
        {
            if (lines[i].Formatted == lines[i].Original)
            {
                i++;
                continue;
            }

            var first = i;
            var text = new StringBuilder(lines[i].Formatted);
            while (i + 1 < lines.Count && lines[i + 1].Formatted != lines[i + 1].Original)
            {
                text.Append(lines[i].Terminator).Append(lines[i + 1].Formatted);
                i++;
            }
            edits.Add(new VbFormattingEdit(
                new LspRange(new LspPosition(first, 0), new LspPosition(i, lines[i].Original.Length)),
                text.ToString()));
            i++;
        }
        return edits;
    }

    /// <summary>One line of the source: its text, its formatted text and the terminator it ends with.</summary>
    private readonly record struct FormattedLine(string Original, string Formatted, string Terminator);

    private readonly record struct Statement(string Text, bool EndsWithColon);

    private sealed record LogicalLine(
        int First, int Last, bool HasNumber, int LabelEnd, int CommentStart, bool HasContinuedString,
        List<Statement> Statements);

    private static List<FormattedLine> FormatLines(string source)
    {
        var regions = VbProtectedRegions.Of(source);
        var result = new List<FormattedLine>();

        var pos = 0;
        while (pos <= source.Length)
        {
            var (end, next) = VbTextHelpers.LineEnd(source, pos);
            var raw = source[pos..end];
            var terminator = source[end..next];

            result.Add(new FormattedLine(raw, raw, terminator));

            if (end == next)
                break;
            pos = next;
        }

        var logical = new List<LogicalLine>();
        var declaredNames = new HashSet<string>(regions.DesignerNames, StringComparer.OrdinalIgnoreCase);
        for (var first = 0; first < result.Count; first++)
        {
            // Copied through as it is, and not classified: it neither opens nor closes a block.
            if (regions.IsProtected(first))
                continue;

            var last = first;
            while (last + 1 < result.Count && !regions.IsProtected(last + 1)
                && VbProtectedRegions.EndsWithContinuation(result[last].Original))
                last++;

            var line = ReadLogicalLine(result, first, last);
            foreach (var statement in line.Statements)
            {
                VbProtectedRegions.AddDeclaredNames(statement.Text, declaredNames);
                AddParametersAndFields(statement.Text, declaredNames);
            }
            logical.Add(line);
            first = last;
        }

        var indent = 0;
        foreach (var line in logical)
            FormatLine(result, line, declaredNames, ref indent);
        return result;
    }

    private static void AddParametersAndFields(string statement, HashSet<string> names)
    {
        if (RxHead.IsMatch(statement))
        {
            foreach (Match parameter in RxParameter.Matches(statement))
                names.Add(parameter.Groups["name"].Value);
        }
        else if (RxField.Match(statement) is { Success: true } field)
            names.Add(field.Groups["name"].Value);
    }

    private static LogicalLine ReadLogicalLine(List<FormattedLine> lines, int first, int last)
    {
        var raw = lines[first].Original;
        var number = RxLineNumber.Match(raw);
        var text = first == last ? raw : JoinContinuedLines(lines, first, last);
        var labelEnd = number.Length;
        if (!number.ValueSpan.EndsWith(":"))
            labelEnd += LabelEnd(text[labelEnd..]);
        var statements = new List<Statement>();
        var start = labelEnd;
        var commentStart = text.Length;
        var hasContinuedString = false;
        for (var cursor = labelEnd; cursor < text.Length;)
        {
            var part = RxStatementParts.Match(text, cursor);
            if (!part.Success)
                break;
            cursor = part.Index + part.Length;
            var c = text[part.Index];
            // A pair of hashes may belong to two file numbers (#1146).
            if (c == '#' && LexerFor(part.Value).NextToken().Type != VisualBasic6Lexer.DATELITERAL)
                cursor = part.Index + 1;
            if (c is '\'' or 'R' or 'r')
            {
                commentStart = part.Index;
                break;
            }
            if (c == '"' && part.ValueSpan.Contains('\n'))
                hasContinuedString = true;
            if (c != ':' || part.Length != 1)
                continue;
            AddStatement(part.Index, endsWithColon: true);
            start = part.Index + 1;
        }
        AddStatement(commentStart, endsWithColon: false);

        return new LogicalLine(first, last, number.Success, labelEnd, commentStart, hasContinuedString, statements);

        void AddStatement(int end, bool endsWithColon)
        {
            var statement = text.AsSpan(start, end - start).Trim();
            if (!statement.IsEmpty)
                statements.Add(new Statement(statement.ToString().Replace('\n', ' '), endsWithColon));
        }
    }

    private static string JoinContinuedLines(List<FormattedLine> lines, int first, int last)
    {
        var joined = new StringBuilder();
        for (var i = first; i < last; i++)
        {
            var physical = lines[i].Original.AsSpan();
            var marker = physical.TrimEnd().Length - 1;
            joined.Append(physical[..marker]).Append(' ').Append(physical[(marker + 1)..]).Append('\n');
        }
        return joined.Append(lines[last].Original).ToString();
    }

    private static int LabelEnd(string line)
    {
        var candidate = RxLabel.Match(line);
        if (!candidate.Success)
            return 0;

        // Ask the grammar which bare words can be labels (#9121). In particular, Else: and DoEvents:
        // are statements, while a bracketed name or Error: can be a label.
        var parser = new VisualBasic6Parser(new CommonTokenStream(LexerFor(candidate.Value.TrimStart().Replace('\n', ' '))))
        {
            BuildParseTree = false,
            ErrorHandler = new BailErrorStrategy(),
        };
        parser.RemoveErrorListeners();
        try
        {
            parser.lineLabel();
            return parser.CurrentToken.Type == TokenConstants.EOF ? candidate.Length : 0;
        }
        catch (ParseCanceledException)
        {
            return 0;
        }
    }

    private static void FormatLine(List<FormattedLine> lines, LogicalLine line, HashSet<string> declaredNames, ref int indent)
    {
        var firstIndent = indent;
        for (var i = 0; i < line.Statements.Count; i++)
        {
            var (trimmed, endsWithColon) = line.Statements[i];
            // The colon-joined tail of a single-line If belongs to that If, including its Else.
            if (RxIfStart.IsMatch(trimmed) && (endsWithColon || !RxOpenerIf.IsMatch(trimmed)))
                break;

            // Check if this line is a closer (dedent before writing)
            var closeCount = IsCloser(trimmed) ? CloserCount(trimmed) : 0;
            var isMidBlock = closeCount == 0 && IsMidBlock(trimmed);
            indent = Math.Max(0, indent - (isMidBlock ? 1 : closeCount));
            if (i == 0)
                firstIndent = indent;

            // Re-indent after mid-block lines
            if (isMidBlock)
                indent++;

            // Check if this line is an opener (indent after writing)
            if (IsOpener(trimmed))
                indent++;
        }

        // Spaces within a continued string may be data. Leave the entire logical line as written.
        if (line.HasContinuedString)
            return;

        var firstRaw = lines[line.First].Original;
        var columns = line.LabelEnd > 0 ? 0 : firstIndent * IndentSize;
        // A continuation-only line still needs a space before the underscore.
        if (line.First < line.Last && firstRaw.AsSpan().Trim().SequenceEqual("_"))
            columns = Math.Max(1, columns);
        var delta = columns - IndentColumns(firstRaw);
        var offset = 0;
        for (var i = line.First; i <= line.Last; i++)
        {
            // Everything after the first physical line of a continued comment is comment text.
            if (offset > line.CommentStart)
                break;

            var raw = lines[i].Original;
            var trimmed = raw.TrimStart();
            var contentStart = offset + raw.Length - trimmed.Length;
            var codeLength = line.CommentStart - contentStart;
            offset += raw.Length + 1;
            if (i == line.First && line.HasNumber)
            {
                lines[i] = lines[i] with { Formatted = trimmed };
                continue;
            }

            // Normalize keyword casing in the trimmed line, and indent it
            var content = trimmed.TrimEnd();
            var start = Math.Clamp(line.LabelEnd - contentStart, 0, content.Length);
            var end = Math.Clamp(codeLength, start, content.Length);
            var formatted = content[..start] + NormalizeKeywords(content[start..end], declaredNames) + content[end..];
            var target = i == line.First ? columns : Math.Max(0, IndentColumns(raw) + delta);
            if (i < line.Last && formatted == "_")
                target = Math.Max(1, target);
            // A space in front of a dot or a ! decides what it belongs to, so it neither comes nor goes.
            if (i > line.First && formatted is ['.' or '!', ..])
                target = IndentColumns(raw) == 0 ? 0 : Math.Max(1, target);
            if (formatted.Length > 0)
                formatted = new string(' ', target) + formatted;
            lines[i] = lines[i] with { Formatted = formatted };
        }
    }

    private static int IndentColumns(string line)
    {
        var columns = 0;
        foreach (var c in line)
        {
            if (!char.IsWhiteSpace(c))
                break;
            columns += c == '\t' ? IndentSize - columns % IndentSize : 1;
        }
        return columns;
    }

    private static int CloserCount(string statement)
    {
        if (!RxCloserNext.IsMatch(statement) || !statement.Contains(','))
            return 1;

        return 1 + VbNextCounterList.Commas(LexerFor(statement).GetAllTokens()).Count;
    }

    private static VisualBasic6Lexer LexerFor(string text)
    {
        var lexer = new VisualBasic6Lexer(new AntlrInputStream(text));
        lexer.RemoveErrorListeners();
        return lexer;
    }

    // ── Indent classification ─────────────────────────────────────────────────

    private static bool IsOpener(string trimmed)
    {
        return RxOpenerSub.IsMatch(trimmed)
            || RxOpenerFunction.IsMatch(trimmed)
            || RxOpenerProperty.IsMatch(trimmed)
            || RxOpenerIf.IsMatch(trimmed)
            || RxOpenerFor.IsMatch(trimmed)
            || RxOpenerDo.IsMatch(trimmed)
            || RxOpenerWhile.IsMatch(trimmed)
            || RxOpenerWith.IsMatch(trimmed)
            || RxOpenerSelect.IsMatch(trimmed)
            || RxOpenerEnum.IsMatch(trimmed)
            || RxOpenerType.IsMatch(trimmed);
    }

    private static bool IsCloser(string trimmed)
    {
        return RxCloserEndSub.IsMatch(trimmed)
            || RxCloserEndFunction.IsMatch(trimmed)
            || RxCloserEndProperty.IsMatch(trimmed)
            || RxCloserEndIf.IsMatch(trimmed)
            || RxCloserNext.IsMatch(trimmed)
            || RxCloserLoop.IsMatch(trimmed)
            || RxCloserWend.IsMatch(trimmed)
            || RxCloserEndWith.IsMatch(trimmed)
            || RxCloserEndSelect.IsMatch(trimmed)
            || RxCloserEndEnum.IsMatch(trimmed)
            || RxCloserEndType.IsMatch(trimmed);
    }

    private static bool IsMidBlock(string trimmed)
    {
        return RxElse.IsMatch(trimmed)
            || RxElseIf.IsMatch(trimmed)
            || RxCase.IsMatch(trimmed);
    }

    // ── Keyword casing ────────────────────────────────────────────────────────

    private static string NormalizeKeywords(string line, HashSet<string> declaredNames)
    {
        // Walk the line, find identifier-like tokens, replace known keywords
        var sb = new StringBuilder(line.Length);
        int i = 0;
        bool inString = false;

        while (i < line.Length)
        {
            char c = line[i];

            // Track string literals — don't touch content inside quotes
            if (c == '"')
            {
                inString = !inString;
                sb.Append(c);
                i++;
                continue;
            }

            if (inString)
            {
                sb.Append(c);
                i++;
                continue;
            }

            // Comment — rest of line is untouched
            if (c == '\'')
            {
                sb.Append(line, i, line.Length - i);
                break;
            }

            if (c == '[')
            {
                var end = line.IndexOf(']', i + 1);
                end = end < 0 ? line.Length : end + 1;
                sb.Append(line, i, end - i);
                i = end;
                continue;
            }

            // Identifier / keyword token
            if (char.IsLetter(c) || c == '_')
            {
                int start = i;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_'))
                    i++;

                var token = line[start..i];
                if (KeywordMap.TryGetValue(token, out var canonical) && !declaredNames.Contains(token))
                    sb.Append(canonical);
                else
                    sb.Append(token);
                continue;
            }

            sb.Append(c);
            i++;
        }

        return sb.ToString();
    }
}

/// <summary>One edit of a formatting answer: the range it replaces and the text it puts there.</summary>
public readonly record struct VbFormattingEdit(LspRange Range, string NewText);
