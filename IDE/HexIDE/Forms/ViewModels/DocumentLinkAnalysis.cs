using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AvaloniaEdit.Document;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;

namespace HexIDE.Forms.ViewModels;

internal sealed class DocumentLinkAnalysis : IDisposable
{
    private object? version;
    private string? uri;
    private Task<DocumentLink[]>? answer;
    private readonly Dictionary<DocumentLink, string> resolvedTargets = new(ReferenceEqualityComparer.Instance);
    private CancellationTokenSource lifetime = new();
    private bool disposed;

    internal Task<DocumentLink[]> GetAsync(TextDocument document, string? documentUri,
        Func<CancellationToken, Task<DocumentLink[]>> request, CancellationToken token)
    {
        if (!ReferenceEquals(version, document.Version) || uri != documentUri)
        {
            Invalidate();
            version = document.Version;
            uri = documentUri;
        }
        return (answer ??= request(lifetime.Token)).WaitAsync(token);
    }

    internal async Task<string?> ResolveTargetAsync(DocumentLink link, ILspClient client, CancellationToken token)
    {
        if (disposed || token.IsCancellationRequested || answer is not { } request) return null;
        if (resolvedTargets.TryGetValue(link, out var target)) return target;
        var resolved = await client.ResolveDocumentLinkAsync(link, token);
        if (disposed || token.IsCancellationRequested || !ReferenceEquals(request, answer)
            || resolved?.Target is not { Length: > 0 } resolvedTarget) return null;
        resolvedTargets[link] = resolvedTarget;
        return resolvedTarget;
    }

    internal void Invalidate()
    {
        if (disposed) return;
        lifetime.Cancel();
        lifetime.Dispose();
        lifetime = new();
        version = null;
        answer = null;
        resolvedTargets.Clear();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        lifetime.Cancel();
        lifetime.Dispose();
        resolvedTargets.Clear();
    }
}
