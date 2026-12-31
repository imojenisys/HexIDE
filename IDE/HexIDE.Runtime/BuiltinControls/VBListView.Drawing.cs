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
    // #9308 measures the same Font in List view.
    internal Typeface LabelTypeface => new(DrawingFont.ToFontFamily(), DrawingFont.ToFontStyle(), DrawingFont.ToFontWeight());
    internal double LabelFontSize => DrawingFont.ToFontSize();
    private TextDecorationCollection? LabelTextDecorations => FontDecorationDrawing.For(DrawingFont);

    private static double LineHeight(VBFont font) => new FormattedText("Ag", CultureInfo.InvariantCulture,
        FlowDirection.LeftToRight, new Typeface(font.ToFontFamily(), font.ToFontStyle(), font.ToFontWeight()),
        font.ToFontSize(), Brushes.Black).Height;

    // #9308 measures the actual 14-point Arial bold font between the entries in FontLines.
    private bool MeasuredArial => DrawingFont.FontFamilyName.Equals("Arial", StringComparison.OrdinalIgnoreCase) && !DrawingFont.Italic;
    private bool Arial14Bold => MeasuredArial && DrawingFont.Size == 14 && DrawingFont.Weight >= VBFont.BoldWeight;
    private double FontPixelHeight => Arial14Bold ? 22 : FontLines.Of(DrawingFont)?.Height
        ?? 13 + Math.Max(0, LineHeight(DrawingFont) - LineHeight(VBFont.Default));
    private double FontHeightGrowth => FontPixelHeight - 13;
    private double ZeroWidth => Arial14Bold ? 11
        : MeasuredArial && DrawingFont.Size == 8.25 && DrawingFont.Weight < VBFont.BoldWeight ? 6
        : Math.Max(1, Math.Round(TextWidth("0")));

    internal double DrawnFontSize => LabelFontSize;

    private Typeface DrawnTypeface(bool bold = false) => bold
        ? new(LabelTypeface.FontFamily, LabelTypeface.Style, FontWeight.Bold) : LabelTypeface;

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
        PaintListColumns();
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

    private double TextWidth(string text) => CaptionWidths.Of(DrawingFont, text);

    // Each layout asks for it, and measuring takes long: 5,000 captions took 0.4 s at each step of the bar (#9272).
    private double? widestLabel;
    private VBFont? widestFont;

    private double WidestLabel
    {
        get
        {
            var font = DrawingFont;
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
        var width = Math.Min(label.Width, TextWidth(item.Caption) + (Number("View") == 3 ? 8 : 4));
        return new Rect(Number("View") == 0 ? label.Center.X - width / 2 : label.X, label.Y, width, label.Height);
    }

    private void DrawItem(DrawingContext context, ListViewItem item, Rect cell, Rect row, bool icon)
    {
        if (cell.Width <= 0 || cell.Height <= 0)
            return;
        var member = icon ? "Icons" : "SmallIcons";
        using (icon ? default : context.PushClip(cell))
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
        using (context.PushClip(unwrappedIcon || Number("View") == 1 ? new Rect(Bounds.Size)
            : cell.WithHeight(Math.Max(cell.Height, label.Bottom - cell.Top))))
            DrawText(context, item.Caption, label, icon ? 2 : 0, foreground, item.Bold, icon && Flag("LabelWrap"),
                centerVertically: Number("View") == 2 || SmallIconSize is not null && Number("View") == 3);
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
        var font = bold ? AvaloniaInterop.FontMembers.With(DrawingFont, weight: VBFont.BoldWeight) : DrawingFont;
        var drawn = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, DrawnFontSize, brush);
        var spacing = LetterFit.Between(text, drawn.Width, CaptionWidths.Of(font, text));
        using var layout = new TextLayout(text, face, DrawnFontSize, brush,
            textAlignment: alignment switch { 1 => TextAlignment.Right, 2 => TextAlignment.Center, _ => TextAlignment.Left },
            textWrapping: wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, textTrimming: TextTrimming.CharacterEllipsis,
            maxWidth: cell.Width, maxHeight: cell.Height,
            letterSpacing: spacing, textDecorations: LabelTextDecorations);
        var offset = centerVertically ? Math.Max(0, (cell.Height - layout.Height) / 2) : 0;
        layout.Draw(context, cell.TopLeft + new Vector(0, offset));
    }
}
