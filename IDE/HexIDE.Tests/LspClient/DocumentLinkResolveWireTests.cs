using System.Text.Json;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;
using Microsoft.Extensions.Logging;
using Nerdbank.Streams;
using StreamJsonRpc;
using static HexIDE.Tests.LspClient.ShutdownWireShapeTests;

namespace HexIDE.Tests.LspClient;

public sealed class DocumentLinkResolveWireTests
{
    private const string Range = """
        "range":{"start":{"line":2,"character":0},"end":{"line":2,"character":4}}
        """;
    private const string Target = "file:///other.txt#L2";

    [Theory]
    [InlineData(",\"data\":{\"id\":42,\"nested\":[\"opaque\",false]}")]
    [InlineData(",\"data\":1.20e+3")]
    [InlineData(",\"data\":\"server handle\"")]
    [InlineData(",\"data\":null")]
    [InlineData("")]
    public async Task ResolveSendsTheOriginalLinkAsTheParameterObject(string data)
    {
        var link = "{" + Range + data + "}";
        var (frames, answer) = await ExchangeAsync("""{"resolveProvider":true}""", link);
        var frame = frames.Should().ContainSingle(message => IsResolve(message)).Subject;
        frame.TryGetProperty("id", out _).Should().BeTrue();
        var sent = frame.GetProperty("params");
        using var original = JsonDocument.Parse(link);
        JsonElement.DeepEquals(sent, original.RootElement).Should().BeTrue(sent.GetRawText());
        if (original.RootElement.TryGetProperty("data", out var originalData))
            sent.GetProperty("data").GetRawText().Should().Be(originalData.GetRawText());
        (answer?.Target).Should().Be(Target);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"resolveProvider":false}""")]
    [InlineData("true")]
    public async Task MissingOrFalseResolveProviderSendsNoResolve(string provider)
    {
        var (frames, answer) = await ExchangeAsync(provider, "{" + Range + "}");
        frames.Should().ContainSingle(frame => frame.GetProperty("method").GetString() == "textDocument/documentLink");
        frames.Should().NotContain(frame => IsResolve(frame));
        answer.Should().BeNull();
    }

    [Fact]
    public async Task ALinkWithATargetSendsNoResolve()
    {
        var (frames, _) = await ExchangeAsync("""{"resolveProvider":true}""",
            "{" + Range + ",\"target\":\"" + Target + "\"}");
        frames.Should().NotContain(frame => IsResolve(frame));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AResolveErrorOrTimeoutReturnsNoLink(bool timeout)
    {
        var (frames, answer) = await ExchangeAsync("""{"resolveProvider":true}""", "{" + Range + "}",
            error: !timeout, timeout: timeout);
        var request = frames.Should().ContainSingle(frame => IsResolve(frame)).Subject;
        answer.Should().BeNull();
        if (timeout)
        {
            var cancellation = frames.Should().ContainSingle(frame =>
                frame.GetProperty("method").GetString() == "$/cancelRequest").Subject;
            cancellation.GetProperty("params").GetProperty("id").GetRawText()
                .Should().Be(request.GetProperty("id").GetRawText());
        }
    }

    private static bool IsResolve(JsonElement frame) => frame.GetProperty("method").GetString() == "documentLink/resolve";

    private static async Task<(List<JsonElement> Frames, DocumentLink? Answer)> ExchangeAsync(
        string provider, string link, bool error = false, bool timeout = false)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        lifetime.CancelAfter(TimeSpan.FromSeconds(20));
        var token = lifetime.Token;
        var (local, peer) = FullDuplexStream.CreatePair();
        using var clientStream = local;
        using var serverStream = peer;
        var frames = new List<JsonElement>();
        var resolveSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var serving = ServeAsync();
        var transport = Substitute.For<ILspTransport>();
        transport.IsAlive.Returns(true);
        transport.ConnectAsync(Arg.Any<IJsonRpcMessageFormatter>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IJsonRpcMessageHandler?>(
                new LspMessageHandler(local, local, call.Arg<IJsonRpcMessageFormatter>())));
        await using var client = new VBLspClient(transport, Substitute.For<ILogger<VBLspClient>>(), "plaintext");
        await client.StartAsync(token);
        var links = await client.RequestDocumentLinksAsync("file:///main.txt", token);
        var original = links.Should().ContainSingle().Subject;
        if (timeout) client.RequestTimeout = TimeSpan.FromMilliseconds(500);
        var answer = await client.ResolveDocumentLinkAsync(original, token);
        if (timeout && resolveSeen.Task.IsCompleted)
            await cancelled.Task.WaitAsync(token);
        await client.StopAsync();
        await serving.WaitAsync(token);
        return (frames, answer);

        async Task ServeAsync()
        {
            while (await ReadFrameAsync(peer, token) is { } json)
            {
                using var body = JsonDocument.Parse(json);
                var frame = body.RootElement.Clone();
                var method = frame.GetProperty("method").GetString();
                frames.Add(frame);
                if (method == "exit") return;
                if (IsResolve(frame)) resolveSeen.TrySetResult();
                if (method == "$/cancelRequest") cancelled.TrySetResult();
                if (!frame.TryGetProperty("id", out var id) || (timeout && IsResolve(frame))) continue;
                var payload = method switch
                {
                    "initialize" => "\"result\":{\"capabilities\":{\"documentLinkProvider\":" + provider + "}}",
                    "textDocument/documentLink" => "\"result\":[" + link + "]",
                    "documentLink/resolve" when error => """
                        "error":{"code":-32603,"message":"Link unavailable"}
                        """,
                    "documentLink/resolve" => "\"result\":{" + Range + ",\"target\":\"" + Target + "\"}",
                    _ => "\"result\":null"
                };
                await WriteFrameAsync(peer, "{\"jsonrpc\":\"2.0\",\"id\":" + id.GetRawText() + "," + payload + "}", token);
            }
        }
    }
}
