using HexIDE.Automation;
using HexIDE.IDE;
using HexIDE.Localization;

namespace HexIDE.Projects;

internal static class ToolchainMenuHeaders
{
    internal static (IProjectToolchain Toolchain, string Header)[] Disambiguate(
        IEnumerable<(IProjectToolchain Toolchain, string Header)> entries, ILocalizationService localization)
    {
        var headers = entries.ToArray();
        if (headers.Length < 2) return headers;

        // Match what people see and what MenuPath compares, including captions with access keys.
        var groups = headers.Select((entry, index) => (Caption: MenuPath.StripAccessKey(entry.Header), Index: index))
            .GroupBy(entry => entry.Caption, StringComparer.OrdinalIgnoreCase).ToArray();
        var used = groups.Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups.Where(group => group.Count() > 1))
        {
            var differentOwners = group.Select(entry => ProjectToolchains.OwnerOf(headers[entry.Index].Toolchain)?.Id)
                .Distinct(StringComparer.Ordinal).Count() > 1;
            var format = localization.GetString("Str.Menu.ToolchainSuffix");
            foreach (var (_, index) in group)
            {
                var (toolchain, caption) = headers[index];
                var suffix = differentOwners ? ProjectToolchains.OwnerOf(toolchain)?.Title ?? toolchain.Id : toolchain.Id;
                var suffixed = string.Format(format, caption, suffix.Replace("_", "__"));
                var header = suffixed;
                // Owner titles and even formatted captions can still collide. Keep all distinct captions intact.
                for (var number = 2; !used.Add(MenuPath.StripAccessKey(header)); number++)
                    header = $"{suffixed} {number}";
                headers[index] = (toolchain, header);
            }
        }
        return headers;
    }
}
