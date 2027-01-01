using Antlr4.Runtime;
using HexIDE.Language;

namespace HexIDE.Runtime.Interpreter;

// Syntax-only block pairing, used only after a parse has failed. Measured messages: #4415.
internal static class ParseFailureMessage
{
    internal static (string Message, int Line) Classify(IRecognizer recognizer, int line)
        => Classify(recognizer, line, preprocessed: false);

    internal static (string Message, int Line) Classify(IRecognizer recognizer, int line, bool preprocessed)
    {
        if (recognizer is not VB6Parser parser || parser.TokenStream is not CommonTokenStream stream)
            return ("Syntax error", line);
        stream.Fill();
        var allTokens = stream.GetTokens();
        var statements = SplitStatements(allTokens);
        var blocks = new List<(int Kind, int Line)>();
        int? procedure = null;
        var procedureLine = 0;
        foreach (var (tokens, _, statementLine) in statements)
        {
            var first = tokens[0];
            var types = tokens.Select(t => t.Type).ToArray();
            var declaration = ProcedureDeclarationIndex(tokens);
            if (declaration >= 0)
            {
                if (types[^1] == VB6Lexer.LPAREN)
                    return ("Expected: identifier", first.Line);
                if (types[declaration] == VB6Lexer.FUNCTION && types[^1] == VB6Lexer.AS)
                    return ("Expected: type name", first.Line);
                // #8307: a following declaration exposes the missing End Sub. Report the open Sub.
                // #9025: the line is where the end belongs, even with a block still open.
                if (procedure is { } open && line >= first.Line)
                    return (ExpectedEnd(open), Math.Max(procedureLine, first.Line - 1));
                procedure = types[declaration];
                procedureLine = first.Line;
                blocks.Clear();
                continue;
            }
            if (first.Type is VB6Lexer.END_SUB or VB6Lexer.END_FUNCTION or VB6Lexer.END_PROPERTY)
            {
                if (procedure is null)
                    return first.Type == VB6Lexer.END_SUB
                        ? ("Invalid outside procedure", first.Line) : ("Syntax error", line);
                if (procedure == VB6Lexer.SUB && first.Type == VB6Lexer.END_FUNCTION && line >= first.Line)
                    return ("Expected End Sub", first.Line);
                if (blocks.Count > 0)
                {
                    // A broken line above the procedure's end comes before the open block, inside it too (measured, #8307).
                    if (line < first.Line)
                        return ("Syntax error", line);
                    var message = blocks[0].Kind == VB6Lexer.WHILE
                        && procedure == VB6Lexer.SUB && first.Type == VB6Lexer.END_SUB && line >= first.Line
                        ? "While without Wend" : Missing(blocks[0].Kind);
                    return (message, message == "Syntax error" ? line : first.Line);
                }
                procedure = null;
                continue;
            }
            // #5884: an unparsable directive survives preprocessing as an ordinary line.
            if (preprocessed && first.Line <= line && (first.Type is VB6Lexer.MACRO_IF or VB6Lexer.MACRO_ELSEIF
                || first.Type == VB6Lexer.HASH && types.Length > 1 && types[1] == VB6Lexer.CONST))
                return (procedure is null ? "Expected: expression" : "Syntax error", first.Line);
            if (procedure is null)
                continue;
            int? opener = first.Type switch
            {
                // At F5, If Then has a syntax error on its own line (#5236).
                VB6Lexer.IF when types.Length > 2 && types[^1] == VB6Lexer.THEN => VB6Lexer.IF,
                VB6Lexer.FOR when (types.Contains(VB6Lexer.EQ) && types.Contains(VB6Lexer.TO)) || types.Contains(VB6Lexer.EACH) => VB6Lexer.FOR,
                VB6Lexer.DO => VB6Lexer.DO,
                VB6Lexer.SELECT => VB6Lexer.SELECT,
                VB6Lexer.WITH => VB6Lexer.WITH,
                VB6Lexer.WHILE => VB6Lexer.WHILE,
                _ => null
            };
            if (opener is { } kind)
            {
                blocks.Add((kind, first.Line));
                continue;
            }
            var close = first.Type switch
            {
                VB6Lexer.END_IF or VB6Lexer.ELSE or VB6Lexer.ELSEIF => (VB6Lexer.IF, "End If without block If"),
                VB6Lexer.NEXT => (VB6Lexer.FOR, "Next without For"),
                VB6Lexer.LOOP => (VB6Lexer.DO, "Loop without Do"),
                VB6Lexer.END_SELECT or VB6Lexer.CASE => (VB6Lexer.SELECT, "Case without Select Case"),
                VB6Lexer.END_WITH => (VB6Lexer.WITH, "End With without With"),
                VB6Lexer.WEND => (VB6Lexer.WHILE, "Wend without While"),
                _ => (0, "")
            };
            if (close.Item1 == 0)
                continue;
            // An earlier malformed statement takes precedence; mixed-error precedence is unmeasured.
            // #8803 measured the closer on the same continued statement line.
            if (line < statementLine)
                return ("Syntax error", line);
            if (blocks.Count == 0 || blocks[^1].Kind != close.Item1)
            {
                if (first.Type is VB6Lexer.ELSEIF or VB6Lexer.END_SELECT)
                    return ("Syntax error", line);
                return (first.Type switch
                {
                    VB6Lexer.ELSE => "Else without If",
                    _ => close.Item2
                }, first.Line);
            }
            if (first.Type is not (VB6Lexer.ELSE or VB6Lexer.ELSEIF or VB6Lexer.CASE))
                blocks.RemoveAt(blocks.Count - 1);
        }
        // #8307: the end belongs on the module's last line, a blank one too. One line break after the text begins no further line (measured, 70 modules).
        var eofLine = allTokens[^1].Line;
        if (procedure is { } unterminated && line >= eofLine)
        {
            var lastLine = allTokens.Count > 1 && allTokens[^2].Text is [.., '\r' or '\n'] ? eofLine - 1 : eofLine;
            return (ExpectedEnd(unterminated), lastLine);
        }
        return ("Syntax error", line);
    }

