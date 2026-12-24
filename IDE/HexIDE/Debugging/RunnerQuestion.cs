using HexIDE.Automation;
using HexIDE.Forms.ViewModels;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;

namespace HexIDE.Debugging;

internal sealed record LaunchLabel(string Name, string Header);

/// <summary>Asks which runner F5 uses for a project two can run, the first time F5 starts it (#5917).</summary>
public sealed class RunnerQuestion(IWindowManager windows, ILocalizationService localization)
{
    internal static string NameOf(ContributedDebugLaunch? launch, ILocalizationService localization,
        IReadOnlyDictionary<string, LaunchLabel>? disambiguated = null) =>
        launch is null ? localization.GetString("Str.Menu.Run.RunWith.Interpreter")
            : disambiguated?.GetValueOrDefault(launch.Key)?.Name
                ?? string.Format(localization.GetString("Str.Menu.Run.RunWith.Launch"), launch.Title, launch.Origin);

    internal static string HeaderOf(ContributedDebugLaunch launch, ILocalizationService localization,
        IReadOnlyDictionary<string, LaunchLabel>? disambiguated) =>
        disambiguated?.GetValueOrDefault(launch.Key)?.Header ?? NameOf(launch, localization);

    /// <summary>Assigns longer headers in registration order across all launches, regardless of which ones can run the project (#7720).</summary>
    internal static IReadOnlyDictionary<string, LaunchLabel> Disambiguate(IReadOnlyList<ContributedDebugLaunch> registered,
        ILocalizationService localization, IEnumerable<string> toolchainHeaders)
    {
        var labels = new Dictionary<string, LaunchLabel>(StringComparer.Ordinal);
        if (registered.Count < 2) return labels;

        var captions = registered.Select(launch => MenuPath.StripAccessKey(NameOf(launch, localization))).ToArray();
        var counts = captions.GroupBy(caption => caption, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        if (counts.Count == registered.Count) return labels;

        var used = counts.Keys.Concat(toolchainHeaders.Select(MenuPath.StripAccessKey))
            .Append(MenuPath.StripAccessKey(NameOf(null, localization))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var format = localization.GetString("Str.Menu.Run.RunWith.LaunchFromId");
        var unavailable = localization.GetString("Str.Menu.Run.RunWith.Unavailable").Split("{0}");
        for (var i = 0; i < registered.Count; i++)
        {
            if (counts[captions[i]] == 1) continue;
            var launch = registered[i];
            var name = string.Format(format, launch.Title, launch.Origin, launch.OriginId);
            var header = string.Format(format, launch.Title, launch.Origin, launch.OriginId.Replace("_", "__"));
            header = ToolchainMenuHeaders.Unique(header, used, unavailable, out var number);
            labels.Add(launch.Key, new LaunchLabel(number > 1 ? $"{name} {number}" : name, header));
        }
        return labels;
    }

    /// <summary>Whether the question is showing, so a second F5 meanwhile asks nothing more.</summary>
    public bool IsAsking { get; private set; }

    /// <summary>The runner chosen, its launch null for the interpreter; null when the question was cancelled or closed.</summary>
    internal async Task<RunnerItem?> AskAsync(string projectName, IReadOnlyList<ContributedDebugLaunch> launches, bool engineRuns,
        IReadOnlyDictionary<string, LaunchLabel> launchHeaders)
    {
        IsAsking = true;
        try
        {
            var question = new ChooseRunnerViewModel(projectName, launches, engineRuns, localization, launchHeaders);
            return await windows.ShowDialog(question) ? question.SelectedRunner : null;
        }
        finally
        {
            IsAsking = false;
        }
    }
}
