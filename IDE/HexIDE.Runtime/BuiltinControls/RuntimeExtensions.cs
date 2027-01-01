using System;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

internal static class RuntimeExtensions
{
    /// <summary>
    /// An event raised as <see cref="ExecuteSub"/> raises it, behind whatever was raised before it, with
    /// <paramref name="atItsTurn"/> asked when its turn comes: false runs nothing. Without a handler it is still asked.
    /// </summary>
    public static void ExecuteSubIf(this Control control, EventClass eventClass, Func<bool> atItsTurn)
    {
        ControlEvents.Raise(control, eventClass.Name, when: atItsTurn);
    }

    public static void ExecuteSub(this Control control, EventClass eventClass, long? dueAt = null)
    {
        // The LOGICAL tree, not the visual one: a window's content joins the visual tree only once the window is first
        // shown, and Form_Load now runs before that (#822). `Text1.Text = "x"` in Load raises Text1_Change in VB6, and
        // found no window through the visual tree (#1010 review). The content is a logical child as soon as it is set.
        // Asked once, at the first handler's turn: a one-shot Timer's own handler turns it off, and each class listening still gets that tick
        // (measured, #8328).
        if (ReferenceEquals(eventClass, TimerComponentClass.TimerEvent))
        {
            // A tick that waited isn't raised for a Timer that has been turned off since, or has gone, with its form or on its own:
            // another form's WithEvents variable can still hold it.
            var form = control.FindLogicalAncestorOfType<IFormView>()?.Context;
            var placed = ((ILogical)control).IsAttachedToLogicalTree;
            ControlEvents.Raise(control, eventClass.Name, coalescing: EventCoalescing.Timer,
                when: () => form is not { Unloaded: true } && ((ILogical)control).IsAttachedToLogicalTree == placed
                    && control is not VBTimer { TickDropped: true }, dueAt: dueAt);
        }
        else
            ControlEvents.Raise(control, eventClass.Name);
    }
}
