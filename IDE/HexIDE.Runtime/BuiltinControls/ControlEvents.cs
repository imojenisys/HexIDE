using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// Which handlers a control's event reaches (#1556): its own, by its name, and every <c>WithEvents</c> variable holding it.
/// Measured with vb6.exe, native and p-code alike (the oracle's "Controls.Add and Controls.Remove"):
/// <list type="bullet">
/// <item>The control's own handler runs first, then each variable holding it, the one set last first: <c>Command1_Click</c>,
/// then <c>b_Click</c>; with <c>b</c> and then <c>b2</c> set to one control, <c>b2_Click</c> and then <c>b_Click</c>.</item>
/// <item>A control added with <c>Controls.Add</c> has no handler of its own, whatever its name: a form's <c>a0_Click</c>
/// doesn't run for a control added as <c>a0</c>. Only a variable holding it hears it.</item>
/// <item>A control array element can't be held (459, at the Set).</item>
/// </list>
/// </summary>
internal static class ControlEvents
{
    /// <summary>A <c>WithEvents</c> variable holding the control: the instance it belongs to, and its root if it is a form.</summary>
    private sealed record Sink(VbObject Listener, IModuleExecutionRoot? Root, string VarName)
    {
        internal bool Connected { get; set; } = true;
    }

    private static readonly ConditionalWeakTable<Control, List<Sink>> sinks = new();
    private static readonly ConditionalWeakTable<Control, IModuleExecutionRoot> declaringRoots = new();

    // A saved child belongs to the declaring form even before its host joins the logical tree (Form_Load),
    // or when the host is a UserControl with its own code module (#7504).
    internal static void RegisterDeclaringRoot(Control control, IModuleExecutionRoot root) =>
        declaringRoots.AddOrUpdate(control, root);

    internal static void UnregisterDeclaringRoot(Control control) => declaringRoots.Remove(control);

    internal static IModuleExecutionRoot? DeclaringRoot(Control control) =>
        declaringRoots.TryGetValue(control, out var root) ? root : null;

    /// <summary>One handler an event reaches: the root that runs it, its name, and whether it is the control's own.</summary>
    internal readonly record struct Handler(IModuleExecutionRoot Root, string Name, bool Own);

    /// <summary><c>Set b = control</c>, where <c>b</c> is a <c>WithEvents</c> variable of <paramref name="listener"/>.</summary>
    internal static void Advise(Control control, VbObject listener, IModuleExecutionRoot? root, string varName) =>
        sinks.GetOrCreateValue(control).Insert(0, new Sink(listener, root, varName));

    /// <summary>The variable lets go of the control: it is set to something else, or to Nothing.</summary>
    internal static void Unadvise(Control control, VbObject listener, string varName)
    {
        if (sinks.TryGetValue(control, out var list))
            list.RemoveAll(sink =>
            {
                if (!ReferenceEquals(sink.Listener, listener) || !string.Equals(sink.VarName, varName, StringComparison.OrdinalIgnoreCase))
                    return false;
                sink.Connected = false;
                return true;
            });
    }

    /// <summary>
    /// A form has loaded again, with new controls in the place of the old ones, and their listeners stay (measured, #8338). Both share one list, as the variables still hold
    /// the old ones and let go of those.
    /// </summary>
    internal static void GoOnHearing(FormControls before, FormControls after)
    {
        foreach (var old in before.All)
            if (sinks.TryGetValue(old, out var list) && list.Count != 0 && VBProps.GetName(old) is { } name
                && after.All.FirstOrDefault(control => control.GetType() == old.GetType() && VBProps.GetIndex(control) is null
                    && name.Equals(VBProps.GetName(control), StringComparison.OrdinalIgnoreCase)) is { } now)
                sinks.AddOrUpdate(now, list);
    }

    /// <summary>
    /// Every handler an event of <paramref name="control"/> reaches, in the order they run. <paramref name="own"/> is the
    /// root of the form the control is on, or null where it is on none.
    /// </summary>
    internal static List<Handler> Handlers(Control control, IModuleExecutionRoot? own, string eventName)
    {
        var handlers = new List<Handler>();
        own = DeclaringRoot(control) ?? own;
        if (own is not null && !VBProps.GetAddedAtRunTime(control) && VBProps.GetName(control) is { } name)
            handlers.Add(new Handler(own, $"{name}_{eventName}", true));
        if (sinks.TryGetValue(control, out var list))
        {
            var context = ContextOf(own);
            foreach (var sink in list)
            {
                if (!sink.Listener.CanHear)
                    continue;
                var root = context is null ? sink.Root
                    : new ControlEventListenerRoot(context, sink.Listener, () => sink.Connected);
                if (root is not null)
                    handlers.Add(new Handler(root, $"{sink.VarName}_{eventName}", false));
            }
        }
        return handlers;
    }

    internal static VBWindowContext? ContextOf(IModuleExecutionRoot? root) => root switch
    {
        VBWindowContext context => context,
        IFormView form => form.Context,
        VBUserControl host => host.Context,
        ControlEventListenerRoot listener => listener.Context,
        _ => null,
    };

    internal static void Raise(Control control, string eventName, Func<IList<Vb6Value>>? arguments = null,
        EventCoalescing coalescing = EventCoalescing.None, Func<bool>? when = null, int writableFrom = int.MaxValue,
        Action<IList<Vb6Value>>? completed = null)
    {
        var root = DeclaringRoot(control) ?? control.FindLogicalAncestorOfType<IModuleExecutionRoot>();
        var clickButton = eventName == ComponentBaseClass.ClickEvent.Name ? control as VBCommandButton : null;
        Raise(root, Handlers(control, root, eventName), VBProps.GetIndex(control), arguments, coalescing, when, writableFrom,
            completed, control, itsName: NameOf(control, eventName), clickButton: clickButton);
    }

