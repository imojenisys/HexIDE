using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HexIDE.Localization;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;

namespace HexIDE.Forms.ViewModels;

internal static class EditorCodeAction
{
    internal static async Task<string?> ApplyAsync(OfferedCodeAction action, ILocalizationService localization,
        Func<WorkspaceEdit, Func<string, RenameDocumentSnapshot?>?, string?> applyEdit,
        Func<string, CancellationToken, Task> flushTarget, Func<Command, Task<bool>> runClientCommand, CancellationToken ct)
    {
        if (action.DisabledReason is { } disabled) return disabled;
        if (action.Resolve is { } resolve) action = await resolve(ct);
        if (action.DisabledReason is { } resolvedReason) return resolvedReason;
        if (action.Edit is null && action.Command is null) return localization.GetString("Str.CodeEditor.QuickFix.NoEdit");
        if (action.Edit is { } edit && applyEdit(edit, action.DocumentFor) is { } refusal) return refusal;
        if (action.Command is { } command)
        {
            if (action.Edit is { } applied)
            {
                var uris = applied.DocumentChanges is { } changes
                    ? changes.Where(c => c.TextDocument is not null).Select(c => c.TextDocument!.Uri)
                    : applied.Changes?.Keys.AsEnumerable() ?? [];
                foreach (var uri in uris.Distinct(LspDocumentUri.Comparer))
                    await flushTarget(uri, ct);
            }
            if (await runClientCommand(command)) return null;
            if (action.CanExecute?.Invoke(command) != true || action.Execute is not { } execute)
                return string.Format(localization.GetString("Str.CodeEditor.QuickFix.UnsupportedCommand"), command.CommandName);
            try { await execute(command, ct); }
            catch (HexIDE.Addins.AddinCommandException ex) { return ex.Message; }
        }
        return null;
    }
}