    internal readonly record struct Statement(List<IToken> Tokens, IToken Separator, int LogicalLine);

    internal static List<Statement> SplitStatements(IEnumerable<IToken> tokens)
    {
        var statements = new List<Statement>();
        var statement = new List<IToken>();
        var line = 1;
        foreach (var token in tokens)
        {
            if (token.Type is VB6Lexer.NEWLINE or VB6Lexer.COLON or TokenConstants.EOF)
            {
                // Then followed by a colon is an inline If, even when its first arm is empty.
                if (token.Type == VB6Lexer.COLON && statement.Count > 0 && statement[^1].Type == VB6Lexer.THEN)
                    statement.Add(token);
                if (statement.Count > 0 && statement[0].Type == VB6Lexer.INTEGERLITERAL)
                    statement.RemoveAt(0);
                if (statement.Count > 0)
                    statements.Add(new Statement(statement, token, line));
                statement = new List<IToken>();
                if (token.Type == VB6Lexer.NEWLINE)
                    line = token.Line + SourceLines.Count(token.Text);
            }
            else if (token.Channel == TokenConstants.DefaultChannel && token.Type != VB6Lexer.WS)
                statement.Add(token);
        }
        return statements;
    }

    internal static int ProcedureDeclarationIndex(List<IToken> tokens)
    {
        var declaration = 0;
        while (declaration < tokens.Count && tokens[declaration].Type is VB6Lexer.PRIVATE or VB6Lexer.PUBLIC
                   or VB6Lexer.FRIEND or VB6Lexer.STATIC)
            declaration++;
        return declaration < tokens.Count && tokens[declaration].Type is VB6Lexer.SUB or VB6Lexer.FUNCTION
            or VB6Lexer.PROPERTY_GET or VB6Lexer.PROPERTY_LET or VB6Lexer.PROPERTY_SET ? declaration : -1;
    }

    private static string ExpectedEnd(int procedure) => procedure switch
    {
        VB6Lexer.SUB => "Expected End Sub",
        VB6Lexer.FUNCTION => "Expected End Function",
        _ => "Expected End Property"
    };

    private static string Missing(int kind) => kind switch
    {
        VB6Lexer.IF => "Block If without End If",
        VB6Lexer.FOR => "For without Next",
        VB6Lexer.DO => "Do without Loop",
        VB6Lexer.SELECT => "Select Case without End Select",
        VB6Lexer.WITH => "Expected End With",
        _ => "Syntax error"
    };
}
