using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>A listener runs as its own instance, on the control's form's queue (#8338).</summary>
internal sealed class ControlEventListenerRoot(VBWindowContext context, VbObject listener, Func<bool> connected) : IModuleExecutionRoot
{
    internal VBWindowContext Context => context;
    public EventPump Events => context.Events;
    public bool Handles(string name) => connected() && context.Handles(name, listener);

    public void ExecuteSub(string name, IReadOnlyList<Vb6Value>? args = null) =>
        context.ExecuteSubIf(name, args, () => connected(), listener);

    public void ExecuteSubIf(string name, IReadOnlyList<Vb6Value>? args, Func<bool> when) =>
        context.ExecuteSubIf(name, args, () => connected() && when(), listener);

    public void ExecuteEvent(string name, Func<IReadOnlyList<Vb6Value>> args, EventCoalescing coalescing = EventCoalescing.None,
        Func<bool>? when = null) => context.ExecuteEvent(name, args, coalescing, () => connected() && (when?.Invoke() ?? true), listener);

    public void ExecuteTimer(string name, IReadOnlyList<Vb6Value>? args = null, Func<bool>? when = null) =>
        context.ExecuteTimer(name, args, () => connected() && (when?.Invoke() ?? true), listener);

    public void ExecuteEventByRef(string name, IReadOnlyList<Vb6Value> args, int byRefIndex, Action<Vb6Value> completed) =>
        context.ExecuteEventByRef(name, args, byRefIndex, completed, listener, connected);

    public void ExecuteKeyboardEvent(string name, IReadOnlyList<Vb6Value> args, int writable, Action<int> completed) =>
        context.ExecuteKeyboardEvent(name, args, writable, completed, listener, connected);

    public Task ExecuteEditEventAsync(string name, IList<Vb6Value> args) =>
        context.ExecuteEditEventAsync(name, args, listener, connected);

    public Task<int> CompareRowsAsync(string name, int row1, int row2, int cmp, int? index = null) =>
        Handles(name) ? context.CompareRowsAsync(name, row1, row2, cmp, index, listener) : Task.FromResult(cmp);

    public Task ExecuteControlEventAsync(string name, IReadOnlyList<CallArg> args) =>
        Handles(name) ? context.ExecuteControlEventAsync(name, args, listener) : Task.CompletedTask;

    public Task<bool> UnloadAsync(int mode) => context.UnloadAsync(mode);
}
