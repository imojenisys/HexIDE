// SPDX-License-Identifier: MIT
// Copyright (C) 2026 The HexIDE Authors

using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using static VisualBasic6Parser;

namespace HexIDE.VbLspServer;

/// <summary>
/// <c>Next j, i</c> closes two loops at once, and vb6.exe runs it as <c>Next j: Next i</c>, for For and For Each alike
/// (measured, #2393). No grammar rule can say that: the outer loop has no Next of its own, and how many loops one Next
/// closes depends on how many names it lists. So before the parse each comma in such a list becomes a statement
/// separator followed by a Next of its own, at the comma's position, and every other token keeps the position it had.
/// </summary>
/// <remarks>
/// Only a list VB6 compiles is expanded: a Next that starts a statement, then counters separated by commas.
/// <c>Next j,</c> and <c>Next , i</c> are left as they are, and stay the syntax errors vb6.exe reports. The interpreter's grammar has the same expansion, in <c>NextCounterList</c>.
/// A counter can be an array's element, a Type's field and a module's variable as well (measured, #7884 and #8943).
/// </remarks>
internal static class VbNextCounterList
{
    // #8305 and #2393: the parse pairs every Next, including those expanded from a list, with the loop it closes.
    internal static void CheckNames(StartRuleContext tree, IList<IToken> tokens, List<LspDiagnostic> diagnostics,
        VbProtectedRegions? protectedRegions)
    {
        // Under Option Explicit an undeclared name takes precedence. This check has only the two spellings.
        if (!tokens.Any(token => token.Type == NEXT) || tokens.Any(token => token.Type == OPTION_EXPLICIT))
            return;

        var pending = new Stack<IParseTree>();
        pending.Push(tree);
        while (pending.TryPop(out var node))
        {
            if (node is ITerminalNode { Symbol: { Type: NEXT } next, Parent: var loop }
                && NamesOf(loop) is ({ } counter, { } named)
                && !PlainName(counter).Equals(PlainName(named), StringComparison.OrdinalIgnoreCase))
            {
                // A synthetic Next occupies a comma. In that case underline its name in the source list.
                var first = next.StartIndex == next.StopIndex ? named.Start : next;
                var last = named.Stop;
                if (protectedRegions?.IsProtected(first.Line - 1) != true)
                    diagnostics.Add(new LspDiagnostic(
                        new LspRange(new LspPosition(first.Line - 1, first.Column),
                            new LspPosition(last.Line - 1, last.Column + last.Text.Length)),
                        "Invalid Next control variable reference", 1));
            }

            if (node is ValueStmtContext)
                continue;
            for (var i = node.ChildCount - 1; i >= 0; i--)
                pending.Push(node.GetChild(i));
        }
    }

    private static (AmbiguousIdentifierContext?, AmbiguousIdentifierContext?) NamesOf(IParseTree loop) => loop switch
    {
        ForNextStmtContext { } counted when counted.iCS_S_VariableOrProcedureCall() is { } counter
            && counter.dictionaryCallStmt() is null && counted.asTypeClause() is null =>
            (counter.ambiguousIdentifier(), counted.ambiguousIdentifier()),
        ForEachStmtContext { element: { } element } each => (element, each.ambiguousIdentifier(1)),
        _ => default,
    };

    private static ReadOnlySpan<char> PlainName(AmbiguousIdentifierContext identifier)
    {
        var name = identifier.GetText().AsSpan();
        if (name.Length < 3 || name[0] != '[' || name[^1] != ']' || !char.IsLetter(name[1]))
            return name;
        foreach (var character in name[2..^1])
            if (!char.IsLetterOrDigit(character) && character != '_')
                return name;
        return name[1..^1];
    }

    /// <summary>The lexer's tokens, with each comma of a Next's counter list expanded, and a line number on a closing line
    /// hidden (<see cref="VbClosingLineNumbers"/>). Lexing happens here, so the lexer's error listeners must be attached
    /// first.</summary>
    public static CommonTokenStream Tokens(VisualBasic6Lexer lexer)
    {
        var tokens = lexer.GetAllTokens();
        VbClosingLineNumbers.Hide(tokens);
        var commas = Commas(tokens);
        if (commas.Count == 0)
            return new CommonTokenStream(new ListTokenSource(tokens));
        var expanded = new List<IToken>(tokens.Count + 3 * commas.Count);
        for (var i = 0; i < tokens.Count; i++)
        {
            if (!commas.Contains(i))
            {
                expanded.Add(tokens[i]);
                continue;
            }
            expanded.Add(Synthetic(tokens[i], VisualBasic6Lexer.COLON, null));
            expanded.Add(Synthetic(tokens[i], VisualBasic6Lexer.NEXT, "Next"));
            // The grammar wants one space between Next and its name: the comma's own, past a line continuation.
            var after = i + 1;
            while (after < tokens.Count && tokens[after].Channel != TokenConstants.DefaultChannel)
                after++;
            if (after < tokens.Count && tokens[after].Type != VisualBasic6Lexer.WS)
                expanded.Add(Synthetic(tokens[i], VisualBasic6Lexer.WS, " "));
        }
        return new CommonTokenStream(new ListTokenSource(expanded));
    }

