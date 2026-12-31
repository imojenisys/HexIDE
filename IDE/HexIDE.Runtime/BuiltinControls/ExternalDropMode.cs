using Avalonia;
using Avalonia.Controls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

internal static class ExternalDropMode
{
    // The Properties window names the values as each library does: "0 - None" on VB's own controls, "0 - rtfOLEDropNone" on a RichTextBox.
    internal enum OwnMode
    {
        [Vb6Name("None")] None = 0,
        [Vb6Name("Manual")] Manual = 1,
    }

    internal enum TextMode
    {
        [Vb6Name("None")] None = 0,
        [Vb6Name("Manual")] Manual = 1,
        [Vb6Name("Automatic")] Automatic = 2,
    }

    internal enum RichTextMode
    {
        [Vb6Name("rtfOLEDropNone")] None = 0,
        [Vb6Name("rtfOLEDropManual")] Manual = 1,
        [Vb6Name("rtfOLEDropAutomatic")] Automatic = 2,
    }

    internal static readonly PropertyClass<OwnMode> Own = Property(OwnMode.None);
    internal static readonly PropertyClass<TextMode> Text = Property(TextMode.None);
    internal static readonly PropertyClass<RichTextMode> RichText = Property(RichTextMode.None);
    internal static readonly PropertyClass<VBOLEDropMode> CommonControls = Property(VBOLEDropMode.None);
    internal const string Name = "OLEDropMode";

    private static readonly AttachedProperty<int?> Mode = AvaloniaProperty.RegisterAttached<Control, Control, int?>("ExternalDropMode");
    private static PropertyClass<T> Property<T>(T none) => new(Name, VBProperties.OLEDropModeProperty.Description, PropertyCategory.Behavior, none);

    internal static bool IsProperty(PropertyClass property) => property == Own || property == Text || property == RichText || property == CommonControls;
    internal static bool IsName(string name) => name.Equals(Name, StringComparison.OrdinalIgnoreCase);
    internal static int Get(Control control) => control.GetValue(Mode) ?? (control is VBRichTextBox ? 2 : 0);

    internal static void Load(ComponentInstance instance, Control control)
    {
        if (instance.BaseClass.PropertiesByName.TryGetValue(Name, out var property) && IsProperty(property))
            control.SetValue(Mode, Saved(instance, property));
    }

    internal static int Saved(ComponentInstance instance, PropertyClass property) =>
        Convert.ToInt32(instance.GetBoxedPropertyOrDefault(property), System.Globalization.CultureInfo.InvariantCulture);

    internal static bool IsIntrinsic(Control control) =>
        control is VBTextBox or (VBListBox and not VBFileSystemListBox) or VBPictureBox or VBLabel or VBImage
            or VBCommandButton or VBFrame or (VBComboBox and not VBDriveListBox);

    internal static void Copy(Control source, Control target) => target.SetValue(Mode, Get(source));

    internal static Vb6Value Read(Control control) => IsIntrinsic(control) ? new(Get(control)) : new((long)Get(control));

    internal static void Set(Control control, Vb6Value value, bool lateBound = false)
    {
        var type = IsIntrinsic(control) ? Vb6Value.ValueType.Integer : Vb6Value.ValueType.Long;
        var assigned = lateBound ? VbNumeric.CoerceThroughObject(value, type, null) : VbNumeric.CoerceOnStore(value, type, null);
        var mode = Convert.ToInt64(assigned.Value, System.Globalization.CultureInfo.InvariantCulture);
        var maximum = control is VBTextBox or VBRichTextBox ? 2 : 1;
        if (mode < 0 || mode > maximum) throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
        control.SetValue(Mode, (int)mode);
    }
}
