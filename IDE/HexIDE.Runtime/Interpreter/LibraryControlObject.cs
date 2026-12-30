using System.Runtime.CompilerServices;
using Avalonia.Controls;

namespace HexIDE.Runtime.Interpreter;

// #9192, VB6 SP6 native and p-code: the OCX object keeps its own identity and shares the placed control's state.
internal sealed class LibraryControlObject(Control control) : ICSharpProxy
{
    private static readonly ConditionalWeakTable<Control, LibraryControlObject> Objects = new();

    private static readonly HashSet<string> ExtenderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Name", "Tag", "Parent", "Object", "Index", "Left", "Top", "Width", "Height", "Visible", "TabIndex", "TabStop",
        "DragMode", "DragIcon", "WhatsThisHelpID", "ToolTipText", "Container", "HelpContextID", "CausesValidation",
        "DataBindings", "Align", "Negotiate", "DataSource", "DataField", "DataMember", "DataFormat",
        "Move", "ZOrder", "SetFocus", "Drag", "ShowWhatsThis",
    };

    internal Control Control { get; } = control;
    internal Vb6Value Reference => new Vb6Value(Control).ViewedAs("Object");

    internal static bool HasMember(Vb6Value receiver, string name) =>
        name.Equals("Object", StringComparison.OrdinalIgnoreCase)
        && receiver.Value is Control control && control is not (PendingControl or VBImageCombo)
        && ControlObjectType.Of(control) is not null;

    internal static Vb6Value Read(Control control)
    {
        VBProps.RefuseIfRemoved(control);
        return new Vb6Value(Objects.GetValue(control, static owner => new LibraryControlObject(owner))).ViewedAs("Object");
    }

    internal static Vb6Value MemberReceiver(Vb6Value receiver, string member)
    {
        if (receiver.Value is not LibraryControlObject obj)
            return receiver;
        VBProps.RefuseIfRemoved(obj.Control);
        if (ExtenderNames.Contains(member)
            && !(obj.Control is VBToolbar && member.Equals("HelpContextID", StringComparison.OrdinalIgnoreCase))
            && !(obj.Control is VBMSFlexGrid && member.Equals("DataSource", StringComparison.OrdinalIgnoreCase)))
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        return obj.Reference;
    }

    void ICSharpProxy.Call(string method, List<Vb6Value> args) =>
        throw new NotImplementedException($"{method} through .Object is not implemented (#9192)");
}