    // The indexes of the commas to expand.
    private static HashSet<int> Commas(IList<IToken> tokens)
    {
        var commas = new HashSet<int>();
        for (var k = 0; k < tokens.Count; k++)
        {
            if (tokens[k].Type != VisualBasic6Lexer.NEXT || !StartsStatement(tokens, k) || Skip(tokens, k + 1) == k + 1)
                continue;
            ReadList(tokens, Skip(tokens, k + 1), commas);
        }
        return commas;
    }

    // The names up to the first thing that isn't one, which the parser then reports.
    private static void ReadList(IList<IToken> tokens, int p, HashSet<int> commas)
    {
        var comma = -1;
        for (var end = SkipCounter(tokens, p); end != p; end = SkipCounter(tokens, p))
        {
            if (comma >= 0)
                commas.Add(comma);
            if (end >= tokens.Count || tokens[end].Type != VisualBasic6Lexer.COMMA)
                return;
            comma = end;
            p = Skip(tokens, end + 1);
        }
    }

    // Past one counter: `i`, `i%`, `a(1)`, `t.N`, `u(1).I.K`, `Module1.i`, and `.N` inside a With (measured, #7884 and #8943).
    private static int SkipCounter(IList<IToken> tokens, int p)
    {
        var start = p;
        if (p < tokens.Count && tokens[p].Type == VisualBasic6Lexer.DOT)
            p++;
        if (!IsName(tokens, p))
            return start;
        while (true)
        {
            p = EndOfName(tokens, p);
            p = Skip(tokens, IsTypeHint(tokens, p + 1) ? p + 2 : p + 1);
            if (p < tokens.Count && tokens[p].Type == VisualBasic6Lexer.LPAREN)
                p = SkipIndex(tokens, p);
            if (p >= tokens.Count || tokens[p].Type != VisualBasic6Lexer.DOT || !IsName(tokens, p + 1))
                return p;
            p++;
        }
    }

    // `[i]` is the counter i.
    private static int EndOfName(IList<IToken> tokens, int p)
    {
        if (tokens[p].Type != VisualBasic6Lexer.L_SQUARE_BRACKET)
            return p;
        for (var end = p + 1; end < tokens.Count && tokens[end].Type is not (VisualBasic6Lexer.NEWLINE or VisualBasic6Lexer.COLON or VisualBasic6Lexer.COMMA or TokenConstants.EOF); end++)
            if (tokens[end].Type == VisualBasic6Lexer.R_SQUARE_BRACKET)
                return end;
        return p;
    }

    // Commas inside the index belong to the counter, including those in a nested call.
    private static int SkipIndex(IList<IToken> tokens, int open)
    {
        var depth = 1;
        for (var p = open + 1; p < tokens.Count; p++)
        {
            var at = tokens[p];
            if (at.Channel != TokenConstants.DefaultChannel)
                continue;
            if (at.Type is VisualBasic6Lexer.NEWLINE or VisualBasic6Lexer.COLON)
                break;
            if (at.Type == VisualBasic6Lexer.LPAREN)
                depth++;
            else if (at.Type == VisualBasic6Lexer.RPAREN && --depth == 0)
                return Skip(tokens, p + 1);
        }
        return open;
    }

    // Past white space and the hidden channel: a line continuation, a comment.
    private static int Skip(IList<IToken> tokens, int p)
    {
        while (p < tokens.Count && (tokens[p].Type == VisualBasic6Lexer.WS || tokens[p].Channel != TokenConstants.DefaultChannel))
            p++;
        return p;
    }

    private static int SkipBack(IList<IToken> tokens, int p)
    {
        while (p >= 0 && (tokens[p].Type == VisualBasic6Lexer.WS || tokens[p].Channel != TokenConstants.DefaultChannel))
            p--;
        return p;
    }

    // At the start of the module, after a line break or a colon, or after a line number that starts its line.
    private static bool StartsStatement(IList<IToken> tokens, int k)
    {
        var p = SkipBack(tokens, k - 1);
        if (p >= 0 && tokens[p].Type == VisualBasic6Lexer.INTEGERLITERAL)
            p = SkipBack(tokens, p - 1);
        return p < 0 || tokens[p].Type is VisualBasic6Lexer.NEWLINE or VisualBasic6Lexer.COLON;
    }

    private static bool IsName(IList<IToken> tokens, int p) =>
        p < tokens.Count && tokens[p].Type is not (VisualBasic6Lexer.NEWLINE or VisualBasic6Lexer.COLON or VisualBasic6Lexer.COMMA or VisualBasic6Lexer.WS
            or VisualBasic6Lexer.LPAREN or TokenConstants.EOF) && !IsTypeHint(tokens, p);

    private static bool IsTypeHint(IList<IToken> tokens, int p) =>
        p < tokens.Count && tokens[p].Type is VisualBasic6Lexer.AMPERSAND or VisualBasic6Lexer.AT or VisualBasic6Lexer.DOLLAR or VisualBasic6Lexer.EXCLAMATIONMARK
            or VisualBasic6Lexer.HASH or VisualBasic6Lexer.PERCENT;

    private static CommonToken Synthetic(IToken comma, int type, string? text)
    {
        var token = new CommonToken(comma) { Type = type };
        if (text is not null)
            token.Text = text;
        return token;
    }
}
