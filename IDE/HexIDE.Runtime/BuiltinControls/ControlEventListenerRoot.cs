using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>A class's control handler runs as that instance, on the control's own form's queue (#8338).</summary>
internal sealed class ControlEventListenerRoot(VBWindowContext context, VbObject listener) : IModuleExecutionRoot
{
    internal VBWindowContext Context => context;
    internal VbObject Listener => listener;

    public EventPump Events => context.Events;
    public bool Handles(string name) => context.Handles(name, listener);
    public void ExecuteSub(string name, IReadOnlyList<Vb6Value>? args = null) => context.ExecuteSub(name, args, listener);
    public void ExecuteSubIf(string name, IReadOnlyList<Vb6Value>? args, Func<bool> when) =>
        context.ExecuteSubIf(name, args, when, listener);
    public void ExecuteEvent(string name, Func<IReadOnlyList<Vb6Value>> args, EventCoalescing coalescing = EventCoalescing.None,
        Func<bool>? when = null) => context.ExecuteEvent(name, args, coalescing, when, listener);
    public void ExecuteTimer(string name, IReadOnlyList<Vb6Value>? args = null, Func<bool>? when = null) =>
        context.ExecuteTimer(name, args, when, listener);
    public void ExecuteEventByRef(string name, IReadOnlyList<Vb6Value> args, int byRefIndex, Action<Vb6Value> completed) =>
        context.ExecuteEventByRef(name, args, byRefIndex, completed, listener);
    public void ExecuteKeyboardEvent(string name, IReadOnlyList<Vb6Value> args, int writable, Action<int> completed) =>
        context.ExecuteKeyboardEvent(name, args, writable, completed, listener);
    public Task ExecuteEditEventAsync(string name, IList<Vb6Value> args) => context.ExecuteEditEventAsync(name, args, listener);
    public Task<int> CompareRowsAsync(string name, int row1, int row2, int cmp) =>
        context.CompareRowsAsync(name, row1, row2, cmp, listener);
    public Task ExecuteControlEventAsync(string name, IReadOnlyList<CallArg> args) =>
        context.ExecuteControlEventAsync(name, args, listener);
    public Task<bool> UnloadAsync(int mode) => context.UnloadAsync(mode);
}
