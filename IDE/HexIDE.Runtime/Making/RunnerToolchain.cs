using System.Runtime.InteropServices;
using HexIDE.IDE;
using HexIDE.IO;
using HexIDE.Lsp.Messages;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Making;

/// <summary>
/// HexIDE's own make as a toolchain (#6812): the provider's standalone runner made into the program, with the project's
/// sources archived beside it, as <see cref="Vb6ProjectMaker"/> makes it. The Basic provider registers it first for VB6's
/// projects, so File > Make builds with it.
/// </summary>
/// <remarks>
/// <para>
/// <b>It runs none of the project's code.</b> It copies a runner and archives the sources the IDE wrote; the program runs
/// them only when it's started, and starting it is asked about then. So making with it asks nothing about code from outside
/// this computer.
/// </para>
/// <para>
/// <b>What it says comes from the maker's own checks:</b> no runner for this platform is an unsupported platform, and none
/// beside the IDE isn't installed.
/// </para>
/// </remarks>
internal sealed class RunnerToolchain(Vb6ProjectMaker maker) : IProjectToolchain
{
    /// <summary>What tells it apart from the provider's other toolchain for VB6's projects, VB6's compiler.</summary>
    internal const string ToolchainId = "hexide.runner";

    /// <summary>Its name, in the provider's own language pack, under a key the provider's grant covers.</summary>
    internal const string Caption = "Str.MakeProject.RunnerToolchainCaption";

    public string Id => ToolchainId;

    public string CaptionKey => Caption;

    public ToolchainAvailability Availability => maker.RunnerUnavailable()?.Reason switch
    {
        null => ToolchainAvailability.Installed,
        MakeRefusalReason.UnsupportedPlatform => ToolchainAvailability.UnsupportedPlatform,
        _ => ToolchainAvailability.NotInstalled,
    };

    // The runner it copies is this build's own, so what it makes runs as this process does. #6805 makes it the project's.
    public Architecture TargetArchitecture(ProjectDefinition project) => RuntimeInformation.ProcessArchitecture;

    // It copies a runner and archives the sources: none of the project's code runs until the program is started.
    public BuildRunsProjectCode RunsProjectCode => BuildRunsProjectCode.RunsNone;

    // Make and start comes with Start Once With (#6812, slice 3).
    public bool CanStartWhatItMade => false;

    // It makes the program only from the sources the IDE packaged for it (BuildAsync throws without them).
    public ToolchainBuildInput BuildInput => ToolchainBuildInput.PackagedCopy;

    /// <summary>
    /// Makes the program from the sources the IDE wrote into <see cref="ToolchainBuildRequest.Sources"/>, and reports it and
    /// the archive beside it as written. It throws when it can't, as the maker does.
    /// </summary>
    /// <exception cref="ArgumentException">No sources were given: it makes a program only from sources the IDE wrote.</exception>
    public Task<ToolchainResult?> BuildAsync(ToolchainBuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Sources is not { } sources)
            throw new ArgumentException("HexIDE's runner makes a program only from the sources the IDE wrote for it, and none were given.",
                nameof(request));
        // The project's members point at the copies until this is done, and the copies are deleted then. A save in between would go into one, and its work
        // with it. So the caller's thread, which is the window's, waits, as it always has while the program is written (#8528).
        return Task.FromResult<ToolchainResult?>(Task.Run(Build).GetAwaiter().GetResult());

        async Task<ToolchainResult> Build()
        {
            ProjectDefinition? loaded = null;
            try
            {
                loaded = await PackagedProjectFile.ReadSourcesAsync(request.Project, sources, request.ProjectFile);
                VBProgram.CheckStartupSyntax(loaded);
            }
            catch (VBCompileErrorException error) when (loaded is not null)
            {
                return BuildFailure(error, loaded, request.Project);
            }
            catch (Exception error)
            {
                // A failure of the check itself doesn't establish that the source has a compile error.
                Serilog.Log.Warning(error, "Could not complete the runner's source check for {Project}", request.Project.Name);
            }

            maker.Make(request.Project, sources, request.ProjectFile, request.Program);
            return new ToolchainResult(true, "", [], [request.Program, .. maker.WrittenBeside(request.Program)]);
        }
    }

    private static ToolchainResult BuildFailure(VBCompileErrorException error, ProjectDefinition packaged, ProjectDefinition original)
    {
        if (ErrorPlace.Of(error)?.Location is not { } location)
            return new ToolchainResult(false, error.Message, [], []);

        var member = FormCodeText.Sources(packaged).FirstOrDefault(source => source.IsNamed(location.Module));
        var document = member is null ? null : FormCodeText.Sources(original)
            .FirstOrDefault(source => HostFilePath.Comparer.Equals(source.AbsolutePath, member.AbsolutePath));
        var line = location.Line - 1;
        if (member is not null && document is not null)
        {
            // The staged designer block or module header can have a different height from the one in the code window.
            var prefix = FormCodeText.LineBreaks(FormCodeText.Prefix(member));
            if (line >= prefix)
                line += FormCodeText.LineBreaks(FormCodeText.Prefix(document)) - prefix;
        }

        var position = new Position(Math.Max(0, line), 0);
        var diagnostic = new Diagnostic(new HexIDE.Lsp.Messages.Range(position, position), error.Message, DiagnosticSeverity.Error);
        return new ToolchainResult(false, "", [new ToolchainDiagnostic("", diagnostic) { UnmappedPath = document?.Name ?? location.Module }], []);
    }
}
