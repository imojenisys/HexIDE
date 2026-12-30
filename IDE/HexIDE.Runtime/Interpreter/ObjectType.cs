using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Printing;

namespace HexIDE.Runtime.Interpreter;

/// <summary>
/// The object type a parameter or a Function's result is declared as, and which objects it takes (#8229). Measured on vb6.exe SP6, native
/// and p-code alike, for fifteen types and as many objects: each takes only its own, except that <c>Object</c> takes any, <c>Form</c>
/// any form, and <c>Control</c> any control and also App, Screen, Clipboard and Printer.
/// </summary>
/// <param name="Name">The type as Dim records it: one of the names below, a control's class, or a class or form of the project.</param>
/// <param name="Module">The project's own class or form, which comes before anything else of its name.</param>
internal readonly record struct ObjectType(string Name, ModuleInfo? Module = null)
{
    private const string Object = "Object", Form = "Form", Control = "Control", Collection = "Collection", Unknown = "IUnknown";
    private const string Font = "stdole.StdFont", Picture = "stdole.StdPicture", Err = "VBA.ErrObject";
    // One of a control library's classes, whose objects don't say which they are.
    private const string Library = "";

    internal static readonly ObjectType AnyObject = new(Object), AnyCollection = new(Collection), AnyForm = new(Form),
        AnyMdiForm = new("VB.MDIForm"), AnyUnknown = new(Unknown), StdFont = new(Font), LibraryClass = new(Library);

    internal bool IsTypedInBoxStore => Module is null && Name is Font or Picture or Err or Unknown;

    /// <summary>The type an in-box name stands for. One whose objects HexIDE can't tell apart takes any.</summary>
    internal static ObjectType InBox(string name) => name.ToUpperInvariant() switch
    {
        "COLLECTION" => AnyCollection,
        "STDFONT" or "FONT" or "IFONT" or "IFONTDISP" => StdFont,
        "STDPICTURE" or "PICTURE" or "IPICTURE" or "IPICTUREDISP" => new(Picture),
        "ERROBJECT" => new(Err),
        "MDIFORM" => AnyMdiForm,
        "IUNKNOWN" => AnyUnknown,
        _ => AnyObject,
    };

    /// <summary>Whether <paramref name="value"/>, an object or Nothing, can be held as this type.</summary>
    internal bool Takes(Vb6Value value) => Takes(value, requireLibraryClass: false);

    internal bool Takes(Vb6Value value, bool requireLibraryClass)
    {
        if (value.Value is null || Module is null && (Is(Object) || Is(Unknown)))
            return true;
        // #9129: the in-box MDIForm accepts an MDI form or Nothing.
        if (this == AnyMdiForm)
            return value.Value is VbObject { ClassDef.IsMdiForm: true };
        if ((value.Value as VbObject ?? PlacedUserControlMembers.Instance(value)) is { } instance)
            return Module is not null ? VbInterface.IsAssignableTo(instance, Module.Name)
                : instance.ClassDef.HostedControl ? Is(Control) : Is(Form) && instance.ClassDef.Kind == InterpreterModuleKind.Form;
        if (Module is not null)
            return false;
        switch (value.Value)
        {
            case Avalonia.Controls.Control control:
                return Is(Control) || TakesControl(control);
            case VbApp or VbScreen or VbClipboard or VbPrinter:
                return Is(Control);
            // A Collection, likewise, goes only into a Collection-typed slot of the class-typed ones (measured, #1471).
            case VbCollection:
                return Is(Collection);
            case ControlFont or VbPrinter.PrinterFont:
                return Is(Font);
            case PanelPicture or ImageListPictureObject:
                return Is(Picture);
            case VbErr:
                return Is(Err);
            case FormControls or VbForms or VbCollectionEnumerator:
                return false;
        }
        // A control library's object, a TreeView's Node say. Any other isn't known well enough to refuse for a library's class.
        // The measured control-library stores already require a matching runtime class (#2265).
        if (ControlObjectType.IsDeclared(Name))
            return ControlObjectType.Of(value.Value) is { } own ? Is(own) : !requireLibraryClass && !ControlObjectType.IsControlClass(Name);
        return Is(Library);
    }

    private bool TakesControl(Avalonia.Controls.Control control)
    {
        // #1563: inspect the object itself, even through Object/Variant, before replacing the old reference.
        // ControlTypeName also distinguishes the two scroll bars. UserControl TypeName remains unmeasured (#1631).
        var name = VB6BuiltIns.ControlTypeName(control);
        return ControlObjectType.Of(control) is { } own ? Is(own)
            : name.Equals(Name[(Name.LastIndexOf('.') + 1)..], StringComparison.OrdinalIgnoreCase);
    }

    private bool Is(string name) => Name.Equals(name, StringComparison.OrdinalIgnoreCase);
}