    /// <summary>The same for a control that isn't in the tree below its form, such as a menu, with the form that has it.</summary>
    internal static void Raise(IModuleExecutionRoot root, Control control, string eventName, Func<bool>? when = null) =>
        Raise(root, Handlers(control, root, eventName), VBProps.GetIndex(control), arguments: null, when: when, scope: control, itsName: NameOf(control, eventName));

    /// <summary>What the pump calls the event: by the control, whoever hears it first.</summary>
    internal static string? NameOf(Control control, string eventName) => VBProps.GetName(control) is { } name ? $"{name}_{eventName}" : null;

    internal static void Raise(IModuleExecutionRoot? root, IReadOnlyList<Handler> handlers, int? index,
        Func<IList<Vb6Value>>? arguments, EventCoalescing coalescing = EventCoalescing.None, Func<bool>? when = null,
        int writableFrom = int.MaxValue, Action<IList<Vb6Value>>? completed = null, object? scope = null,
        bool keyboard = false, Action<Vb6Value, Vb6Value>? changed = null, string? itsName = null, VBCommandButton? clickButton = null)
    {
        var active = handlers.Where(h => h.Root.Handles(h.Name)).ToList();
        if (active.Count == 0)
        {
            if (completed is not null && arguments is not null)
                completed(arguments());
            else
                when?.Invoke();
            return;
        }
        var context = ContextOf(root) ?? ContextOf(active[0].Root);
        if (context is not null)
        {
            // A tick belongs to this Timer for the whole dispatch, even while one of its listeners is in DoEvents. A Paint counts as the control's own too.
            context.RaiseControlEvent(itsName ?? active[0].Name, async () =>
            {
                var values = arguments?.Invoke() ?? [];
                if (clickButton is not null)
                    await clickButton.RunClick(() => Invoke(active, index, values, writableFrom, changed));
                else
                    await Invoke(active, index, values, writableFrom, changed);
                completed?.Invoke(values);
            }, coalescing, when, scope, keyboard);
            return;
        }
        // An execution root supplied by a host may have no VB window context.
        foreach (var handler in active)
        {
            var offset = handler.Own && index is not null ? 1 : 0;
            if (completed is not null && arguments is not null)
            {
                var values = arguments();
                var args = WithIndex(values);
                if (keyboard)
                    handler.Root.ExecuteKeyboardEvent(handler.Name, args, offset, result =>
                    {
                        var after = new Vb6Value(result);
                        changed?.Invoke(values[0], after);
                        values[0] = after;
                        completed(values);
                    });
                else
                    handler.Root.ExecuteEventByRef(handler.Name, args, offset + writableFrom, result =>
                    {
                        values[writableFrom] = result;
                        completed(values);
                    });
            }
            else if (coalescing == EventCoalescing.Timer)
                handler.Root.ExecuteTimer(handler.Name, WithIndex(arguments?.Invoke() ?? []), when);
            else if (arguments is null)
                handler.Root.ExecuteSubIf(handler.Name, offset == 0 ? null : [new Vb6Value(index!.Value)], when ?? (() => true));
            else
                handler.Root.ExecuteEvent(handler.Name, () => WithIndex(arguments()), coalescing, when);

            Vb6Value[] WithIndex(IList<Vb6Value> values) => offset == 0 ? [.. values] : [new Vb6Value(index!.Value), .. values];
        }
    }

    /// <summary>Run the handlers inside the dispatch that owns this event (#8405).</summary>
    internal static Task Invoke(IReadOnlyList<Handler> handlers, int? index, IList<Vb6Value> values,
        int writableFrom = int.MaxValue, Action<Vb6Value, Vb6Value>? changed = null) =>
        Invoke(handlers, index, values, writableFrom, changed, tracked: null);

    internal static async Task Invoke(IReadOnlyList<Handler> handlers, int? index, IList<Vb6Value> values,
        int writableFrom, Action<Vb6Value, Vb6Value>? changed, EventArgument? tracked)
    {
        var writable = writableFrom < values.Count ? new EventArgument?[values.Count] : null;
        if (writable is not null)
            for (var i = writableFrom; i < values.Count; i++)
                writable[i] = i == tracked?.Index ? tracked : new EventArgument(values, i);
        foreach (var handler in handlers)
        {
            if (!handler.Root.Handles(handler.Name))
                continue;
            var args = new List<CallArg>(values.Count + 1);
            // A control-array element carries its Index; a shared handler is `Command1_Click(Index As Integer)`, so its own
            // handler is passed the Index as the leading arg. A standalone control, and a WithEvents variable, get no args.
            if (handler.Own && index is { } element)
                args.Add(new(new Vb6Value(element), null));
            for (var i = 0; i < values.Count; i++)
                args.Add(new(values[i], null, writable?[i]));
            var before = changed is null ? default : values[0];
            await handler.Root.ExecuteControlEventAsync(handler.Name, args);
            changed?.Invoke(before, values[0]);
            await (handler.Root.Events?.WaitForRaised() ?? ValueTask.CompletedTask);
        }
    }

    internal sealed record EventArgument(IList<Vb6Value> Arguments, int Index) : IByRefTarget
    {
        public Vb6Value.ValueType? DeclaredType => Arguments[Index].Type;
        public bool IsVariant => false;
        internal bool WasWritten { get; private set; }
        public Vb6Value Read() => Arguments[Index];
        public void Write(Vb6Value value)
        {
            Arguments[Index] = value;
            WasWritten = true;
        }
    }
}
