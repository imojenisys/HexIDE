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

    internal static string Caption(ILocalizationService localization, IProjectToolchain? toolchain, string id) =>
        toolchain is null ? id : localization.GetString(toolchain.CaptionKey);
}
