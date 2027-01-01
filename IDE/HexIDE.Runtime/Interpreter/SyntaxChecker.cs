using System.IO;
using Antlr4.Runtime;
using Antlr4.Runtime.Atn;
using Antlr4.Runtime.Misc;
using Antlr4.Runtime.Tree;
using HexIDE.Runtime.Interpreter.ConditionalCompilation;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Interpreter;

public partial class SyntaxChecker : IAntlrErrorListener<IToken>, IAntlrErrorListener<int>
{
    private bool preprocessed;

    public void SyntaxError(TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line, int charPositionInLine,
        string msg, RecognitionException e)
    {
        var diagnostic = ParseFailureMessage.Classify(recognizer, line, preprocessed);
        throw new VBCompileErrorException(diagnostic.Message)
        {
            Line = diagnostic.Line,
            ParserDetail = $"Parser: {SyntaxErrorText.Of(msg)} in line {line}:{charPositionInLine}\nOffending symbol: {offendingSymbol.Text}"
        };
    }

    public void SyntaxError(TextWriter output, IRecognizer recognizer, int offendingSymbol, int line, int charPositionInLine,
        string msg, RecognitionException e)
    {
        var diagnostic = ParseFailureMessage.Classify(recognizer, line, preprocessed);
        throw new VBCompileErrorException(diagnostic.Message)
        {
            Line = diagnostic.Line,
            ParserDetail = $"Parser: {SyntaxErrorText.Of(msg)} in line {line}:{charPositionInLine}"
        };
    }

    public void Run(string code) => ParseStack.Run(() =>
    {
        var inputStream = new AntlrInputStream(new StringReader(code));
        var lexer = new VB6Lexer(inputStream);
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(this);
        var parser = new VB6Parser(NextCounterList.Tokens(lexer));
        return ParseWithFallback(parser, p => p.startRule(), this);
    });

    internal static void CheckModule(string code, string name, CompilationConstants constants, bool objectModule, bool hostedControl)
        => ParseStack.Run(() =>
        {
            // The editor counts a lone CR as a line end. Give the lexer an LF for every physical line break.
            var source = ConditionalCompiler.Preprocess(Vb6LineEndings.ToCrLf(code), constants, name).Text;
            var checker = new SyntaxChecker { preprocessed = true };
            var (tree, _) = ParseModule(source, name, constants.VbaBitness == VbaBitness.Bit64, checker);
            var declarations = new CheckDeclarations(name)
            {
                ObjectModule = objectModule,
                HostedControl = hostedControl,
                VbaBitness = constants.VbaBitness
            };
            declarations.Visit(tree);
            StatementExecutor.CheckPlainNextNames(tree, name, declarations);
            return true;
        });

    internal static (IParseTree Tree, PredictionMode Mode) ParseModule<TListener>(string source, string name, bool isVba64, TListener listener)
        where TListener : IAntlrErrorListener<IToken>, IAntlrErrorListener<int>
    {
        var lexer = new VB6Lexer(new AntlrInputStream(new StringReader(source))) { IsVba64 = isVba64 };
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(listener);
        var tokens = NextCounterList.Tokens(lexer);
        OtherDialectRefusal.Check(tokens, source);
        var parser = new VB6Parser(tokens) { IsVba64 = isVba64 };
        try
        {
            var tree = ParseWithFallback(parser, p => p.startRule(), listener, moduleName: name);
            return (tree, parser.Interpreter.PredictionMode);
        }
        catch (VBCompileErrorException)
        {
            OtherDialectRefusal.Check(tokens, source, wordOperators: true);
            throw;
        }
    }

    internal static T ParseWithFallback<T>(VB6Parser parser, Func<VB6Parser, T> parse, IAntlrErrorListener<IToken> listener,
        bool bailOnError = false, bool requireEnd = false, string? moduleName = null) => ParseStack.Run(() =>
    {
        ParseDepthGuard.CheckNesting(parser, moduleName);
        parser.CacheSllConflictMerges();
        parser.RemoveErrorListeners();
        parser.AddParseListener(new ParseDepthGuard(moduleName: moduleName));   // reject pathological nesting as a compile error, not a crash
        parser.Interpreter.PredictionMode = PredictionMode.SLL;
        parser.ErrorHandler = new BailErrorStrategy();
        try
        {
            var tree = parse(parser);
            // Standalone rules can accept a prefix under SLL; let LL decide the whole entry.
            if (requireEnd && parser.CurrentToken.Type != TokenConstants.EOF)
                throw new ParseCanceledException();
            return tree;
        }
        catch (ParseCanceledException)
        {
            // SLL can mispredict call-versus-array syntax. Retry with LL and the original error policy.
            parser.Reset();
            parser.RemoveParseListeners();
            parser.AddParseListener(new ParseDepthGuard(moduleName: moduleName));
            parser.Interpreter.PredictionMode = PredictionMode.LL;
            parser.ErrorHandler = bailOnError ? new BailErrorStrategy() : new DefaultErrorStrategy();
            if (!bailOnError)
                parser.AddErrorListener(listener);
            return parse(parser);
        }
    });

    private sealed class CheckDeclarations(string module) : PrePass(new ExecutionEnvironment(), new ExecutionState())
    {
        public override object? VisitChildren(IRuleNode node)
        {
            try
            {
                return base.VisitChildren(node);
            }
            catch (Exception e) when (node is VB6Parser.ModuleBodyElementContext or VB6Parser.BlockStmtContext
                && ErrorPlace.Note(e, module, ((ParserRuleContext)node).Start.Line, procedure: null))
            {
                throw;
            }
        }
    }
}
