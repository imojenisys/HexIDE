using Avalonia.Threading;
using HexIDE.Addins;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;
using Serilog;

namespace HexIDE.IDE;

public sealed class CodeEditorClientActions(Func<IEditorService> editors, IEventBus events) : IAddinCodeEditorActions
{
    public Task<bool> StartRenameAsync(string uri, Position position, CancellationToken cancellationToken) =>
        Dispatcher.UIThread.InvokeAsync(() => StartRenameAsync(editors(), null, uri, position),
            DispatcherPriority.Normal, cancellationToken).GetTask().Unwrap();

    public Task<bool> GoToLocationAsync(string uri, HexIDE.Lsp.Messages.Range range,
        CancellationToken cancellationToken) =>
        Dispatcher.UIThread.InvokeAsync(() => GoToLocation(editors(), uri, range),
            DispatcherPriority.Normal, cancellationToken).GetTask();

    public async Task ShowReferencesAsync(IReadOnlyList<Location> locations, CancellationToken cancellationToken) =>
        await Dispatcher.UIThread.InvokeAsync(() => ShowReferences(events, locations),
            DispatcherPriority.Normal, cancellationToken);

    internal static Task<bool> StartRenameAsync(IEditorService editors, CodeEditorViewModel? current,
        string uri, Position position)
    {
        var target = current is not null && LspDocumentUri.AreSame(uri, current.GetDocumentUriPublic())
            ? current : editors.OpenCodeForUri(uri);
        return target?.StartRenameAtAsync(position) ?? Task.FromResult(false);
    }

    internal static AvaloniaEdit.Document.TextLocation EditorLocation(Position position) =>
        new(position.Line + 1, position.Character + 1);

    private static bool GoToLocation(IEditorService editors, string uri, HexIDE.Lsp.Messages.Range range)
    {
        var target = editors.OpenCodeForUri(uri);
        if (target is null || !TryOffset(range.Start, out var start) || !TryOffset(range.End, out var end)
            || end < start) return false;
        target.NavigateToOffset(start);
        target.SelectionLength = end - start;
        return true;

        bool TryOffset(Position position, out int offset)
        {
            offset = 0;
            if (position.Line < 0 || position.Line >= target.Document.LineCount || position.Character < 0
                || position.Character > target.Document.GetLineByNumber(position.Line + 1).Length) return false;
            var location = EditorLocation(position);
            offset = target.Document.GetOffset(location.Line, location.Column);
            return true;
        }
    }

    internal static async Task<bool> TryRunAsync(Command command, IEditorService? editors, IEventBus? events,
        CodeEditorViewModel? current = null)
    {
        if (command.CommandName is "editor.action.rename" && editors is not null)
        {
            try
            {
                if (command.Arguments is not { Length: >= 2 } args) return false;
                var uri = args[0].GetString();
                if (uri is null) return false;
                var position = new Position(args[1].GetProperty("line").GetInt32(), args[1].GetProperty("character").GetInt32());
                return await StartRenameAsync(editors, current, uri, position);
            }
            catch (Exception error) when (error is System.Text.Json.JsonException or InvalidOperationException
                or KeyNotFoundException or FormatException)
            {
                Log.Warning(error, "Invalid rename client command arguments");
                return false;
            }
        }
        if (command.CommandName is "editor.action.showReferences" && events is not null)
        {
            if (command.Arguments is not { Length: >= 3 } arguments
                || arguments[2].ValueKind != System.Text.Json.JsonValueKind.Array) return true;
            try
            {
                var locations = arguments[2].EnumerateArray().Select(item =>
                {
                    var range = item.GetProperty("range");
                    Position ReadPosition(string name)
                    {
                        var p = range.GetProperty(name);
                        return new Position(p.GetProperty("line").GetInt32(), p.GetProperty("character").GetInt32());
                    }
                    return new Location(item.GetProperty("uri").GetString()!,
                        new HexIDE.Lsp.Messages.Range(ReadPosition("start"), ReadPosition("end")));
                }).ToArray();
                ShowReferences(events, locations);
            }
            catch (Exception error) when (error is System.Text.Json.JsonException or InvalidOperationException
                or KeyNotFoundException or FormatException)
            {
                Log.Warning(error, "Invalid show-references code lens arguments");
            }
            return true;
        }
        return false;
    }

    internal static void ShowReferences(IEventBus events, IReadOnlyList<Location> locations) =>
        events.Publish(new ShowReferenceLocationsEvent(locations.ToArray()));
}
