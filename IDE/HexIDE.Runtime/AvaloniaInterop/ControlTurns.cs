using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Utils;

namespace HexIDE.Runtime.AvaloniaInterop;

/// <summary>
/// What a key or the mouse does to a control, in its turn among the program's events. A control that raises an event and goes on at once does its work before the
/// program's handler has looked, since a handler can give way at its first statement, stand at a MsgBox, or wait behind another (#9106, #9108).
/// </summary>
internal static class ControlTurns
{
    /// <summary>
    /// Runs <paramref name="work"/> once every handler that is running or waiting is through, the ones the control has just raised among them, and before
    /// whatever comes after it. It isn't run any more if the form has gone by then.
    /// </summary>
    internal static void Raise(Control control, Func<ValueTask> work)
    {
        if (control.FindLogicalAncestorOfType<IFormView>() is { } form)
            form.Context.ExecuteControlInput($"{VBProps.GetName(control)}_Input", () => work().AsTask());
        else
            work().AsTask().ListenErrors();
    }

    /// <summary>
    /// Makes a change that the control has just raised an event for, once the program's handlers of it are through: till then the program finds the control as it was
    /// (measured, #9131). At once where nothing handles the event.
    /// </summary>
    internal static void OnceHandled(Control control, string eventName, Action change)
    {
        if (control.FindLogicalAncestorOfType<IFormView>() is { Context.TakesControlInput: true }
            && ControlEvents.Handlers(control, control.FindLogicalAncestorOfType<IModuleExecutionRoot>(), eventName).Exists(handler => handler.Root.Handles(handler.Name)))
            Raise(control, () =>
            {
                change();
                return HandlersDone(control);
            });
        else
            change();
    }

    /// <summary>Inside such work: waits for the handlers that it has raised so far.</summary>
    internal static ValueTask HandlersDone(Control control) =>
        control.FindLogicalAncestorOfType<IModuleExecutionRoot>()?.Events?.WaitForRaised() ?? ValueTask.CompletedTask;

    /// <summary>A mouse button held on a control, from its press until the button goes up or the control loses the pointer.</summary>
    internal sealed class Hold(Control control)
    {
        /// <summary>The control lost the pointer and hears of no release: its press, if it still waits, mustn't go on as held.</summary>
        internal bool Lost;

        /// <summary>A box or a modal form has opened. A control whose press waits for the MouseDown that opened it takes its one step after it and no more. On a Mac it hears
        /// neither of a release nor of a lost pointer.</summary>
        internal bool Ended = FocusMoves.IsInputTaken(control);
    }
}
