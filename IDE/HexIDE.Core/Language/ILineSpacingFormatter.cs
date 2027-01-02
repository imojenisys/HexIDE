// SPDX-License-Identifier: MIT
// Copyright (C) 2027 The HexIDE Authors
// This file is part of HexIDE.

using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Language;

/// <summary>Optional project-format support for spacing a committed line.</summary>
public interface ILineSpacingFormatter
{
    /// <summary>Whether this physical line continues into the next one.</summary>
    bool Continues(string line) => false;

    /// <summary>
    /// Returns ordered, non-overlapping replacements of spaces and tabs on the selected physical line,
    /// with offsets relative to that line. The statement's other lines and the project supply syntax context.
    /// </summary>
    IReadOnlyList<TextChange> SpaceLine(IReadOnlyList<string> statement, int line, bool isClass, ProjectDefinition project);
}
