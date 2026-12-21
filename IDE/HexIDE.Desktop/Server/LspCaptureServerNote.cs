using System.Text.Json.Serialization;
using HexIDE.Conversations;
using HexIDE.Lsp;

namespace HexIDE.Desktop.Server;

/// <summary>The registry's view of which language servers are configured and why they may be quiet (#7608).</summary>
internal static class LspCaptureServerNote
{
    private const string CaptureStateHint = "get_lsp_capture_state lists every configured language server.";

    internal static LspCaptureServerRow[] Rows(IEnumerable<LanguageServerConnection> connections) =>
        [.. connections.OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => new LspCaptureServerRow(
            c.Id, c.DisplayName, c.Extensions, c.State.ToString(), c.Attempt?.Steps.LastOrDefault()?.Detail))];

    internal static string? Describe(IReadOnlyList<LspCaptureServerRow> servers, CaptureEmptyReason reason,
        string? connectionId)
    {
        if (reason == CaptureEmptyReason.NoConnections)
        {
            var details = servers.Where(s => !string.IsNullOrWhiteSpace(s.Detail))
                .Select(s => $"'{s.Id}' is {s.State}. {s.Detail}").ToArray();
            return details.Length == 0 ? null
                : "The capture has no language-server connections, so there is nothing recorded. "
                  + "Nothing needs arming for envelopes to be recorded.\n"
                  + string.Join("\n", details) + "\n" + CaptureStateHint;
        }

        if (reason == CaptureEmptyReason.NoSuchConnection
            && servers.FirstOrDefault(s => string.Equals(s.Id, connectionId, StringComparison.Ordinal)) is { } server)
        {
            var detail = !string.IsNullOrWhiteSpace(server.Detail) ? server.Detail
                : $"It starts on the first document of a language it claims ({string.Join(", ", server.Extensions)}).";
            return $"The language server '{server.Id}' is configured and has no connection in the capture. "
                 + $"Its state is {server.State}.\n{detail}\n" + CaptureStateHint;
        }

        return null;
    }
}

internal record LspCaptureServerRow(
    string Id,
    string DisplayName,
    IReadOnlyList<string> Extensions,
    string State,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Detail);
