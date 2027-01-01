// SPDX-License-Identifier: MIT
// Copyright (C) 2026 The HexIDE Authors

using System.Diagnostics;
using System.Text.Json;
using EmmyLua.LanguageServer.Framework.Protocol.JsonRpc;
using EmmyLua.LanguageServer.Framework.Server.Scheduler;
using Serilog;

namespace HexIDE.VbLspServer;

// Completion reads only published declaration snapshots; everything else stays sequential.
internal sealed class TimingScheduler(Func<NotificationMessage, TimingScheduler.DocumentSync?> readDocumentSync)
    : IScheduler, IDisposable
{
    private readonly SingleThreadScheduler worker = new();
    private readonly Lock syncLock = new();
    private readonly Dictionary<string, DocumentSync> latestText = new();
    private readonly Dictionary<NotificationMessage, DocumentSync> pendingSync = new(ReferenceEqualityComparer.Instance);
    private long requestEpoch;

    public void Schedule(Func<Message, Task> action, Message message)
    {
        var queued = Stopwatch.GetTimestamp();
        // Completion is answered beside the line, so no text that waits there is kept for it. The IDE asks for it at every letter.
        var overtakes = message is RequestMessage { Method: "textDocument/completion" };
        if (message is RequestMessage && !overtakes)
        {
            lock (syncLock) requestEpoch++;
        }
        else if (message is NotificationMessage notification && readDocumentSync(notification) is { } sync)
        {
            lock (syncLock)
            {
                if (latestText.Remove(sync.Uri, out var previous))
                    previous.Supersede(requestEpoch);
                if (sync.Text is not null)
                {
                    sync.RequestEpoch = requestEpoch;
                    latestText.Add(sync.Uri, sync);
                }
                pendingSync.Add(notification, sync);
            }
        }

        if (overtakes)
            _ = ExecuteAsync(action, message, queued);
        else
            worker.Schedule(m => ExecuteAsync(action, m, queued), message);
    }

    public DocumentSync? TakeDocumentSync(NotificationMessage notification)
    {
        lock (syncLock)
            return pendingSync.Remove(notification, out var sync) ? sync : null;
    }

    internal sealed class DocumentSync(string uri, string? text, int? version = null, bool refusedRange = false)
    {
        public string Uri { get; } = uri;
        public string? Text { get; } = text;
        public int? Version { get; } = version;
        public bool RefusedRange { get; } = refusedRange;
        public long RequestEpoch { get; set; }

        private enum State { Current, Superseded, Skippable }
        private volatile State state;

        public bool IsSuperseded => state != State.Current;
        public bool CanSkip => state == State.Skippable;

        // A request between texts can still use the earlier tree, even though its diagnostics would be stale.
        public void Supersede(long epoch) => state = RequestEpoch == epoch ? State.Skippable : State.Superseded;
    }

    private static async Task ExecuteAsync(Func<Message, Task> action, Message message, long queued)
    {
        var method = message switch
        {
            RequestMessage r => r.Method,
            NotificationMessage n => n.Method,
            _ => message.GetType().Name,
        };
        var started = Stopwatch.GetTimestamp();
        using var methodContext = Serilog.Context.LogContext.PushProperty("Method", method);
        using var idContext = Serilog.Context.LogContext.PushProperty("RequestId",
            message is RequestMessage request ? request.Id.StringValue ?? (object)request.Id.IntValue : null);
        var parameters = message switch
        {
            RequestMessage r => r.Params,
            NotificationMessage n => n.Params,
            _ => null,
        };
        var document = parameters?.RootElement is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty("textDocument", out var td)
            ? td : default;
        using var versionContext = Serilog.Context.LogContext.PushProperty("DocumentVersion",
            document.ValueKind == JsonValueKind.Object && document.TryGetProperty("version", out var version)
                && version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out var number)
                ? number : (int?)null);
        Log.Debug("{Method} queue wait {QueueMs} ms", method,
            Stopwatch.GetElapsedTime(queued).TotalMilliseconds);
        try { await action(message); }
        catch (Exception ex) { Log.Error(ex, "{Method} handler failed", method); }
        finally
        {
            Log.Debug("{Method} elapsed {ElapsedMs} ms", method,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    public void Dispose() => worker.Dispose();
}
