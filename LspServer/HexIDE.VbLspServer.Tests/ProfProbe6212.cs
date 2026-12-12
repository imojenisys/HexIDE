// #6212 profiling probe, for a corpus run only: not for main. For each file in PROF_FILES (separated by |): a cold
// timing round and a cold profiled round, each from an empty DFA, then a warm timing round. Each times the SLL stage
// and, if SLL bails, the LL stage, and the profiled round lists the decisions that cost most. Round 2 lists each LL
// syntax error's line, token type and rule stack. PROF_BLANK_DECLS=1 blanks every line before the first procedure. ANTLR's C# profiler counts prediction time in 100-ns ticks. It writes counts and times only, never source text, to PROF_OUT.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Antlr4.Runtime;
using Antlr4.Runtime.Atn;
using Antlr4.Runtime.Misc;
using HexIDE.VbLspServer;

namespace HexIDE.VbLspServer.Tests;

public class ProfProbe6212
{
    [Fact]
    public void Profile()
    {
        var files = (Environment.GetEnvironmentVariable("PROF_FILES") ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries);
        var out_ = new StringBuilder();
        for (var index = 0; index < files.Length; index++)
        {
            var source = File.ReadAllText(files[index], Encoding.Latin1);
            var blanked = Environment.GetEnvironmentVariable("PROF_BLANK_DECLS") == "1";
            if (blanked) source = BlankBeforeFirstProcedure(source, out _, out _);
            out_.AppendLine($"=== file {index + 1}: {source.Length} chars"
                + (blanked ? ", every line before the first procedure blanked" : ""));
            // Round 0 and round 1 each start from an empty DFA, so each file's cold cost is its own; round 2 is warm.
            for (var round = 0; round < 3; round++)
            {
                var profiled = round == 1;
                out_.AppendLine(round switch { 0 => "cold timing round", 1 => "cold profiled round", _ => "warm timing round" });
                var tokens = Tokens(source);
                var sll = NewParser(tokens, PredictionMode.SLL, profiled);
                if (round < 2) sll.Interpreter.ClearDFA();
                sll.ErrorHandler = new BailErrorStrategy();
                var started = System.Diagnostics.Stopwatch.GetTimestamp();
                var bailed = false;
                var where = "";
                try { sll.startRule(); }
                catch (ParseCanceledException e)
                {
                    bailed = true;
                    if (e.InnerException is RecognitionException r && r.OffendingToken is { } token)
                        where = $" at line {token.Line} ({sll.Vocabulary.GetSymbolicName(token.Type)}), in {sll.RuleNames[r.Context?.RuleIndex ?? 0]}";
                }
                out_.AppendLine($"SLL {(bailed ? "bailed" : "parsed")} in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms{where}");
                if (profiled) Report(sll, out_);
                if (!bailed) continue;
                tokens.Seek(0);
                var ll = NewParser(tokens, PredictionMode.LL, profiled);
                ll.ErrorHandler = (IAntlrErrorStrategy)Activator.CreateInstance(typeof(VbDiagnosticsProvider).GetNestedType("StatementErrorStrategy", System.Reflection.BindingFlags.NonPublic)!, nonPublic: true)!;
                var errors = new CountingListener();
                ll.AddErrorListener(errors);
                started = System.Diagnostics.Stopwatch.GetTimestamp();
                ll.startRule();
                out_.AppendLine($"LL parsed in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms, {errors.Count} syntax errors");
                if (round == 2) foreach (var line in errors.Where) out_.AppendLine(line);
                if (profiled) Report(ll, out_);
            }
        }
        File.WriteAllText(Environment.GetEnvironmentVariable("PROF_OUT")!, out_.ToString());
    }

    // Counts the errors, and keeps each one's line, token type and rule stack: grammar vocabulary, never source text.
    private sealed class CountingListener : BaseErrorListener
    {
        public int Count;
        public readonly List<string> Where = new();
        public override void SyntaxError(TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line,
            int charPositionInLine, string msg, RecognitionException e)
        {
            Count++;
            if (recognizer is Parser parser)
                Where.Add($"    error at line {line}:{charPositionInLine} ({parser.Vocabulary.GetSymbolicName(offendingSymbol.Type)}), "
                    + string.Join(" < ", parser.GetRuleInvocationStack().Take(8)));
        }
    }

    private static readonly System.Text.RegularExpressions.Regex ProcedureHeader = new(
        @"^[ \t]*((Public|Private|Friend)[ \t]+)?(Static[ \t]+)?(Sub|Function|Property)[ \t]",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    // PROF_BLANK_DECLS=1: empty every line before the first procedure header, keeping the line count, so the module-level
    // shape behind #6212's early SLL bail is gone on both builds and their SLL stages reach the same procedures.
    private static string BlankBeforeFirstProcedure(string source, out int firstProcedureLine, out int blankedLines)
    {
        var lines = source.Split('\n');
        firstProcedureLine = Array.FindIndex(lines, line => ProcedureHeader.IsMatch(line));
        blankedLines = Math.Max(firstProcedureLine, 0);
        for (var i = 0; i < blankedLines; i++)
            lines[i] = lines[i].EndsWith('\r') ? "\r" : "";
        return string.Join('\n', lines);
    }

    private static CommonTokenStream Tokens(string source)
    {
        var lexer = new VisualBasic6Lexer(CharStreams.fromString(source));
        lexer.RemoveErrorListeners();
        var tokens = VbNextCounterList.Tokens(lexer);
        tokens.Fill();
        return tokens;
    }

    private static VisualBasic6Parser NewParser(CommonTokenStream tokens, PredictionMode mode, bool profiled)
    {
        var parser = new VisualBasic6Parser(tokens);
        // Profile first: the server's argument-list wrapper keeps a profiling simulator profiling (#6207).
        parser.Profile = profiled;
        parser.PredictArgumentListsInLl();
        parser.RemoveErrorListeners();
        parser.Interpreter.PredictionMode = mode;
        return parser;
    }

    private static void Report(Parser parser, StringBuilder out_)
    {
        var infos = parser.ParseInfo.getDecisionInfo();
        long Sum(Func<DecisionInfo, long> f) => infos.Sum(f);
        out_.AppendLine($"  totals: predictionMs {Sum(d => d.timeInPrediction) / 1e4:0}, LL_Fallback {Sum(d => d.LL_Fallback)}, LL_TotalLook {Sum(d => d.LL_TotalLook)}, LL_ATNTransitions {Sum(d => d.LL_ATNTransitions)}, SLL_ATNTransitions {Sum(d => d.SLL_ATNTransitions)}, predicateEvals {Sum(d => d.predicateEvals.Count)}");
        foreach (var d in infos.OrderByDescending(d => d.timeInPrediction).Take(8))
        {
            var rule = parser.RuleNames[parser.Atn.decisionToState[d.decision].ruleIndex];
            out_.AppendLine($"  d{d.decision} {rule}: ms {d.timeInPrediction / 1e4:0}, inv {d.invocations}, LL_Fallback {d.LL_Fallback}, LL_TotalLook {d.LL_TotalLook}, LL_MaxLook {d.LL_MaxLook}, LL_ATN {d.LL_ATNTransitions}, SLL_ATN {d.SLL_ATNTransitions}, SLL_MaxLook {d.SLL_MaxLook}, SLL_DFA {d.SLL_DFATransitions}, preds {d.predicateEvals.Count}");
        }
    }
}
