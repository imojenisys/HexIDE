// SPDX-License-Identifier: MIT
// Copyright (C) 2027 The HexIDE Authors
// This file is part of HexIDE.

namespace HexIDE.Language;

/// <summary>Optional project-format support for correcting a physical line as the editor commits it.</summary>
public interface ILineCommitFormatter
{
    /// <summary>
    /// Returns same-length corrected casing and an optional insertion at a line-relative offset.
    /// Each is null if no change is needed. <paramref name="closeLiteral"/> allows insertion to complete a literal.
    /// <paramref name="leavingLine"/> indicates navigation away from the line.
    /// </summary>
    (string? CasedText, TextChange? Insertion) NormalizeLine(string line, bool closeLiteral, bool leavingLine);
}
