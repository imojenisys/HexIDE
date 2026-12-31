using Avalonia;
using Avalonia.Controls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

internal static class ExternalDropMode
{
    internal enum TextMode
    {
        [Vb6Name("None")] None = 0,
        [Vb6Name("Manual")] Manual = 1,
        [Vb6Name("Automatic")] Automatic = 2,
    }

    internal static readonly PropertyClass<VBOLEDropMode> Manual = new("OLEDropMode",
        VBProperties.OLEDropModeProperty.Description, PropertyCategory.Behavior, VBOLEDropMode.None);
    internal static readonly PropertyClass<TextMode> Text = new("OLEDropMode",
        VBProperties.OLEDropModeProperty.Description, PropertyCategory.Behavior, TextMode.None);
    internal const string Name = "OLEDropMode";

    private static readonly AttachedProperty<int?> Mode = AvaloniaProperty.RegisterAttached<Control, Control, int?>("ExternalDropMode");
    internal static bool IsProperty(PropertyClass property) => property == Manual || property == Text;
    internal static bool IsName(string name) => name.Equals(Name, StringComparison.OrdinalIgnoreCase);
    internal static int Get(Control control) => control.GetValue(Mode) ?? (control is VBRichTextBox ? 2 : 0);

    internal static void Load(ComponentInstance instance, Control control)
    {
        if (instance.BaseClass.PropertiesByName.TryGetValue(Name, out var property) && IsProperty(property))
            control.SetValue(Mode, Saved(instance, property));
    }

    internal static int Saved(ComponentInstance instance, PropertyClass property) => property == Text
        ? (int)instance.GetPropertyOrDefault(Text) : (int)instance.GetPropertyOrDefault(Manual);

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
