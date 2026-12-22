using HexIDE.Automation;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;

namespace HexIDE.Debugging;

internal static class MakeAndStartToolchains
{
    // A registered toolchain can still supply the caption for a choice that no longer qualifies.
    internal static IProjectToolchain? Find(ProjectToolchains toolchains, IReadOnlyList<IProjectToolchain> registered,
        (string Owner, string Toolchain) choice) =>
        registered.FirstOrDefault(toolchain => toolchain.Id == choice.Toolchain && toolchains.OwnerIdOf(toolchain) == choice.Owner);

    internal static bool CanMakeAndStart(IProjectToolchain toolchain) =>
        toolchain.CanStartWhatItMade && !ProjectToolchains.BuildsPackagedCopy(toolchain);

    internal static bool IsInstalled(IProjectToolchain toolchain) =>
        CanMakeAndStart(toolchain) && toolchain.Availability == ToolchainAvailability.Installed;

    internal static string Header(ILocalizationService localization, string captionKey) =>
        string.Format(localization.GetString("Str.Menu.Run.RunWith.MakeAndStart"), localization.GetString(captionKey));

    internal static (IProjectToolchain Toolchain, string Header)[] MenuEntries(
        IReadOnlyList<IProjectToolchain> registered, ILocalizationService localization, IReadOnlyList<string> launchHeaders) =>
        ToolchainMenuHeaders.Disambiguate(
            registered.Where(CanMakeAndStart).Select(toolchain => (toolchain, Header(localization, toolchain.CaptionKey))),
            localization, launchHeaders);

    internal static string[] LaunchMenuHeaders(IReadOnlyList<ContributedDebugLaunch> launches, ILocalizationService localization)
    {
        var headers = launches.Select(launch => RunnerQuestion.NameOf(launch, localization)).ToArray();
        if (headers.Length < 2) return headers;

        var used = headers.Select(MenuPath.StripAccessKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Length; i++)
        {
            if (!seen.Add(MenuPath.StripAccessKey(headers[i])))
                headers[i] = ToolchainMenuHeaders.Unique(headers[i], used);
        }
        return headers;
    }

    internal static string Caption(ILocalizationService localization, IProjectToolchain? toolchain, string id) =>
        toolchain is null ? id : localization.GetString(toolchain.CaptionKey);
}
