using System;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace HexIDE.Forms.Views;

internal sealed class ProjectTemplateCaption : TextBlock
{
    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override TextLayout CreateTextLayout(string? text)
    {
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var size = FontSize;
        while (true)
        {
            var layout = new TextLayout(text, typeface, size, Foreground, TextAlignment, TextWrapping,
                flowDirection: FlowDirection, maxWidth: Width);
            if ((layout.Width <= Width && layout.Height <= Height) || size <= 1)
                return layout;
            layout.Dispose();
            size = Math.Max(1, size - 0.5);
        }
    }
}
