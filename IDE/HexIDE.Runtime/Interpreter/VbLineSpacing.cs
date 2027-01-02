// SPDX-License-Identifier: MIT
// Copyright (C) 2027 The HexIDE Authors
// This file is part of HexIDE.

using System.Text;
using Antlr4.Runtime;
using HexIDE.Language;
using static VB6Lexer;

namespace HexIDE.Runtime.Interpreter;

/// <summary>Spaces the physical lines of a committed statement, using the editor measurements in #8329.</summary>
internal static class VbLineSpacing
{
    private const int BracketedName = -2;
    private const int Continuation = -3;

    private sealed record Part(int Kind, int Line, int Start, int End, string Text)
    {
        public int Close { get; set; } = -1;
        public bool Suffix { get; set; }
        public bool Unary { get; set; }
        public bool Member { get; set; }
        public bool Label { get; set; }
        public bool KeepColumn { get; set; }
        public bool SpaceBefore { get; set; }
        public bool TightAfter { get; set; }
        public bool KeepGap { get; set; }
    }

    internal static IReadOnlyList<TextChange> SpaceLine(IReadOnlyList<string> lines, int line, bool isClass, bool isVba64 = false)
    {
        var source = lines.Count == 1 ? lines[0] : string.Join('\n', lines);
        var tokens = Lex(source, isVba64);
        if (tokens is null || ReadParts(source, tokens) is not { Count: > 0 } parts || !Prepare(parts, isClass))
            return [];

        var edits = ChangesOnLine(parts, lines[line], line);
        if (edits.Count == 0) return edits;

        var changed = new StringBuilder(lines[line].Length + edits.Count);
        var end = 0;
        foreach (var edit in edits)
        {
            changed.Append(lines[line].AsSpan(end, edit.Offset - end)).Append(edit.Text);
            end = edit.Offset + edit.Length;
        }
        changed.Append(lines[line].AsSpan(end));
        var spaced = changed.ToString();
        var candidate = lines.Count == 1 ? spaced : string.Join('\n', lines.Select((text, i) => i == line ? spaced : text));
        return SameTokens(source, tokens, candidate, Lex(candidate, isVba64)) ? edits : [];
    }

    private static IList<IToken>? Lex(string source, bool isVba64)
    {
        var lexer = new VB6Lexer(new AntlrInputStream(source)) { IsVba64 = isVba64 };
        var errors = new LexerErrors();
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(errors);
        var tokens = lexer.GetAllTokens();
        return errors.Failed ? null : tokens;
    }

    private sealed class LexerErrors : IAntlrErrorListener<int>
    {
        public bool Failed { get; private set; }

        public void SyntaxError(TextWriter output, IRecognizer recognizer, int offendingSymbol,
            int line, int charPositionInLine, string msg, RecognitionException e) => Failed = true;
    }

    // The lexer sometimes includes gaps in a keyword and makes a continuation a WS token. The latter
    // still has to keep its channel: before a continued member access it can be hidden (#8630).
    private static bool SameTokens(string source, IList<IToken> before, string candidate, IList<IToken>? after)
    {
        if (after is null) return false;
        var left = 0;
        var right = 0;
        while (true)
        {
            while (left < before.Count && IsBlankToken(source, before[left])) left++;
            while (right < after.Count && IsBlankToken(candidate, after[right])) right++;
            if (left == before.Count || right == after.Count)
                return left == before.Count && right == after.Count;

            var old = before[left++];
            var next = after[right++];
            if (old.Type != next.Type || old.Channel != next.Channel)
                return false;
            var a = TokenText(source, old);
            var b = TokenText(candidate, next);
            if (!a.SequenceEqual(b) && (old.Type is STRINGLITERAL or COMMENT or BRACKETED_BANG_KEY || !SameWithoutBlanks(a, b)))
                return false;
        }
    }

    private static ReadOnlySpan<char> TokenText(string source, IToken token) =>
        source.AsSpan(token.StartIndex, token.StopIndex + 1 - token.StartIndex);

    private static bool IsBlankToken(string source, IToken token) =>
        token.Type == WS && !TokenText(source, token).Contains('_');

