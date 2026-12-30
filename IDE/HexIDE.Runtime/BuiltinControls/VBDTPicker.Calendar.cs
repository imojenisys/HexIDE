using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBDTPicker
{
    private Popup? calendar;
    private CalendarFace? calendarFace;
    private (DateTime Date, VbDate? Saved) beforeCalendar;
    private bool closingCalendar;

    internal bool CalendarOpen => calendar?.IsOpen == true;

    private async ValueTask OpenCalendar()
    {
        if (!AcceptsPickerInput || isNull || Spins || CalendarOpen)
            return;
        ClearDigits();
        beforeCalendar = (current, savedCurrent);
        if (calendar is null)
        {
            calendarFace = new CalendarFace(this);
            calendar = new Popup
            {
                Child = calendarFace,
                PlacementTarget = this,
                Placement = PlacementMode.BottomEdgeAlignedLeft,
                HorizontalOffset = 4,
                IsLightDismissEnabled = true,
                OverlayDismissEventPassThrough = false,
            };
            calendar.Closed += CalendarDismissed;
            LogicalChildren.Add(calendar);
            // As a combo box's list: whoever looks for the open popups of a window goes through its visual tree.
            VisualChildren.Add(calendar);
        }
        calendar.IsOpen = true;
        if (CalendarOpen)
            await RaiseInputEvent(DTPickerComponentClass.DropDownEvent);
    }

    private void CloseCalendar()
    {
        if (calendar is not { IsOpen: true })
            return;
        closingCalendar = true;
        try { calendar.IsOpen = false; }
        finally { closingCalendar = false; }
    }

    private void CalendarDismissed(object? sender, EventArgs e)
    {
        if (!closingCalendar && AcceptsPickerInput)
        {
            var generation = inputGeneration;
            keys.Dispatch(_ => CanContinue(generation)
                ? RaiseInputEvent(DTPickerComponentClass.CloseUpEvent).AsTask() : Task.CompletedTask);
        }
    }

    private async ValueTask FinishCalendar(bool restore = false)
    {
        if (!CalendarOpen)
            return;
        if (restore)
            (current, savedCurrent) = beforeCalendar;
        CloseCalendar();
        InvalidateVisual();
        await RaiseInputEvent(DTPickerComponentClass.CloseUpEvent);
    }

    internal async ValueTask CalendarKey(Key key, KeyModifiers modifiers)
    {
        if (!CalendarOpen || !AcceptsPickerInput || modifiers != KeyModifiers.None)
            return;
        if (key is Key.Enter or Key.Escape)
        {
            await FinishCalendar(restore: key == Key.Escape);
            return;
        }

        var first = new DateTime(current.Year, current.Month, 1);
        var target = key switch
        {
            Key.Left => MonthCalendarGrid.AddDays(current, -1),
            Key.Right => MonthCalendarGrid.AddDays(current, 1),
            Key.Up => MonthCalendarGrid.AddDays(current, -7),
            Key.Down => MonthCalendarGrid.AddDays(current, 7),
            Key.PageUp => CalendarMonth(-1),
            Key.PageDown => CalendarMonth(1),
            Key.Home => first + current.TimeOfDay,
            Key.End => first.AddDays(DateTime.DaysInMonth(current.Year, current.Month) - 1) + current.TimeOfDay,
            _ => null,
        };
        if (target is { } date)
            await ChangeCalendarDate(date);
    }

    private DateTime? CalendarMonth(int direction)
    {
        var month = (current.Year - 1) * 12 + current.Month - 1 + direction;
        if (month < 0 || month >= LastYear * 12)
            return null;
        // A month without that day takes its last one, as Up and Down do in the month's field (measured there, reasoned here).
        return current.AddMonths(direction);
    }

    private async ValueTask CalendarPressed(Point point, MonthCalendarGrid grid)
    {
        if (!CalendarOpen || !AcceptsPickerInput)
            return;
        if (point.Y < grid.RowHeight)
        {
            var target = point.X < grid.RowHeight ? CalendarMonth(-1)
                : point.X >= grid.Width - grid.RowHeight ? CalendarMonth(1) : null;
            if (target is { } month)
                await ChangeCalendarDate(month);
            return;
        }

        var row = (int)(point.Y / grid.RowHeight);
        var column = (int)(point.X / grid.ColumnWidth);
        var day = row == 8 ? DateTime.Today : grid.DateAt(row, column);
        if (day is not { } date)
            return;
        var generation = inputGeneration;
        if (date.Date != current.Date)
            await ChangeCalendarDate(date.Date + current.TimeOfDay);
        if (CanContinue(generation))
            await FinishCalendar();
    }

    private ValueTask ChangeCalendarDate(DateTime date)
    {
        calendarFace?.InvalidateVisual();
        return SetFromInput(date, clamp: true);
    }

    private sealed class CalendarFace(VBDTPicker picker) : Control
    {
        private const double FaceWidth = 176, FaceHeight = 153;
        private static readonly IBrush TodayMark = Brushes.Red;

        protected override Size MeasureOverride(Size availableSize) => new(FaceWidth, FaceHeight);

        private MonthCalendarGrid Grid() => new(new DateTime(picker.current.Year, picker.current.Month, 1),
            VbLocale.Current.DateTimeFormat.FirstDayOfWeek, Bounds.Width, Bounds.Height / 9, WeekNumbers: false);

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            var at = e.GetCurrentPoint(this);
            if (!at.Properties.IsLeftButtonPressed || !new Rect(Bounds.Size).ContainsExclusive(at.Position))
                return;
            e.Handled = true;
            var grid = Grid();
            picker.keys.Dispatch(_ => picker.CalendarPressed(at.Position, grid).AsTask());
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            e.Handled = true;
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            if (Bounds.Width <= 0 || Bounds.Height <= 0 || !picker.CalendarOpen)
                return;

            var culture = VbLocale.Current;
            var grid = Grid();
            var title = Colour("calendartitlebackcolor");
            var titleText = Colour("calendartitleforecolor");
            var ink = Colour("calendarforecolor");
            var trailing = Colour("calendartrailingforecolor");
            var month = grid.Month;
            var font = picker.FieldFont;
            var line = grid.RowHeight;
            context.FillRectangle(Colour("calendarbackcolor"), new Rect(Bounds.Size));
            context.FillRectangle(title, new Rect(0, 0, Bounds.Width, line));
            DrawCalendarArrow(context, new Rect(0, 0, line, line), titleText, right: false);
            DrawCalendarArrow(context, new Rect(Bounds.Width - line, 0, line, line), titleText, right: true);
            Text(month.ToString("Y", culture), new Rect(line, 0, Bounds.Width - 2 * line, line), titleText, bold: true);
            for (var column = 0; column < 7; column++)
                Text(culture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)(((int)grid.FirstDay + column) % 7)),
                    grid.Cell(1, column), ink);
            context.DrawLine(new Pen(ink), new Point(0, 2 * line), new Point(Bounds.Width, 2 * line));
            for (var row = 2; row < 8; row++)
                for (var column = 0; column < 7; column++)
                {
                    if (grid.DateAt(row, column) is not { } date)
                        continue;
                    var cell = grid.Cell(row, column);
                    var chosen = date == picker.current.Date;
                    if (chosen)
                        context.DrawEllipse(title, null, cell.Deflate(1));
                    Text(date.Day.ToString(culture), cell, chosen ? titleText : date.Month == month.Month ? ink : trailing);
                }

            var mark = grid.Cell(8, 0);
            context.DrawEllipse(null, new Pen(TodayMark), new Rect(mark.Center.X - 5, mark.Center.Y - 4, 10, 8));
            Text($"Today: {DateTime.Today.ToString("d", culture)}", new Rect(mark.Right, mark.Y, Bounds.Width - mark.Right, line),
                ink, bold: true, centered: false);

            IBrush Colour(string name)
            {
                var colour = VBColor.FromOle(picker.calendarColours[name]);
                return colour.Type == VBColor.ColorType.SystemColor && !Enum.IsDefined(colour.SystemColor)
                    ? Brushes.Transparent : colour.ToBrush();
            }
            void Text(string text, Rect cell, IBrush brush, bool bold = false, bool centered = true)
            {
                var formatted = new FormattedText(text, culture, FlowDirection.LeftToRight,
                    new Typeface(font.ToFontFamily(), font.ToFontStyle(), bold ? FontWeight.Bold : font.ToFontWeight()),
                    font.ToFontSize(), brush);
                context.DrawText(formatted, new Point(centered ? cell.Center.X - formatted.Width / 2 : cell.X,
                    cell.Center.Y - formatted.Height / 2));
            }
        }

        private static void DrawCalendarArrow(DrawingContext context, Rect bounds, IBrush ink, bool right)
        {
            var center = bounds.Center;
            var direction = right ? 1 : -1;
            var triangle = new StreamGeometry();
            using (var path = triangle.Open())
            {
                path.BeginFigure(center + new Vector(direction * 3, 0), true);
                path.LineTo(center + new Vector(-direction * 2, -3));
                path.LineTo(center + new Vector(-direction * 2, 3));
                path.EndFigure(true);
            }
            context.DrawGeometry(ink, null, triangle);
        }
    }
}
