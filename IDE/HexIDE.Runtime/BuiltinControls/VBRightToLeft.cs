using System.Globalization;
using Avalonia.Media;

namespace HexIDE.Runtime.BuiltinControls;

internal static class VBRightToLeft
{
    // #9198: VB6 follows the Windows language for non-Unicode programs. Off Windows the run's culture stands in for it.
    internal static bool Supported => (WindowsLanguages.Current is { } languages
        ? CultureInfo.GetCultureInfo(languages.SystemLocale) : VbLocale.Current).TextInfo.ANSICodePage is 1255 or 1256;

    internal static FlowDirection Direction(bool requested) =>
        requested && Supported ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}
