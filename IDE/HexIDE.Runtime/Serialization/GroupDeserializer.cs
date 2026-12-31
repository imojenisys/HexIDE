using System;
using System.Collections.Generic;

namespace HexIDE.Runtime.Serialization;

public class GroupDeserializer
{
    public SerializedProjectGroup Deserialize(string source) => Deserialize(source, requireGroup: false);

    internal SerializedProjectGroup Deserialize(string source, bool requireGroup)
    {
        var hasHeader = false;
        string? startupRelPath = null;
        var startupPosition = 0;
        var projectPaths = new List<string>();
        var unknownLines = new List<string>();

        foreach (var line in source.Split('\n'))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed))
                continue;
            if (trimmed.Equals("VBGROUP 5.0", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("VBGROUP 5.00", StringComparison.OrdinalIgnoreCase))
                hasHeader = true;
            else if (trimmed.StartsWith("StartupProject=", StringComparison.OrdinalIgnoreCase))
            {
                startupRelPath = trimmed[15..];
                startupPosition = projectPaths.Count;
            }
            else if (trimmed.StartsWith("Project=", StringComparison.OrdinalIgnoreCase))
                projectPaths.Add(trimmed[8..]);
            else
                unknownLines.Add(trimmed);
        }

        // Older HexIDE files listed startup twice. Their Project= lines own the order (#579).
        if (startupRelPath != null && !projectPaths.Exists(path =>
                string.Equals(path, startupRelPath, StringComparison.OrdinalIgnoreCase)))
            projectPaths.Insert(startupPosition, startupRelPath);

        if (requireGroup && !hasHeader && !projectPaths.Exists(path => path.Length != 0))
            throw new System.IO.InvalidDataException("The file contains no project group header or project entry.");

        return new SerializedProjectGroup(startupRelPath, projectPaths, unknownLines);
    }
}
