using System.Text.Json;
using HexIDE.Lsp;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Events;
using HexIDE.IDE;
using HexIDE.Projects;
using HexIDE.Sidecar;
using HexIDE.Tests.Projects;
using Microsoft.Extensions.Logging;
using Nerdbank.Streams;
using StreamJsonRpc;

// NB: namespace deliberately avoids a `Lsp` segment — see VBLspClientTests.
namespace HexIDE.Tests.LspClient;

/// <summary>
/// What a document is called on the wire (#273 task 2.1). The scheme HexIDE invented for itself,
/// <c>vb6://</c>, is gone: a server that had never heard of it could not open the document, resolve
/// anything relative to it, or say anything useful about it.
///
/// <para>
/// The <c>untitled:</c> spellings asserted here are the ones actually measured against five
/// externally-authored language servers in <see cref="UntitledDocumentNamesTests"/>, including the
/// percent-encoded form. These tests pin the converter to that measurement; those tests establish that a
/// real server accepts it.
/// </para>
/// </summary>
public class DocumentWireNameTests
{
    private static ProjectDefinition Project(string name = "Project1") => TestHelpers.CreateProject(name);

    private static ModuleDefinition Module(
        ProjectDefinition project, string name, ModuleKind kind = ModuleKind.StandardModule,
        string? path = null)
    {
        var module = new ModuleDefinition(project, name, kind) { AbsolutePath = path };
        project.AddModule(module);
        return module;
    }

    [Fact]
    public void AModuleWithNoFileIsNamedUntitledUnderItsProject()
    {
        var project = Project();
        DocumentWireName.For(Module(project, "Module1"))
            .Should().Be("untitled:Project1/Module1.bas");
    }

    [Theory]
    [InlineData(ModuleKind.StandardModule, ".bas")]
    [InlineData(ModuleKind.ClassModule, ".cls")]
    [InlineData(ModuleKind.UserControl, ".ctl")]
    [InlineData(ModuleKind.PropertyPage, ".pag")]
    public void TheExtensionComesFromTheKind_BecauseThatIsWhatRoutingReads(ModuleKind kind, string extension)
    {
        var project = Project();
        DocumentWireName.For(Module(project, "Thing", kind))
            .Should().Be($"untitled:Project1/Thing{extension}");
    }

    [Theory]
    [InlineData(null, "xfrm")]
    [InlineData(ModuleKind.StandardModule, "xbas")]
    [InlineData(ModuleKind.ClassModule, "x%23cls")]
    [InlineData(ModuleKind.UserControl, "xctl")]
    [InlineData(ModuleKind.PropertyPage, "xpag")]
    public async Task DidOpenUsesTheFormatsExtensionForAnUnsavedMember(ModuleKind? kind, string extension)
    {
        var project = Project();
        project.Format = new StandInFormat
        {
            FormExtension = "xfrm", StandardExtension = "xbas", ClassExtension = "x#cls",
            UserControlExtension = "xctl", PropertyPageExtension = "xpag"
        };
        var document = kind is { } moduleKind
            ? DocumentIdentity.For(Module(project, "Thing", moduleKind))
            : DocumentIdentity.For(StandInForms.CreateForm(project, "Thing"));

        var server = new OpenRecordingServer();
        var (clientSide, serverSide) = FullDuplexStream.CreatePair();
        using var rpc = new JsonRpc(new LspMessageHandler(serverSide, serverSide, new SystemTextJsonFormatter()), server);
        rpc.StartListening();
        var transport = Substitute.For<ILspTransport>();
        transport.IsAlive.Returns(true);
        transport.ConnectAsync(Arg.Any<IJsonRpcMessageFormatter>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IJsonRpcMessageHandler?>(new LspMessageHandler(
                clientSide, clientSide, call.Arg<IJsonRpcMessageFormatter>())));
        await using var client = new VBLspClient(transport, Substitute.For<ILogger<VBLspClient>>(), "standin");
        var cancellationToken = TestContext.Current.CancellationToken;

        await client.StartAsync(cancellationToken);
        await client.OpenDocumentAsync(DocumentWireName.For(document), "", cancellationToken);

        var uri = await server.Opened.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        uri.Should().Be($"untitled:Project1/Thing.{extension}");
    }

    private sealed class OpenRecordingServer
    {
        public TaskCompletionSource<string?> Opened { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        [JsonRpcMethod("initialize", UseSingleObjectParameterDeserialization = true)]
        public JsonElement Initialize(JsonElement _)
        {
            using var result = JsonDocument.Parse("""{"capabilities":{"textDocumentSync":{"openClose":true,"change":1}}}""");
            return result.RootElement.Clone();
        }

        [JsonRpcMethod("textDocument/didOpen", UseSingleObjectParameterDeserialization = true)]
        public void DidOpen(JsonElement p) => Opened.TrySetResult(p.GetProperty("textDocument").GetProperty("uri").GetString());

        [JsonRpcMethod("shutdown")]
        public object? Shutdown() => null;
    }

