using System;

namespace HexIDE.Runtime.Interpreter;

/// <summary>
/// What Print writes, for <c>Print #</c> (#1145) and <c>Debug.Print</c> (#1380), which vb6.exe formats the same way, line
/// for line (the oracle's "Sequential files"):
/// <list type="bullet">
/// <item>a number has a space before it where its sign would go and one after, and a date one after; a string, a Boolean
/// and Null, as "Null", have none, and Empty is nothing;</item>
/// <item>a semicolon joins two items, and a comma moves to the next 14-column zone;</item>
/// <item><c>Tab(n)</c> moves to column n, on the next line when the line is already past it, and a bare <c>Tab</c> is a
/// comma; <c>Spc(n)</c> writes n spaces;</item>
/// <item>the line ends with CR LF unless the statement ends in a semicolon or a comma.</item>
/// </list>
/// <para>On a file with a positive <c>Width #</c>, positions and line endings follow the rules measured in #9314.</para>
/// </summary>
internal static class VbPrint
{
    internal const int Zone = 14;

    /// <summary>Where printed text goes, and its column: the characters written since the last line break.</summary>
    internal interface ITarget
    {
        int Column { get; }
        int Width => 0;
        void Write(string text);
        void NextZone() => VbPrint.NextZone(this);
        void NextZone(bool afterItem) => NextZone();
        void Tab(int column) => VbPrint.Tab(this, column);
        void BareTab() => NextZone();
        void Spc(int count) => VbPrint.Spc(this, count);
        void EndLine() => VbPrint.EndLine(this);
        void EndLine(bool afterItem) => EndLine();
    }

    // What printing writes of an Error value. Anywhere else it isn't read as text, in a MsgBox neither (#2520, #7995).
    internal static string ErrorText(Vb6Value value) =>
        "Error " + ((ushort)value.Value!).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string ItemText(Vb6Value value) => value.Value switch
    {
        _ when value.Type == Vb6Value.ValueType.Error => ErrorText(value),
        _ when value.IsNull => "Null",
        null => "",
        string s => s,
        bool b => b ? "True" : "False",
        VbDate => VbDisplay.ToText(value) + " ",
        byte or short or int or long or float or double or decimal =>
            (Convert.ToDouble(value.Value, System.Globalization.CultureInfo.InvariantCulture) is var number && double.IsNegative(number) && number != 0 ? "" : " ")
            + VbDisplay.ToText(value) + " ",
        _ => VbDisplay.ToText(value),
    };

    public static void Item(ITarget target, Vb6Value value)
    {
        var text = ItemText(value);
        // Width wraps before the item, never inside it (vb6.exe, #2554).
        if (target.Width > 0 && target.Column > 0 && target.Column + text.Length > target.Width)
            EndLine(target);
        target.Write(text);
    }

    public static void NextZone(ITarget target, bool afterItem = false)
    {
        var column = target.Column;
        var width = target.Width;
        if (width > 0 && column > width && !afterItem)
        {
            EndLine(target);
            column = 0;
        }
        var next = (column / Zone + 1) * Zone;
        if (width > 0 && column != 0 && next + Zone > width)
            EndLine(target);
        else
            target.Write(new string(' ', next - column));
    }

    // Write # keeps its existing bare Tab positioning when the file has a width.
    internal static void NextWriteZone(ITarget target, int width)
    {
        var column = target.Column;
        var next = (column / Zone + 1) * Zone;
        target.Write(width > 0 && next > width ? "\r\n" : new string(' ', next - column));
    }

    /// <summary><c>Tab(column)</c>, counted from 1; one below 1 is 1, as <c>Tab(0)</c> measured.</summary>
    public static void Tab(ITarget target, int column)
    {
        column = Math.Max(1, column);
        if (target.Width is > 0 and var width)
            column = (column - 1) % width + 1;
        if (target.Column + 1 > column)
        {
            target.Write("\r\n");
            target.Write(new string(' ', column - 1));
        }
        else
            target.Write(new string(' ', column - 1 - target.Column));
    }

    /// <summary><c>Spc(count)</c>. A negative count is unmeasured, and writes nothing.</summary>
    public static void Spc(ITarget target, int count)
    {
        if (count >= 0 && target.Width is > 0 and var width)
        {
            count %= width;
            var remaining = width - target.Column;
            if (count > remaining)
            {
                EndLine(target);
                count -= remaining;
            }
        }
        target.Write(new string(' ', Math.Max(0, count)));
    }

    public static void EndLine(ITarget target) => target.Write("\r\n");

    public static void EndLine(ITarget target, bool afterItem)
    {
        if (!afterItem && target.Width is > 0 and var width && target.Column > width)
            EndLine(target);
        EndLine(target);
    }

    /// <summary>The column after <paramref name="text"/> is written at <paramref name="column"/>: it restarts at a line
    /// break inside the text (measured for <c>Print #</c>).</summary>
    public static int ColumnAfter(int column, string text)
    {
        var lineBreak = text.LastIndexOf('\n');
        return lineBreak < 0 ? column + text.Length : text.Length - lineBreak - 1;
    }
}
