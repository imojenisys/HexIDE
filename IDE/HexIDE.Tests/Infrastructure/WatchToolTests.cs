using System.Text.Json;
using HexIDE.Debugging;
using HexIDE.Desktop.Server;
using HexIDE.IDE;
using HexIDE.Lsp;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Tests.Infrastructure;

public class WatchToolTests : IdeCompositionTestBase
{
    [AvaloniaFact]
    public async Task WatchRepliesUseEnglishWhileTheIdeUsesFinnish()
    {
        var composition = Composition;
        var root = composition.Root;
        var localization = composition.LocalizationService;
        localization.Apply("fi");
        var debugger = new DebugController();
        var interpreter = new BasicInterpreter(Substitute.For<IBasicStandardLibrary>(), new ModuleExecutionContext(),
            new ExecutionEnvironment(), """
            Main
            Sub Main()
                Stop
            End Sub
            Sub Other()
                Dim n As Long
            End Sub
            """, "Module1") { DebugController = debugger };
        using var context = new IdeContext(composition.ProjectManager, Substitute.For<IDocumentDockService>(),
            Substitute.For<ILspClient>(), null!, composition.ProjectRunnerService, null!, null!, null!,
            composition.BreakpointService, debugger, root, null!, null!, null!, null!, composition.Capture, null!,
            localization, null!);
        var tools = new HexIdeTools(context);
        root.Watches.Service.Add(new WatchExpression("n", WatchType.Expression, "Module1.Other"));
        root.Watches.Service.Add(new WatchExpression("n", WatchType.Expression, "Module1"));

        await CheckReply(("<Out of context>", ""), ("<Out of context>", ""));

        var stopped = new TaskCompletionSource();
        debugger.Stopped += _ => stopped.TrySetResult();
        var run = interpreter.Execute();
        try
        {
            await stopped.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await CheckReply(("<Expression not defined in context>", "Empty"), ("<Out of context>", "Empty"));
        }
        finally { debugger.Stop(); await run; }

        async Task CheckReply(params (string Value, string Type)[] expected)
        {
            var reply = await tools.GetWatchesAsync(TestContext.Current.CancellationToken);
            reply.Success.Should().BeTrue();
            var rows = JsonSerializer.SerializeToElement(reply, ReplyJson.Options).GetProperty("watches");
            rows.EnumerateArray().Select(row => (row.GetProperty("value").GetString()!, row.GetProperty("type").GetString()!))
                .Should().Equal(expected);
            rows.EnumerateArray().Should().OnlyContain(row => !row.GetProperty("ok").GetBoolean());
        }
    }
}
