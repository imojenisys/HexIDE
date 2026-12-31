using HexIDE.Lsp.Messages;

namespace HexIDE.Events;

internal sealed record BuildStatusEvent(string? Message) : IEvent;

internal sealed record BuildDiagnosticsEvent(Location? FirstError, bool ShowList) : IEvent;
