using System.Threading.Tasks;
using Antlr4.Runtime;
using Avalonia.Controls;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Interpreter;

public partial class BasicInterpreter
{
    /// <summary>
    /// <c>Set o.Field = value</c>, and what <c>CallByName</c> does the same way: the reference goes into the variable, and a
    /// <c>WithEvents</c> one hears it from then on, whoever sets it (measured, #8018). One that is refused leaves the old
    /// reference and its connection as they were.
    /// </summary>
    internal async Task StoreField(VbObject owner, string name, Vb6Value old, Vb6Value value, ParserRuleContext? context = null)
    {
        var listens = owner.ClassDef.PrePass.WithEventsNames.Contains(name);
        if (listens)
            CheckListened(owner, name, value, context);
        var root = listens && value.Value is Control given ? ListeningRoot(owner, given, context) : null;
        AddRef(value);
        try
        {
            ExecutionContext.TryUpdateVariable(owner.InstanceEnv, name, value, context);
        }
        catch
        {
            await ReleaseRef(value);
            throw;
        }
        if (listens)
        {
            // Unadvise the OLD source's event connection BEFORE releasing it (VB6 unadvise-then-release): a
            // Class_Terminate triggered by the release must not still see the sink this Set is removing (else a
            // RaiseEvent during the old source's teardown would reach the just-detached listener). A Set that is refused, above,
            // leaves the old connection as it was (measured, #8018).
            // The old one is let go of before its reference is, so what its Terminate raises isn't heard.
            if (old.Value is VbObject oldSource)
                oldSource.RemoveSink(owner, name);
            else if (old.Value is Control oldControl)
                Unlisten(oldControl, owner, name);
            // Advise the new source (RaiseEvent on it now reaches this listener).
            if (value.Value is VbObject source)
                source.AddSink(new EventSink(Vb6Value.NewObject(owner), name));
            // A UserControl's variable hears what the control raises itself, and nothing the form adds to it, such as GotFocus: the form it's on first, and
            // then the listeners in the order they were set, the other way round than for a control's event (measured, #8338).
            else if (value.Value is VBUserControl { Context.FormInstance: { } hosted })
                hosted.AddSink(new EventSink(Vb6Value.NewObject(owner), name));
            else if (value.Value is Control control)
                ControlEvents.Advise(control, owner, root, name);
        }
        await ReleaseRef(old);
    }

    /// <summary>
    /// Raises what VB6 raises for an object that <paramref name="listener"/>'s <c>WithEvents</c> variable can't hold, before anything
    /// changes: 13 for what isn't of its declared type, one of VB's own objects or a Font included, and 459 for an MDI form given to
    /// one <c>As Form</c>, which a plain variable takes (measured, #8018).
    /// </summary>
    internal void CheckListened(VbObject listener, string name, Vb6Value value, ParserRuleContext? context)
    {
        if (value.Value is null || !listener.InstanceEnv.TryGetVariableLocation(name, out var slot))
            return;
        var declared = ExecutionContext.State.ReceiverReadViewOf(slot);
        if (listener.ClassDef.PrePass.FormWithEventsNames.Contains(name))
        {
            // As MDIForm has no view of its own.
            if (value.Value is not VbObject { ClassDef: { Kind: InterpreterModuleKind.Form } form } || declared is null && !form.IsMdiForm)
                throw new VBRunTimeException(context, VBStandardError.TypeMismatch);
            if (declared is not null && form.IsMdiForm)
                throw new VBRunTimeException(context, VBStandardError.ThisComponentDoesntSupportTheSetOfEvents);
        }
        else if (declared is not null)
        {
            if (ControlObjectType.IsControlClass(declared) ? value.Value is not Control : value.Value is not (VbObject or VBUserControl))
                throw new VBRunTimeException(context, VBStandardError.TypeMismatch);
            ModuleExecutionContext.CheckObjectStore(value, ExecutionContext.State.ObjectStoreTypeOf(slot), context);
        }
    }

    /// <summary>The variable hears nothing more of the control, nor of what a UserControl raises itself.</summary>
    private static void Unlisten(Control control, VbObject listener, string name)
    {
        if (control is VBUserControl { Context.FormInstance: { } hosted })
            hosted.RemoveSink(listener, name);
        else
            ControlEvents.Unadvise(control, listener, name);
    }

    // The form that hears the control. A control array's element can't be held (459, measured).
    // A class uses the control's context when the event is raised, once the control has an owner.
    internal static IModuleExecutionRoot? ListeningRoot(VbObject owner, Control control, ParserRuleContext? context)
    {
        if (control is VBTabStrip)
            throw TabStripMembers.Refused("WithEvents");
        if (VBProps.GetIndex(control) is not null)
            throw new VBRunTimeException(context, VBStandardError.ThisComponentDoesntSupportTheSetOfEvents);
        if (owner.ClassDef.HostedControl)
            throw new NotImplementedException("WithEvents holding a control in a UserControl is not implemented (#9325)");
        return FormRoot.Execution(owner.FormWindow);
    }
}
