using System;
using System.Threading;
using System.Threading.Tasks;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;
using LspRange = HexIDE.Lsp.Messages.Range;

namespace HexIDE.Forms.ViewModels;

public partial class RelatedDocumentEditorViewModel : IQuickFixDocument
{
    internal bool IsReadOnly => LoadError is not null;
    internal bool IsClosed => closed;

    private void OnLoadErrorChanged()
    {
        OnPropertyChanged(nameof(IsReadOnly));
        Avalonia.Labs.Input.CommandManager.InvalidateRequerySuggested();
    }

    ISettingsService IQuickFixDocument.Settings => settings;
    bool IQuickFixDocument.IsReadOnly => IsReadOnly;
    string IQuickFixDocument.QuickFixesCaption =>
        HexIDE.Automation.MenuPath.StripAccessKey(localization.GetString("Str.CodeEditor.QuickFix.Title"));
    string IQuickFixDocument.NoCodeActionsMenuLabel => localization.GetString("Str.CodeEditor.NoCodeActions");

    bool IQuickFixDocument.MayHaveQuickFix(int offset) => MayHaveQuickFix(offset);
    Task<bool> IQuickFixDocument.HasQuickFixAsync(int offset, CancellationToken ct) => HasQuickFixAsync(offset, ct);
    Task<OfferedCodeAction[]> IQuickFixDocument.RequestCodeActionsAsync(int offset, CancellationToken ct) =>
        RequestCodeActionsAsync(offset, ct);
    Task<string?> IQuickFixDocument.ApplyCodeActionAsync(OfferedCodeAction action) => ApplyCodeActionAsync(action);
    Task IQuickFixDocument.ShowRefusalAsync(string message) =>
        windowManager.MessageBox(message, icon: MessageBoxIcon.Information);

    internal bool MayHaveQuickFix(int offset) => ProblemsToFix(offset, out _, out _).Length > 0;

    internal async Task<bool> HasQuickFixAsync(int offset, CancellationToken ct = default)
    {
        var diagnostics = ProblemsToFix(offset, out var uri, out var caret);
        if (uri is null || diagnostics.Length == 0) return false;
        var version = Document.Version;
        await FlushDocumentAsync(ct);
        return StillAsAsked(uri, version) && await lspClient.HasQuickFixAsync(uri, caret, diagnostics, ct);
    }

    internal async Task<OfferedCodeAction[]> RequestCodeActionsAsync(int offset, CancellationToken ct = default)
    {
        var diagnostics = ProblemsToFix(offset, out var uri, out var caret);
        if (uri is null || diagnostics.Length == 0) return [];
        var version = Document.Version;
        await FlushDocumentAsync(ct);
        return StillAsAsked(uri, version) ? await lspClient.RequestCodeActionsAsync(uri, caret, diagnostics, ct) : [];
    }

    private bool StillAsAsked(string uri, AvaloniaEdit.Document.ITextSourceVersion version) =>
        Document.Version == version && DocumentUri == uri && !IsReadOnly && !AwaitingDiagnostics;

    private Diagnostic[] ProblemsToFix(int offset, out string? uri, out LspRange caret)
    {
        caret = default!;
        uri = null;
        if (IsReadOnly || AwaitingDiagnostics) return [];
        uri = GetCapableDocumentUri("codeActionProvider");
        if (uri is null) return [];
        return QuickFixProblems.OnLineOf(Document, offset, session!.Diagnostics, out caret);
    }

    internal Task<string?> ApplyCodeActionAsync(OfferedCodeAction action, CancellationToken ct = default)
    {
        var service = editors?.Invoke() as EditorService;
        return EditorCodeAction.ApplyAsync(action, localization, (edit, snapshot) =>
            DocumentUri is null || IsReadOnly
                ? string.Format(localization.GetString("Str.CodeEditor.QuickFix.Refused"), RelatedDocument?.Name)
                : EditorService.ApplyWorkspaceEdit(edit, snapshot, localization, service, this),
            (uri, token) => EditorService.FlushWorkspaceTargetAsync(service, this, uri, token),
            command => service?.TryRunClientCommandAsync(command) ?? Task.FromResult(false), ct);
    }
}
