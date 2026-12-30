using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components.InBox;

namespace HexIDE.Runtime.BuiltinControls;

internal sealed partial class VBTreeView
{
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.DrawRectangle(Brushes.White, null, new Rect(Bounds.Size));
        VBClientEdge.Draw(context, Bounds.Size, sunken, singleBorder);
        var viewport = new Rect(ClientEdge, ClientEdge, ClientWidth, ClientHeight);
        using var clip = context.PushClip(viewport);
        var offset = new Vector(ClientEdge - horizontal.Value, ClientEdge - vertical.Value * RowHeight);
        var row = 0;
        foreach (var root in Nodes.Roots) DrawNode(root, 0);

        void DrawNode(TreeNode node, int depth)
        {
            var layout = LayoutRow(depth, row++);
            var height = layout.Label.Height;
            var x = layout.Start + offset.X;
            var y = layout.Label.Y + offset.Y;
            var center = y + height / 2;
            var branch = layout.Branch + offset.X;
            var pen = new Pen(Brushes.Gray, 1);
            if (depth > 0 || lineStyle == 1)
            {
                if ((style & 4) != 0)
                {
                    context.DrawLine(pen, new Point(branch, y), new Point(branch, center));
                    context.DrawLine(pen, new Point(branch, center), new Point(x, center));
                    if (node.Next is not null)
                        context.DrawLine(pen, new Point(branch, center), new Point(branch, y + SubtreeRows(node) * height));
                }
                if ((style & 2) != 0 && node.ChildNodes.Count > 0)
                {
                    context.DrawRectangle(Brushes.White, pen, new Rect(branch - 4, center - 4, 8, 8));
                    context.DrawLine(pen, new Point(branch - 2, center), new Point(branch + 2, center));
                    if (!node.Expanded)
                        context.DrawLine(pen, new Point(branch, center - 2), new Point(branch, center + 2));
                }
            }
            if (layout.Box.Width > 0)
            {
                context.DrawRectangle(Brushes.White, pen, new Rect(x, center - 6, 12, 12));
                if (node.Checked)
                {
                    context.DrawLine(new Pen(Brushes.Black, 2), new Point(x + 2, center), new Point(x + 5, center + 3));
                    context.DrawLine(new Pen(Brushes.Black, 2), new Point(x + 5, center + 3), new Point(x + 10, center - 3));
                }
            }
            DrawNodeImage(context, node, layout.Picture.Translate(offset), viewport);
            x = layout.Label.X + offset.X;
            var focused = IsFocused && IsEnabled;
            var selected = node.Selected && (focused || !hideSelection);
            var font = NodeFont(node);
            var face = NodeTypeface(font);
            var size = NodeFontSize(font);
            var brush = selected && focused ? Brushes.White : selected && !IsEnabled ? SystemBrush(VbSystemColor.Graytext)
                : VBColor.FromOle(node.ForeColor).ToBrush();
            var drawn = new FormattedText(node.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush);
            var width = CaptionWidths.Of(font, node.Text);
            using var text = new TextLayout(node.Text, face, size, brush, textDecorations: FontDecorationDrawing.For(font),
                letterSpacing: LetterFit.Between(node.Text, drawn.Width, width));
            if (!selected && node.BackColor != unchecked((int)0x80000005))
                context.DrawRectangle(VBColor.FromOle(node.BackColor).ToBrush(), null, new Rect(x, y, width + 4, height));
            // Without the focus it's on the button's grey, and a disabled TreeView's text is grey too (measured, #1086).
            if (selected)
                context.DrawRectangle(focused ? Brushes.Navy : SystemBrush(VbSystemColor.Btnface), null,
                    new Rect(x, y, width + 4, height));
            using (context.PushClip(new Rect(x, y, width + 4, height)))
                text.Draw(context, new Point(x + 2, y + Math.Max(0, (height - text.Height) / 2)));
            if (node.Expanded)
                foreach (var child in node.ChildNodes) DrawNode(child, depth + 1);
        }
    }

    private VBFont DrawingFont => AttachedProperties.GetFont(this) ?? VBFont.Default;

    private VBFont NodeFont(TreeNode node) => node.Bold && !DrawingFont.Bold
        ? FontMembers.With(DrawingFont, weight: VBFont.BoldWeight) : DrawingFont;

    private double LabelWidth(TreeNode node) => CaptionWidths.Of(NodeFont(node), node.Text) + 4;

    private static bool UsesDefaultFace(VBFont font) =>
        font.FontFamilyName.Equals(VBFont.Default.FontFamilyName, StringComparison.OrdinalIgnoreCase);

    private static Typeface NodeTypeface(VBFont font) =>
        new(UsesDefaultFace(font) ? FontFamily.Default : font.ToFontFamily(), font.ToFontStyle(), font.ToFontWeight());

    private static double NodeFontSize(VBFont font) =>
        UsesDefaultFace(font) && font.Size == VBFont.Default.Size ? 13 : font.ToFontSize();

    private static IBrush SystemBrush(VbSystemColor color) => VBColor.FromSystemColor(color).ToBrush();

    private static int SubtreeRows(TreeNode node) => 1 +
        (node.Expanded ? node.ChildNodes.Sum(SubtreeRows) : 0);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsFocusedProperty || change.Property == IsEnabledProperty) InvalidateVisual();
        if (change.Property == AttachedProperties.FontProperty)
        {
            InvalidateImages();
            UpdateLabelEditorFont();
        }
    }
}