    [Theory]
    [InlineData("Tool.twin", ".twin")]
    [InlineData("Tool", "")]
    public void APlainTextModuleKeepsItsFileExtension(string fileName, string extension)
    {
        var project = Project();
        project.Format = new StandInFormat { StandardExtension = "xbas" };
        var path = Path.Combine(Path.GetTempPath(), fileName);
        var module = Module(project, "Tool", path: path);
        module.IsPlainText = true;

        DocumentIdentity.For(module).Extension.Should().Be(extension);
        DocumentWireName.For(module).Should().Be(LspDocumentUri.ForFile(path));
    }

    [Fact]
    public void ThereIsNoLeadingSlash()
    {
        // The two spellings normalise differently, so one is chosen and never mixed. Asserted as its own
        // case because it is invisible in a test that only compares whole strings it also wrote.
        DocumentWireName.For(Module(Project(), "Module1"))
            .Should().StartWith("untitled:Project1/")
            .And.NotStartWith("untitled:/");
    }

    [Fact]
    public void ANonAsciiNameIsPercentEncoded_WhichIsWhyItIsNotInterpolated()
    {
        // Measured, not stylistic: texlab silently DROPS a notification whose URI is not strictly valid —
        // no response, no error, nothing on stderr — and then never answers a request naming that
        // document, while the connection stays up and answers about later ones (#486). The same server in
        // the same process answers the encoded form. See UntitledDocumentNamesTests.
        var project = Project("Prøjekt");
        DocumentWireName.For(Module(project, "Модуль"))
            .Should().Be("untitled:Pr%C3%B8jekt/%D0%9C%D0%BE%D0%B4%D1%83%D0%BB%D1%8C.bas");
    }

    [Fact]
    public void ADocumentWithAFileIsNamedByThatFile()
    {
        var path = OperatingSystem.IsWindows() ? @"C:\src\proj\Module1.bas" : "/src/proj/Module1.bas";
        DocumentWireName.For(Module(Project(), "Module1", path: path))
            .Should().Be(LspDocumentUri.ForFile(path))
            .And.StartWith("file:///");
    }

    [Fact]
    public void ASavedDocumentWhoseFileIsDeletedKeepsItsFileName()
    {
        // untitled: means "no file yet", not "file missing" — the protocol maintainers' own guidance. This
        // falls out of reading the model rather than probing the filesystem, and is the reason not to probe.
        var path = OperatingSystem.IsWindows()
            ? @"C:\definitely\not\here\Gone.bas"
            : "/definitely/not/here/Gone.bas";
        File.Exists(path).Should().BeFalse("the premise of this test");

        DocumentWireName.For(Module(Project(), "Gone", path: path))
            .Should().StartWith("file:///");
    }

    [Fact]
    public void TwoProjectsInAGroupEachHoldingAModule1AreNamedApart()
    {
        // The collision the vb6:// scheme could not express: it named both vb6://module/Module1.
        DocumentWireName.For(Module(Project("Alpha"), "Module1"))
            .Should().NotBe(DocumentWireName.For(Module(Project("Beta"), "Module1")));
    }

    [Fact]
    public async Task AModuleInAProjectNotYetSaved()
    {
        // lsp-client's scenario of that name. A module added to a project that has never been saved has no file until
        // the project is saved, as in VB6 (#500), so it is named untitled:, and Add chose no folder for it. (A workspace
        // query also chooses none: an unsaved project has no root.)
        var service = new ProjectService(            () => throw new InvalidOperationException("no new-project dialog here"),
            Substitute.For<IWindowManager>(), Substitute.For<IEventBus>(), Substitute.For<IProjectManager>(),
            Substitute.For<IRecentProjectsService>(), Substitute.For<IReferenceLibraryService>(),
            Substitute.For<IUserSidecarService>(), new FileBaselineStore(),
            Substitute.For<HexIDE.Localization.ILocalizationService>(), Substitute.For<IHeaderRefresher>(), new ComponentRegistry());
        var project = new ProjectDefinition(VBProjectType.EXE, "Project1") { Format = new StandInFormat() };
        try
        {
            var module = await service.AddNewModule(project, "Module1", ModuleKind.StandardModule, interactive: false);

            project.AbsolutePath.Should().BeNull("the premise of this test");
            module.AbsolutePath.Should().BeNull();
            project.WorkingDirectory.Should().BeNull();
            DocumentWireName.For(module).Should().Be("untitled:Project1/Module1.bas");
        }
        finally
        {
            if (project.WorkingDirectory is { } scratch)
                try { Directory.Delete(scratch, recursive: true); } catch { /* best effort */ }
        }
    }
}
