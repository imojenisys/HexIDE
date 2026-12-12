// #6212 profiling probe, for a corpus run only: not for main. For each file in PROF_FILES (separated by |), two
// unprofiled rounds time the SLL stage and, if SLL bails, the LL stage; a third round runs with ANTLR's profiler and
// lists the decisions that cost most. ANTLR's C# profiler counts prediction time in 100-ns ticks. It writes counts and times only, never source text, to PROF_OUT.
using System;
using System.IO;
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
            out_.AppendLine($"=== file {index + 1}: {source.Length} chars");
            for (var round = 0; round < 3; round++)
            {
                var profiled = round == 2;
                out_.AppendLine(profiled ? "profiled round" : $"timing round {round}");
                var tokens = Tokens(source);
                var sll = NewParser(tokens, PredictionMode.SLL, profiled);
                sll.ErrorHandler = new BailErrorStrategy();
                var started = System.Diagnostics.Stopwatch.GetTimestamp();
                var bailed = false;
                try { sll.startRule(); } catch (ParseCanceledException) { bailed = true; }
                out_.AppendLine($"SLL {(bailed ? "bailed" : "parsed")} in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms");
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
                if (profiled) Report(ll, out_);
            }
        }
        File.WriteAllText(Environment.GetEnvironmentVariable("PROF_OUT")!, out_.ToString());
    }

    private sealed class CountingListener : BaseErrorListener
    {
        public int Count;
        public override void SyntaxError(TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line,
            int charPositionInLine, string msg, RecognitionException e) => Count++;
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
        parser.PredictArgumentListsInLl();
        parser.RemoveErrorListeners();
        parser.Profile = profiled;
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
            out_.AppendLine($"  d{d.decision} {rule}: ms {d.timeInPrediction / 1e4:0}, inv {d.invocations}, LL_Fallback {d.LL_Fallback}, LL_TotalLook {d.LL_TotalLook}, LL_MaxLook {d.LL_MaxLook}, LL_ATN {d.LL_ATNTransitions}, SLL_ATN {d.SLL_ATNTransitions}, preds {d.predicateEvals.Count}");
        }
    }
}