    private static bool SameWithoutBlanks(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        while (true)
        {
            while (!a.IsEmpty && IsBlank(a[0])) a = a[1..];
            while (!b.IsEmpty && IsBlank(b[0])) b = b[1..];
            if (a.IsEmpty || b.IsEmpty) return a.IsEmpty && b.IsEmpty;
            if (a[0] != b[0]) return false;
            a = a[1..];
            b = b[1..];
        }
    }

    private static List<Part>? ReadParts(string source, IList<IToken> tokens)
    {
        var parts = new List<Part>();
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            var start = token.StartIndex;
            var end = token.StopIndex + 1;
            var line = token.Line - 1;
            var column = token.Column;
            if (token.Type == L_SQUARE_BRACKET)
            {
                var close = source.IndexOf(']', start + 1);
                if (close < 0 || source.AsSpan(start, close - start).Contains('\n')) return null;
                while (i + 1 < tokens.Count && tokens[i + 1].StartIndex <= close) i++;
                if (tokens[i].StopIndex != close) return null;
                parts.Add(new(BracketedName, line, column, column + close + 1 - start, source[start..(close + 1)]));
                continue;
            }
            if (token.Type == COMMENT)
            {
                // A comment continued onto the next line owns that text as well.
                if (source.AsSpan(start, end - start).Contains('\n')) return null;
                if (source[start] == ':')
                {
                    parts.Add(new(COLON, line, column, column + 1, ":"));
                    start++;
                    column++;
                }
                parts.Add(new(COMMENT, line, column, column + end - start, source[start..end]));
                continue;
            }
            if (token.Type == WS)
            {
                for (var p = start; p < end; p++, column++)
                {
                    if (source[p] == '_') parts.Add(new(Continuation, line, column, column + 1, "_"));
                    if (source[p] == '\n')
                    {
                        line++;
                        column = -1;
                    }
                }
                continue;
            }
            // Format one statement at a time, with measured continuations between its tokens.
            if (token.Type == NEWLINE || source.AsSpan(start, end - start).Contains('\n')) return null;
            parts.Add(new(token.Type, line, column, column + end - start, source[start..end]));
        }
        return parts;
    }

    private static bool Prepare(List<Part> parts, bool isClass)
    {
        var code = parts.Where(p => p.Kind is not (Continuation or COMMENT)).ToArray();
        if (!MatchParentheses(code)) return false;
        if (code.Length == 0) return true;

        var start = 0;
        if (code.Length > 1 && code[0].Kind == INTEGERLITERAL && code[0].Text.All(char.IsAsciiDigit))
        {
            code[0].Label = true;
            if (code[1].Kind != COLON) code[1].KeepColumn = true;
            start++;
        }
        if (code.Length > start + 1 && code[start + 1].Kind == COLON && code[start].Kind == IDENTIFIER)
            code[start].Label = true;

        for (var stop = start; stop <= code.Length; stop++)
        {
            if (stop < code.Length && code[stop].Close >= 0)
            {
                stop = code[stop].Close;
                continue;
            }
            if (stop < code.Length && code[stop].Kind is not (COLON or THEN or ELSE)) continue;
            if (stop > start && stop < code.Length && code[stop].Kind == ELSE
                && IsLiteral(code[stop - 1].Kind) && Gap(code[stop - 1], code[stop]) == 0)
                return false;
            if (stop > start)
            {
                var hasThen = stop < code.Length && code[stop].Kind == THEN;
                if (!PrepareStatement(code.AsSpan(start, stop - start), isClass, hasThen)) return false;
            }
            if (stop < code.Length && code[stop].Kind == COLON && stop + 1 < code.Length)
            {
                var next = code[stop + 1];
                next.KeepColumn |= next.Kind != COLON && next.Line == code[stop].Line && (Gap(code[stop], next) > 1
                    || stop > 0 && (code[stop - 1].Label || stop == 1 && code[0].Kind == BEEP));
            }
            start = stop + 1;
        }
        return true;
    }

    private static bool MatchParentheses(Part[] parts)
    {
        var opens = new Stack<Part>();
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part.Kind == LPAREN) opens.Push(part);
            if (part.Kind == RPAREN)
            {
                if (!opens.TryPop(out var open)) return false;
                open.Close = i;
            }
        }
        return opens.Count == 0;
    }

    private static bool PrepareStatement(ReadOnlySpan<Part> code, bool isClass, bool hasThen)
    {
        var head = code[0].Kind;
        var modifiers = 0;
        while (modifiers < code.Length && code[modifiers].Kind is PUBLIC or PRIVATE or FRIEND or GLOBAL or STATIC)
        {
            if (code[modifiers].Kind == FRIEND && !isClass) return false;
            modifiers++;
        }
        if (modifiers == code.Length) return false;
        var declared = code[modifiers].Kind;
        if (declared == EVENT && !isClass || head == RAISEEVENT && !isClass) return false;

        var signature = declared is SUB or FUNCTION or PROPERTY_GET or PROPERTY_SET or PROPERTY_LET or EVENT;
        var nativeDeclaration = declared == DECLARE;
        var declaration = modifiers > 0 || declared is DIM or CONST || DeclaresField(code);
        if (head is IF or ELSEIF or MACRO_IF or MACRO_ELSEIF && !hasThen
            || head is END && code.Length > 1
            || head is NEXT && code.Length > 1 && IsLiteral(code[1].Kind)
            || head is CALL or LET or SET or DIM or SUB && code.Length == 1
            || head == IMPLEMENTS && !isClass)
            return false;

        var callee = CalleeEnd(code);
        var implicitCall = !declaration && !signature && callee >= 0;
        var print = head == PRINT || callee >= 0 && code[callee].Kind == PRINT;
        var drawing = implicitCall && callee > 0 && code[callee].Kind is LINE or SCALE or CIRCLE or PSET;
        var range = drawing && code[callee].Kind is LINE or SCALE;
        var depth = 0;
        var operand = false;
        var needsOperand = false;
        var openingArgument = false;
        // Follow the tokens to recognise operands, calls and unfinished expressions.
        for (var i = 0; i < code.Length; i++)
        {
            var part = code[i];
            var kind = part.Kind;
            var prev = i > 0 ? code[i - 1] : null;
            var next = i + 1 < code.Length ? code[i + 1] : null;
            var adjacent = prev is not null && Gap(prev, part) == 0;
            if (kind is DOT or EXCLAMATIONMARK or BRACKETED_BANG_KEY)
            {
                var hasKey = (kind == BRACKETED_BANG_KEY || next is not null && IsName(next.Kind));
                if (kind == EXCLAMATIONMARK && !hasKey && operand && adjacent)
                {
                    part.Suffix = true;
                    continue;
                }
                var expressionFollows = prev is not null && ExpressionFollows(prev.Kind);
                var acrossContinuation = prev is not null && prev.Line < part.Line;
                if (!hasKey || operand && !adjacent && !acrossContinuation && !expressionFollows
                    && i != callee + 1 && !(head == DOT && kind == DOT))
                    return false;
                part.Member = operand && !expressionFollows && (adjacent || acrossContinuation);
                if (kind == BRACKETED_BANG_KEY)
                {
                    operand = true;
                    needsOperand = false;
                }
                else
                {
                    if (kind == EXCLAMATIONMARK && operand && next is not null && Gap(part, next) != 0
                        && (adjacent || i > callee + 1)) return false;
                    operand = false;
                    needsOperand = true;
                    part.TightAfter = true;
                }
                continue;
            }
            if (IsSuffix(kind) && prev is not null && operand && adjacent && IsName(prev.Kind))
            {
                // Print#1 and the other file statements use a file number, while x# is a type sign.
                if (kind != HASH || !IsFileStatement(head) && i != callee + 1)
                {
                    part.Suffix = true;
                    continue;
                }
            }
            if (kind == LPAREN)
            {
                var empty = next?.Kind == RPAREN;
                var firstArgument = implicitCall && i == callee + 1;
                var chained = firstArgument && ClosingParenthesis(code, i) is var close
                    && close + 1 < code.Length && code[close + 1].Kind == LPAREN;
                part.SpaceBefore = firstArgument && !empty || prev is not null && (prev.Kind is NOT or IF or ELSEIF or MACRO_IF
                    or MACRO_ELSEIF or ON or WHILE or UNTIL or CASE or WITH or TO or AS or AND or OR or XOR or EQV or IMP or MOD or IS or LIKE
                    || prev.Kind == STEP && !drawing || IsTakesExpression(prev.Kind) && i == 1
                    || nativeDeclaration && prev.Kind == STRINGLITERAL);
                part.KeepGap = firstArgument && empty || chained || openingArgument && prev?.Kind == RPAREN;
                if (firstArgument) openingArgument = true;
                depth++;
                operand = false;
                needsOperand = false;
                continue;
            }
            if (kind == RPAREN)
            {
                if (needsOperand || prev?.Kind == COMMA) return false;
                depth--;
                operand = true;
                continue;
            }
            if (kind is COMMA or SEMICOLON)
            {
                if (needsOperand || kind == SEMICOLON && !print) return false;
                part.SpaceBefore = implicitCall && i == callee + 1;
                part.Member = next is null && prev?.Kind == COMMA;
                operand = false;
                continue;
            }
            if (kind == HASH)
            {
                part.TightAfter = true;
                operand = false;
                needsOperand = true;
                continue;
            }
            if (IsOperator(kind))
            {
                if (kind == AMPERSAND && next is not null && IsLiteral(next.Kind) && char.IsAsciiDigit(next.Text[0])
                    && Gap(part, next) == 0) return false;
                var prefix = !operand || implicitCall && i == callee + 1 || prev is not null && ExpressionFollows(prev.Kind);
                part.Unary = prefix && kind is MINUS or PLUS;
                var caseComparison = prev?.Kind is CASE or IS && kind is GT or LT or GEQ or LEQ or NEQ or EQ;
                if (prefix && !part.Unary && !caseComparison && !(head == CASE && kind == IS)) return false;
                if (kind == ASSIGN && openingArgument && depth == 1) return false;
                if (range && depth == 0 && kind == MINUS && prev?.Kind == RPAREN && next?.Kind is LPAREN or STEP)
                {
                    part.Member = true;
                    part.TightAfter = true;
                }
                if (kind == MINUS && head is DEFINT or DEFLNG or DEFSNG or DEFDBL or DEFCUR or DEFSTR or DEFOBJ or DEFVAR or DEFBOOL or DEFBYTE or DEFDATE)
                {
                    part.Member = true;
                    part.TightAfter = true;
                }
                if (kind == MULT && signature && prev?.Kind == STRING)
                {
                    part.Member = true;
                    part.TightAfter = true;
                }
                operand = false;
                needsOperand = true;
                continue;
            }
            if (kind is AS or TO or STEP or IN or NOT or NEW or TYPEOF or ADDRESSOF)
            {
                if (kind == ADDRESSOF && !implicitCall || kind == NEW && signature && prev?.Kind == AS) return false;
                part.KeepColumn = kind == AS && declaration && !signature && !nativeDeclaration && depth == 0
                    && prev is not null && Gap(prev, part) > 1;
                operand = false;
                needsOperand = true;
                continue;
            }
            if (!IsName(kind) && !IsLiteral(kind)) return false;
            var keyword = kind != IDENTIFIER && kind != BracketedName && !IsLiteral(kind);
            if (operand && !(implicitCall && i == callee + 1) && !(head == PRINT && i == 1)
                && !(keyword && (IsStatementWord(kind, head) || nativeDeclaration && kind is LIB or ALIAS))
                && !(prev is not null && IsPhrasePrefix(prev.Kind, head)))
                return false;
            operand = true;
            needsOperand = false;
        }
        return !needsOperand;
    }

    private static int CalleeEnd(ReadOnlySpan<Part> code)
    {
        var i = code[0].Kind is DOT or EXCLAMATIONMARK ? 1 : 0;
        if (i >= code.Length || !IsName(code[i].Kind)
            || i == 0 && code[0].Kind is not (IDENTIFIER or BracketedName or ME)) return -1;

        while (++i < code.Length)
        {
            var part = code[i];
            if (part.Kind == LPAREN)
            {
                // In a.b(1).Foo(2), the first parentheses belong to the receiver and the second start Foo's argument.
                var close = ClosingParenthesis(code, i);
                while (close + 1 < code.Length && code[close + 1].Kind == LPAREN)
                    close = ClosingParenthesis(code, close + 1);
                if (close + 1 < code.Length && code[close + 1].Kind is DOT or EXCLAMATIONMARK)
                {
                    i = close;
                    continue;
                }
                if (close + 1 < code.Length && code[close + 1].Kind == EQ) return -1;
                return i - 1;
            }
            if (part.Kind is DOT or EXCLAMATIONMARK && i + 1 < code.Length && IsName(code[i + 1].Kind)
                && Gap(code[i - 1], part) == 0)
            {
                i++;
                continue;
            }
            if (IsSuffix(part.Kind) && Gap(code[i - 1], part) == 0) continue;
            return part.Kind == EQ ? -1 : i - 1;
        }
        return i - 1;
    }

    private static bool DeclaresField(ReadOnlySpan<Part> code)
    {
        if (code[0].Kind is not (IDENTIFIER or BracketedName)) return false;
        var next = code.Length > 1 && code[1].Kind == LPAREN ? ClosingParenthesis(code, 1) + 1 : 1;
        return next < code.Length && code[next].Kind == AS;
    }

    private static int ClosingParenthesis(ReadOnlySpan<Part> code, int open)
    {
        var depth = 1;
        for (var i = open + 1; i < code.Length; i++)
        {
            if (code[i].Kind == LPAREN) depth++;
            if (code[i].Kind == RPAREN && --depth == 0) return i;
        }
        return code.Length - 1;
    }

    private static List<TextChange> ChangesOnLine(List<Part> parts, string text, int line)
    {
        var edits = new List<TextChange>();
        var originalColumn = 0;
        var spacedColumn = 0;
        var end = 0;
        Part? prev = null;
        foreach (var part in parts)
        {
            if (part.Line != line) continue;
            var oldGap = Advance(originalColumn, text.AsSpan(end, part.Start - end)) - originalColumn;
            originalColumn += oldGap;
            var width = prev is null ? part.Label ? 0 : originalColumn : GapWidth(prev, part);
            // Keep the measured column unless the spaces already emitted push this token past it.
            if (prev is not null && (part.KeepColumn || part.Kind == COMMENT
                && (part.Text[0] == '\'' || prev.Kind != COLON || prev.KeepColumn || oldGap > 1)))
                width = Math.Max(width, originalColumn - spacedColumn);
            if (part.KeepGap)
                width = oldGap;
            AddGap(edits, text, end, part.Start, Math.Max(0, width));
            spacedColumn += Math.Max(0, width);
            originalColumn = Advance(originalColumn, part.Text);
            if (part.Kind is COMMENT or STRINGLITERAL or BRACKETED_BANG_KEY or BracketedName)
                spacedColumn = Advance(spacedColumn, part.Text);
            else
                spacedColumn += SpaceKeyword(edits, text, part);
            end = part.End;
            prev = part;
        }

        if (prev is not null && prev.Kind != COMMENT) AddGap(edits, text, end, text.Length, 0);
        return edits;
    }

    private static int SpaceKeyword(List<TextChange> edits, string text, Part part)
    {
        var width = part.End - part.Start;
        for (var at = part.Start; at < part.End; at++)
        {
            if (!IsBlank(text[at])) continue;
            var start = at;
            while (at + 1 < part.End && IsBlank(text[at + 1])) at++;
            var gap = part.Kind == DATELITERAL && (text[start - 1] == '#' || text[at + 1] == '#') ? 0 : 1;
            AddGap(edits, text, start, at + 1, gap);
            width -= at + 1 - start - gap;
        }
        return width;
    }

    private static void AddGap(List<TextChange> edits, string text, int from, int to, int width)
    {
        var old = text.AsSpan(from, to - from);
        if (old.Length == width && !old.Contains('\t')) return;
        edits.Add(new(from, to - from, new string(' ', width)));
    }

    private static int GapWidth(Part prev, Part part)
    {
        if (part.Kind is COMMENT or Continuation) return 1;
        if (part.Suffix || part.Member || prev.TightAfter || prev.Unary || prev.Kind is LPAREN or ASSIGN
            || part.Kind is RPAREN or COLON or ASSIGN) return 0;
        if (part.Kind is COMMA or SEMICOLON)
            return part.SpaceBefore || prev.Kind is COMMA or SEMICOLON or PRINT ? 1 : 0;
        if (part.Kind == LPAREN && (prev.Suffix || !part.SpaceBefore && !IsOperator(prev.Kind)
            && prev.Kind is not (COMMA or SEMICOLON or COLON or THEN or ELSE))) return 0;
        return 1;
    }

    private static int Gap(Part a, Part b) => a.Line == b.Line ? b.Start - a.End : 1;

    private static int Advance(int column, ReadOnlySpan<char> text)
    {
        foreach (var c in text)
            column += c == '\t' ? 8 - column % 8 : 1;
        return column;
    }

    private static bool IsBlank(char c) => c is ' ' or '\t';

    private static bool IsLiteral(int kind) => kind is STRINGLITERAL or DATELITERAL or INTEGERLITERAL or DOUBLELITERAL or HEXLITERAL or OCTALLITERAL;

    private static bool IsName(int kind) => kind is BracketedName or IDENTIFIER || kind is >= ACCESS and <= XOR;

    private static bool IsSuffix(int kind) => kind is DOLLAR or PERCENT or AMPERSAND or AT or HASH or LONGLONGCHAR;

    private static bool IsOperator(int kind) => kind is PLUS or MINUS or MULT or DIV or IDIV or EQ or LT or GT or LEQ or GEQ or NEQ
        or AMPERSAND or POW or ASSIGN || IsWordOperator(kind);

    private static bool IsWordOperator(int kind) => kind is AND or OR or XOR or EQV or IMP or MOD or LIKE or IS;

    private static bool IsFileStatement(int kind) => kind is PRINT or WRITE or INPUT or LINE_INPUT or OPEN or CLOSE or GET or PUT
        or SEEK or WIDTH or LOCK or UNLOCK;

    private static bool IsTakesExpression(int kind) => kind is PRINT or ERROR or KILL or LOAD or UNLOAD or NAME or ERASE
        or CHDIR or CHDRIVE or SENDKEYS or APPACTIVATE;

    private static bool ExpressionFollows(int kind) => kind is IF or ELSEIF or MACRO_IF or MACRO_ELSEIF or PRINT or CASE
        or SET or LET or GOTO or GOSUB or WHILE or UNTIL or WITH;

    private static bool IsStatementWord(int kind, int head) => kind switch
    {
        AS or GOTO or GOSUB => true,
        FOR or LEN or ACCESS or INPUT or OUTPUT or RANDOM or BINARY or APPEND or READ or WRITE or READ_WRITE
            or SHARED or LOCK_READ or LOCK_WRITE or LOCK_READ_WRITE => head == OPEN,
        ELSE => head == CASE,
        _ => false,
    };

    private static bool IsPhrasePrefix(int kind, int head) => kind is PUBLIC or PRIVATE or GLOBAL or FRIEND or STATIC or CONST or DIM
        or DECLARE or SUB or FUNCTION or PROPERTY_GET or PROPERTY_SET or PROPERTY_LET or EVENT or WITHEVENTS or TYPE or ENUM
        or LIB or ALIAS or BYVAL or BYREF or OPTIONAL or PARAMARRAY or IMPLEMENTS or FOR or EACH or SELECT or CASE or DO or LOOP
        or UNTIL or WHILE or IF or ELSEIF or MACRO_IF or MACRO_ELSEIF or WITH or CALL or LET or SET or LSET or RSET
        or REDIM or PRESERVE or RAISEEVENT or NEXT or GOTO or GOSUB or ON or ON_ERROR or RESUME or PRINT or HASH
        or OPTION_BASE or OPTION_COMPARE or DEFINT or DEFLNG or DEFSNG or DEFDBL or DEFCUR or DEFSTR or DEFOBJ or DEFVAR
        or DEFBOOL or DEFBYTE or DEFDATE
        || IsTakesExpression(kind) && kind == head || IsFileStatement(kind) && kind == head
        || head == OPEN && kind is FOR or INPUT or OUTPUT or RANDOM or BINARY or APPEND or ACCESS or READ or WRITE or READ_WRITE or SHARED or LEN
        || head == ON_ERROR && kind is GOTO or RESUME
        || head == RESUME && kind == NEXT;
}
