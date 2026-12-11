using System;

namespace HexIDE.Projects;

internal sealed class QuotedTextRefusal(string places)
    : OperationCanceledException(
        $"Nothing was saved. {places} holds a line break or a NUL character that can't be written to the form file. Change it before saving (#6771).")
{
    internal string Places { get; } = places;
}
