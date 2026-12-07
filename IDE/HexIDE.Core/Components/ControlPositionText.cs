using System;
using System.Globalization;

namespace HexIDE.Runtime.Components;

/// <summary>
/// Formats a whole-twip position with a magnitude of 100000 through 999999 in exponent form, as VB6
/// saves it, and returns <see langword="null"/> otherwise.
/// Public only so the Basic provider can call it without Core's internal grant (#5810 row 9).
/// Add-ins must avoid this helper, which is outside the add-in API. It leaves Core with #6414.
/// </summary>
public static class ControlPositionText
{
    // The threshold fits the saves of 99990 and 100005 (#6141, oracle PR #6133).
    // Six significant digits hold every whole twip in this range exactly.
    public static string? FormatExponent(double twips) =>
        Math.Abs(twips) is >= 100000 and <= 999999 && twips == Math.Truncate(twips)
            ? twips.ToString("0.00000e0", CultureInfo.InvariantCulture)
            : null;
}
