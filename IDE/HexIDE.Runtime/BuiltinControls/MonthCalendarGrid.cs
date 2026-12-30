using Avalonia;

namespace HexIDE.Runtime.BuiltinControls;

internal readonly record struct MonthCalendarGrid(DateTime Month, DayOfWeek FirstDay, double Width, double RowHeight, bool WeekNumbers)
{
    internal double ColumnWidth => Width / (WeekNumbers ? 8 : 7);
    private int FirstOffset => (7 + (int)Month.DayOfWeek - (int)FirstDay) % 7;

    internal Rect Cell(int row, int column) =>
        new(((WeekNumbers ? 1 : 0) + column) * ColumnWidth, row * RowHeight, ColumnWidth, RowHeight);

    internal DateTime? DateAt(int row, int column) => row is >= 2 and < 8 && column is >= 0 and < 7
        ? AddDays(Month, (row - 2) * 7 + column - FirstOffset)
        : null;

    internal static DateTime? AddDays(DateTime date, int days)
    {
        var ticks = date.Ticks + days * TimeSpan.TicksPerDay;
        return ticks >= 0 && ticks <= DateTime.MaxValue.Ticks ? date.AddDays(days) : null;
    }
}
