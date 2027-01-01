using HexIDE.Lsp;
using HexIDE.Lsp.Messages;
using Microsoft.Extensions.Logging;

namespace HexIDE.Tests.LspClient;

public sealed class DocumentLinkRoutingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HighestPriorityCapableClaimantWinsIncludingAnEmptyAnswer(bool noAnswer)
    {
        const string uri = "file:///main.txt";
        var clients = Enumerable.Range(0, 3).Select(_ => Substitute.For<ILspClient>()).ToArray();
        foreach (var client in clients) client.IsRunning.Returns(true);
        clients[1].SupportsCapability(uri, "documentLinkProvider").Returns(true);
        clients[2].SupportsCapability(uri, "documentLinkProvider").Returns(true);
        clients[1].RequestDocumentLinksAsync(uri, Arg.Any<CancellationToken>()).Returns(Task.FromResult<DocumentLink[]?>(noAnswer ? null : []));
        clients[2].RequestDocumentLinksAsync(uri, Arg.Any<CancellationToken>())
            .Returns([new DocumentLink(new(new(0, 0), new(0, 1)), "https://example.com")]);
        await using var registry = new LspClientRegistry([.. clients.Select((client, index) =>
            new LanguageServerRegistration("links" + index, "Links " + index, [".txt"], "plaintext", () => client, Priority: 30 - index * 10)).Reverse()],
            Substitute.For<ILogger<LspClientRegistry>>());
        var token = TestContext.Current.CancellationToken;
        await registry.OpenDocumentAsync(uri, "text", isProjectMember: false, cancellationToken: token);
        var answer = await registry.RequestDocumentLinksAsync(uri, token);
        if (noAnswer) answer.Should().ContainSingle();
        else answer.Should().BeEmpty();
        await clients[0].DidNotReceive().RequestDocumentLinksAsync(uri, Arg.Any<CancellationToken>());
        await clients[1].Received(1).RequestDocumentLinksAsync(uri, Arg.Any<CancellationToken>());
        await clients[2].Received(noAnswer ? 1 : 0).RequestDocumentLinksAsync(uri, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveGoesToTheServerThatReturnedTheLink()
    {
        const string uri = "file:///main.txt";
        var first = Substitute.For<ILspClient>();
        var second = Substitute.For<ILspClient>();
        foreach (var client in new[] { first, second })
        {
            client.IsRunning.Returns(true);
            client.SupportsCapability(uri, "documentLinkProvider").Returns(true);
        }
        first.RequestDocumentLinksAsync(uri, Arg.Any<CancellationToken>()).Returns(Task.FromResult<DocumentLink[]?>(null));
        var link = new DocumentLink(new(new(0, 0), new(0, 4)));
        var resolved = link with { Target = "file:///other.txt" };
        second.RequestDocumentLinksAsync(uri, Arg.Any<CancellationToken>()).Returns([link]);
        second.ResolveDocumentLinkAsync(Arg.Is<DocumentLink>(value => ReferenceEquals(value, link)), Arg.Any<CancellationToken>())
            .Returns(resolved);
        await using var registry = new LspClientRegistry(
            [new("first", "First", [".txt"], "plaintext", () => first, Priority: 20),
             new("second", "Second", [".txt"], "plaintext", () => second, Priority: 10)],
            Substitute.For<ILogger<LspClientRegistry>>());
        var token = TestContext.Current.CancellationToken;
        await registry.OpenDocumentAsync(uri, "text", isProjectMember: false, cancellationToken: token);

        var links = await registry.RequestDocumentLinksAsync(uri, token);
        var returned = links.Should().ContainSingle().Subject;
        await second.DidNotReceive().ResolveDocumentLinkAsync(Arg.Any<DocumentLink>(), Arg.Any<CancellationToken>());
        (await registry.ResolveDocumentLinkAsync(returned, token)).Should().BeSameAs(resolved);
        (await registry.ResolveDocumentLinkAsync(returned with { }, token)).Should().BeNull();
        await first.DidNotReceive().ResolveDocumentLinkAsync(Arg.Any<DocumentLink>(), Arg.Any<CancellationToken>());
        await second.Received(1).ResolveDocumentLinkAsync(Arg.Any<DocumentLink>(), Arg.Any<CancellationToken>());
    }
}
