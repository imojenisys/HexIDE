using HexIDE.IDE;

namespace HexIDE.Events;

/// <summary>A personal-state save or removal. A null reason means it succeeded. Profile translations have no project.</summary>
internal sealed record PersonalSaveEvent(string Path, string? Reason, string? ProjectPath = null) : IEvent;
