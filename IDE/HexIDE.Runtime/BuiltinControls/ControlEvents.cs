using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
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
    /// <summary>A <c>WithEvents</c> variable holding the control. A listening form supplies its own root.</summary>
    private sealed record Sink(VbObject Listener, IModuleExecutionRoot? Root, string VarName);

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
            list.RemoveAll(sink => ReferenceEquals(sink.Listener, listener)
                && string.Equals(sink.VarName, varName, StringComparison.OrdinalIgnoreCase));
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
            var context = own switch
            {
                VBWindowContext window => window,
                IFormView form => form.Context,
                VBUserControl host => host.Context,
                _ => null,
            };
            foreach (var sink in list)
            {
                if (sink.Listener.Terminated)
                    continue;
                var root = sink.Root;
                if (root is null && context is not null)
                    root = new ControlEventListenerRoot(context, sink.Listener);
                if (root is not null)
                    handlers.Add(new Handler(root, $"{sink.VarName}_{eventName}", false));
            }
        }
        return handlers;
    }
}
