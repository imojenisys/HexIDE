using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBListView
{
    private VBFont DrawingFont => AttachedProperties.GetFont(this) ?? VBFont.Default;
    // Only report view was measured in #2895; keep the other views' drawing font unchanged.
    // #9031 adds the icon labels.
    private bool UsesControlFont => Number("View") == 3;
    internal Typeface LabelTypeface => UsesControlFont
        ? new(DrawingFont.ToFontFamily(), DrawingFont.ToFontStyle(), DrawingFont.ToFontWeight()) : new("Arial");
    internal double LabelFontSize => UsesControlFont ? DrawingFont.ToFontSize() : 11;
    private TextDecorationCollection? LabelTextDecorations => DrawsControlFont ? FontDecorationDrawing.For(DrawingFont) : null;

    private static double LineHeight(VBFont font) => new FormattedText("Ag", CultureInfo.InvariantCulture,
        FlowDirection.LeftToRight, new Typeface(font.ToFontFamily(), font.ToFontStyle(), font.ToFontWeight()),
        font.ToFontSize(), Brushes.Black).Height;

    private double FontHeightGrowth => FontLines.Of(DrawingFont) is { } line ? line.Height - 13
        : Math.Max(0, LineHeight(DrawingFont) - LineHeight(VBFont.Default));

    private bool DrawsControlFont => UsesControlFont || Number("View") is 0 or 1;
    internal double DrawnFontSize => DrawsControlFont ? DrawingFont.ToFontSize() : LabelFontSize;

    private Typeface DrawnTypeface(bool bold = false) => DrawsControlFont
        ? new(DrawingFont.ToFontFamily(), DrawingFont.ToFontStyle(),
            bold ? FontWeight.Bold : DrawingFont.ToFontWeight())
        : new(LabelTypeface.FontFamily, LabelTypeface.Style, bold ? FontWeight.Bold : LabelTypeface.Weight);

    private bool Flag(string name) => (bool)properties[name].Value!;
    private long Number(string name) => (long)properties[name].Value!;
    private static IBrush SystemBrush(VbSystemColor color) => VBColor.FromSystemColor(color).ToBrush();

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
            return;
        var area = new Rect(Bounds.Size);
        using var clip = context.PushClip(area);
        context.FillRectangle(VBColor.FromOle(Number("BackColor")).ToBrush(), area);
        var frame = new Pen(SystemBrush(VbSystemColor.Btnshadow));
        VBClientEdge.Draw(context, Bounds.Size, Number("Appearance") == 1, Number("BorderStyle") == 1);
        var viewport = GetViewport(Bounds.Size);
        var content = viewport.Content;
        if (content.Width <= 0 || content.Height <= 0)
            return;
        using var contentClip = context.PushClip(content);

        var rowHeight = viewport.RowHeight;
        var report = Number("View") == 3;
        if (HasReportHeader)
        {
            var x = viewport.ColumnLeft;
            foreach (var column in Columns.DisplayOrder)
            {
                var cell = new Rect(x, content.Y, ColumnPixelWidth(column), HeaderHeight);
                context.FillRectangle(SystemBrush(VbSystemColor.Btnface), cell);
                context.DrawRectangle(null, frame, cell);
                var textCell = cell.Deflate(new Thickness(3, 1));
                if (ImageSize("ColumnHeaderIcons") is { } size && FindImage("ColumnHeaderIcons", column.Icon) is { } picture)
                {
                    using (context.PushClip(cell))
                        DrawImage(context, "ColumnHeaderIcons", picture, new Rect(new Point(cell.X + 6, cell.Y + 2), size));
                    var indent = size.Width + 20;
                    textCell = new Rect(textCell.X + indent, textCell.Y, Math.Max(0, textCell.Width - indent), textCell.Height);
                }
                DrawText(context, column.Text, textCell, column.Alignment, centerVertically: ImageSize("ColumnHeaderIcons") is not null);
                x += cell.Width;
            }
        }
        var rows = viewport.Rows;
        if (rows.Height <= 0)
            return;
        using var rowsClip = report ? context.PushClip(rows) : default;
        if (report && Flag("GridLines"))
        {
            var grid = new Pen(SystemBrush(VbSystemColor.Btnface));
            for (var y = rows.Y + rowHeight; y < content.Bottom; y += rowHeight)
                context.DrawLine(grid, new Point(content.X, y), new Point(content.Right, y));
            var x = viewport.ColumnLeft;
            foreach (var column in Columns.DisplayOrder)
            {
                x += ColumnPixelWidth(column);
                context.DrawLine(grid, new Point(x, rows.Y), new Point(x, content.Bottom));
            }
        }

        foreach (var (item, cell, row) in ItemCells(viewport))
        {
            if (!report)
            {
                DrawItem(context, item, cell, row, Number("View") == 0);
                continue;
            }
            if (!IsEnabled)
            {
                var width = Columns.DisplayOrder.Sum(ColumnPixelWidth);
                context.FillRectangle(SystemBrush(VbSystemColor.Btnface), new Rect(viewport.ColumnLeft, row.Y, width, row.Height));
            }
            if (Flag("FullRowSelect") && ShowSelection(item))
                context.FillRectangle(SelectionBrush(), row);
            var x = viewport.ColumnLeft;
            foreach (var column in Columns.DisplayOrder)
            {
                var columnCell = new Rect(x, row.Y, ColumnPixelWidth(column), rowHeight);
                var subIndex = Columns.Entries.IndexOf(column);
                if (subIndex == 0)
                    DrawItem(context, item, columnCell, row, false);
                else
                {
                    var sub = item.SubItems.Entries.ElementAtOrDefault(subIndex - 1);
                    var subCell = columnCell.Deflate(new Thickness(3, 1));
                    if (sub is not null && ImageSize("SmallIcons") is { } size && FindImage("SmallIcons", sub.ReportIcon) is { } picture)
                    {
                        using (context.PushClip(columnCell))
                            DrawImage(context, "SmallIcons", picture, new Rect(columnCell.TopLeft, size));
                        subCell = new Rect(subCell.X + size.Width, subCell.Y, Math.Max(0, subCell.Width - size.Width), subCell.Height);
                    }
                    DrawText(context, sub?.Text ?? "", subCell, column.Alignment,
                        foreground: Flag("FullRowSelect") && ShowSelection(item) && (IsFocused || !IsEnabled)
                            ? SystemBrush(VbSystemColor.Highlighttext) : sub is null ? null : VBColor.FromOle(sub.ForeColor).ToBrush(),
                        bold: sub is not null && sub.Bold, centerVertically: SmallIconSize is not null);
                }
                x += columnCell.Width;
            }
        }
    }

    private double TextWidth(string text) => DrawsControlFont ? CaptionWidths.Of(DrawingFont, text)
        : new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            LabelTypeface, LabelFontSize, Brushes.Black).Width;

    // Each layout asks for it, and measuring takes long: 5,000 captions took 0.4 s at each step of the bar (#9272).
    private double? widestLabel;
    private VBFont? widestFont;

    private double WidestLabel
    {
        get
        {
            VBFont? font = DrawsControlFont ? DrawingFont : null;
            if (widestLabel is not { } widest || widestFont != font)
            {
                widestFont = font;
                widestLabel = widest = Items.Entries.Select(item => TextWidth(item.Caption)).DefaultIfEmpty(0).Max();
            }
            return widest;
        }
    }

    private bool ShowSelection(ListViewItem item) => item.IsSelected && (IsFocused || !Flag("HideSelection") || !IsEnabled);
    private IBrush SelectionBrush() => SystemBrush(IsFocused || !IsEnabled ? VbSystemColor.Highlight : VbSystemColor.Btnface);

    internal Rect GetItemLabelBounds(int index)
    {
        foreach (var (item, cell, _) in ItemCells())
            if (ReferenceEquals(item, Items.Entries[index]))
                return ItemLabelBounds(item, cell);
        return default;
    }

    private Rect ItemLabelBounds(ListViewItem item, Rect cell)
    {
        var label = ItemLabel(item, cell);
        if (Checkboxes)
            label = new Rect(label.X + 16, label.Y, Math.Max(0, label.Width - 16), label.Height);
        var width = Math.Min(label.Width, TextWidth(item.Caption) + 4);
        return new Rect(Number("View") == 0 ? label.Center.X - width / 2 : label.X, label.Y, width, label.Height);
    }

    private void DrawItem(DrawingContext context, ListViewItem item, Rect cell, Rect row, bool icon)
    {
        if (cell.Width <= 0 || cell.Height <= 0)
            return;
        var member = icon ? "Icons" : "SmallIcons";
        using (context.PushClip(cell))
            DrawImage(context, member, FindImage(member, icon ? item.Icon : item.SmallIcon), ItemIconBounds(cell),
                ShowSelection(item), item.Ghosted);
        var label = ItemLabel(item, cell);
        var unwrappedIcon = icon && !Flag("LabelWrap");
        if (Checkboxes)
            label = new Rect(label.X + 16, label.Y, Math.Max(0, label.Width - 16), label.Height);
        var highlight = !icon && Number("View") == 3 && Flag("FullRowSelect") ? row
            : ItemLabelBounds(item, cell);
        var selected = ShowSelection(item);
        if (selected && !(Number("View") == 3 && Flag("FullRowSelect")))
            context.FillRectangle(SelectionBrush(), highlight);
        if (Checkboxes && item.HasCheckbox)
        {
            using var checkboxClip = context.PushClip(cell);
            var box = CheckboxBounds(item, cell);
            context.DrawRectangle(Brushes.White, new Pen(SystemBrush(VbSystemColor.Btnshadow)), box);
            if (item.Checked)
            {
                var pen = new Pen(Brushes.Black, 2);
                context.DrawLine(pen, new Point(box.X + 2, box.Y + 6), new Point(box.X + 5, box.Y + 9));
                context.DrawLine(pen, new Point(box.X + 5, box.Y + 9), new Point(box.Right - 2, box.Y + 2));
            }
        }
        var foreground = selected && (IsFocused || !IsEnabled) ? SystemBrush(VbSystemColor.Highlighttext)
            : VBColor.FromOle(item.ForeColor).ToBrush();
        using (context.PushClip(unwrappedIcon ? new Rect(Bounds.Size) : cell.WithHeight(Math.Max(cell.Height, label.Bottom - cell.Top))))
            DrawText(context, item.Caption, label, icon ? 2 : 0, foreground, item.Bold, icon && Flag("LabelWrap"),
                centerVertically: SmallIconSize is not null && Number("View") is 2 or 3);
        if (IsFocused && ReferenceEquals(SelectedItem, item))
            context.DrawRectangle(null, new Pen(SystemBrush(VbSystemColor.Windowtext), 1, new DashStyle([1, 1], 0)), highlight.Deflate(0.5));
    }

    private void DrawText(DrawingContext context, string text, Rect cell, int alignment = 0,
        IBrush? foreground = null, bool bold = false, bool wrap = false, bool centerVertically = false)
    {
        if (cell.Width <= 0 || cell.Height <= 0)
            return;
        using var clip = context.PushClip(cell);
        var face = DrawnTypeface(bold);
        var brush = foreground ?? SystemBrush(VbSystemColor.Windowtext);
        var spacing = 0.0;
        if (DrawsControlFont)
        {
            var font = bold ? AvaloniaInterop.FontMembers.With(DrawingFont, weight: VBFont.BoldWeight) : DrawingFont;
            var drawn = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, DrawnFontSize, brush);
            spacing = LetterFit.Between(text, drawn.Width, CaptionWidths.Of(font, text));
        }
        using var layout = new TextLayout(text, face, DrawnFontSize, brush,
            textAlignment: alignment switch { 1 => TextAlignment.Right, 2 => TextAlignment.Center, _ => TextAlignment.Left },
            textWrapping: wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, textTrimming: TextTrimming.CharacterEllipsis,
            maxWidth: cell.Width, maxHeight: cell.Height,
            letterSpacing: spacing, textDecorations: DrawsControlFont ? FontDecorationDrawing.For(DrawingFont) : null);
        var offset = centerVertically ? Math.Max(0, (cell.Height - layout.Height) / 2) : 0;
        layout.Draw(context, cell.TopLeft + new Vector(0, offset));
    }
}
