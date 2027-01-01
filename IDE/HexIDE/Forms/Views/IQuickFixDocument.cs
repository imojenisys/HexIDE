using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using HexIDE.Lsp;

namespace HexIDE.Forms.Views;

internal interface IQuickFixDocument : INotifyPropertyChanged
{
    ISettingsService Settings { get; }
    bool IsReadOnly { get; }
    event Action? LanguageServerStateChanged;
    string QuickFixesCaption { get; }
    string NoCodeActionsMenuLabel { get; }
    bool MayHaveQuickFix(int offset);
    Task<bool> HasQuickFixAsync(int offset, CancellationToken ct);
    Task<OfferedCodeAction[]> RequestCodeActionsAsync(int offset, CancellationToken ct = default);
    Task<string?> ApplyCodeActionAsync(OfferedCodeAction action);
    Task ShowRefusalAsync(string message);
}
