using HexIDE.Automation;
using HexIDE.IDE;
using HexIDE.Localization;

namespace HexIDE.Projects;

internal static class ToolchainMenuHeaders
{
    internal static (IProjectToolchain Toolchain, string Header)[] Disambiguate(
        IEnumerable<(IProjectToolchain Toolchain, string Header)> entries, ILocalizationService localization,
        IEnumerable<string>? reservedHeaders = null)
    {
        var headers = entries.ToArray();

        // Match what people see and what MenuPath compares, including captions with access keys.
        var groups = headers.Select((entry, index) => (Caption: MenuPath.StripAccessKey(entry.Header), Index: index))
            .GroupBy(entry => entry.Caption, StringComparer.OrdinalIgnoreCase).ToArray();
        var reserved = (reservedHeaders ?? []).Select(MenuPath.StripAccessKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var used = groups.Select(group => group.Key).Concat(reserved).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups.Where(group => group.Count() > 1 || reserved.Contains(group.Key)))
        {
            var differentOwners = group.Select(entry => ProjectToolchains.OwnerOf(headers[entry.Index].Toolchain)?.Id)
                .Distinct(StringComparer.Ordinal).Count() > 1;
            var format = localization.GetString("Str.Menu.ToolchainSuffix");
            foreach (var (_, index) in group)
            {
                var (toolchain, caption) = headers[index];
                var suffix = differentOwners ? ProjectToolchains.OwnerOf(toolchain)?.Title ?? toolchain.Id : toolchain.Id;
                var suffixed = string.Format(format, KeepTrailingUnderscore(caption), suffix.Replace("_", "__"));
                // Owner titles and even formatted captions can still collide. Keep all distinct captions intact.
                headers[index] = (toolchain, Unique(suffixed, used));
            }
        }
        return headers;
    }

    internal static string Unique(string header, HashSet<string> used)
    {
        var candidate = header;
        for (var number = 2; !used.Add(MenuPath.StripAccessKey(candidate)); number++)
            candidate = $"{KeepTrailingUnderscore(header)} {number}";
        return candidate;
    }

    private static string KeepTrailingUnderscore(string caption) =>
        (caption.Length - caption.TrimEnd('_').Length) % 2 == 1 ? caption + "_" : caption;
}
