using Antlr4.Runtime;
using Avalonia.Controls;

namespace HexIDE.Runtime.Interpreter;

internal static class LibraryControlDefaults
{
    private readonly record struct Member(string? Name, bool Exists = true);

    // Measured in #790 on vb6.exe SP6, native and p-code, for eleven Let targets and five value uses.
    private static Member? MemberOf(Control control) => control switch
    {
        VBProgressBar or VBSlider or VBUpDown or VBFlatScrollBar or VBMonthView or VBDTPicker => new("Value"),
        VBMSFlexGrid or VBMaskEdBox => new("Text"),
        VBRichTextBox => new("TextRTF"),
        VBSSTab => new(null),
        // An ImageList as a value is 438 in #8176's rows, `x.ImageList = (ImageList1)`.
        VBStatusBar or VBToolbar or VBTabStrip or VBListView or VBTreeView or VBImageList => new(null, Exists: false),
        _ => null,
    };

    internal static bool TryRead(Vb6Value reference, ParserRuleContext? context, bool required, out Vb6Value value)
    {
        value = default;
        if (reference.Value is not Control control || MemberOf(control) is not { } member)
            return false;
        if (!member.Exists)
        {
            if (required)
                throw new VBRunTimeException(context, VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
            return false;
        }
        if (member.Name is not { } name)
        {
            value = new Vb6Value((short)0);
            return true;
        }
        var read = ControlMembers.Read(new Vb6Value(control), name, null);
        value = read.IsCompleted ? read.GetAwaiter().GetResult() : throw new InvalidOperationException($"{name} wasn't read at once.");
        return true;
    }

    internal static bool TryWrite(Vb6Value target, Vb6Value value, ParserRuleContext context)
    {
        if (target.Value is not Control control || MemberOf(control) is not { } member)
            return false;
        VBProps.RefuseIfRemoved(control);
        if (!member.Exists)
            throw new VBRunTimeException(context, VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        // A default Let reports 94 even where the corresponding named put reports 13. DTPicker handles Null in Value.
        if (value.IsNull && control is not VBDTPicker)
            throw new VBRunTimeException(context, VBStandardError.InvalidUseOfNull);
        if (member.Name is not { } name)
        {
            // SSTab checks the number and leaves Tab alone.
            _ = InBoxValues.Double(value);
            return true;
        }
        // "7" raises 380 on the DTPicker's default (#790). CDate would accept it as a serial.
        if (control is VBDTPicker && value.Type == Vb6Value.ValueType.String)
        {
            var text = (string)value.WithoutOddBytes("DTPicker default assignment").Value!;
            if (!VB6BuiltIns.TryReadDate(text, out var date))
                throw new VBRunTimeException(context, VBStandardError.InvalidPropertyValue);
            value = new Vb6Value(VbDate.FromDateTime(VB6BuiltIns.OnZeroDateIfTimeOnly(date)));
        }
        return ControlMembers.TryWrite(new Vb6Value(control), name, null, value);
    }
}
