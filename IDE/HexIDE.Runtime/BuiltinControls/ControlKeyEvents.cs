using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

// #2325: measured buttons, lists and empty forms share the TextBox's form-first delivery path.
internal static class ControlKeyEvents
{
    private static readonly HashSet<TextInputEventArgs> Forwarded = [];
    // A Space held on a button. It's pressed once KeyDown is through and has left it a Space.
    private sealed class SpaceKey
    {
        public bool Presses, Clicked;
    }
    private static readonly ConditionalWeakTable<Control, SpaceKey> Spaces = new();

    /// <summary>Space is pressed anew. A button hears of it next, if it's for one.</summary>
    internal static void ForgetSpaces() => Spaces.Clear();

    internal static void Attach<T>() where T : Control
    {
        LetterOfKey.Attach();
        InputElement.KeyDownEvent.AddClassHandler<T>((control, e) => RaiseKey(control, e, false), RoutingStrategies.Tunnel);
        InputElement.KeyUpEvent.AddClassHandler<T>((control, e) => RaiseKey(control, e, true), RoutingStrategies.Tunnel);
        InputElement.TextInputEvent.AddClassHandler<T>((control, e) => Text(control, e), RoutingStrategies.Tunnel);
    }

    private static bool Eligible(Control control, object? source) => control switch
    {
        VBComboBox => true,
        VBMSFlexGrid => ReferenceEquals(control, source),
        _ => AttachedEvents.OwnsThePointerEvent(control, source),
    };
    private static bool Button(Control control) => control is VBCommandButton or VBCheckBox or VBOptionButton;
    // They work on Space as a key, so no character follows it, and its KeyPress is raised with it.
    private static bool List(Control control) => control is VBListBox or VBComboBox { IsDropdownList: true };
    private static int Shift(KeyModifiers modifiers) =>
        (modifiers.HasFlag(KeyModifiers.Shift) ? 1 : 0)
        | (modifiers.HasFlag(KeyModifiers.Control) ? 2 : 0)
        | (modifiers.HasFlag(KeyModifiers.Alt) ? 4 : 0);

    private static int GridKeyCode(KeyEventArgs e)
    {
        if (e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift or KeyModifiers.Control or KeyModifiers.Alt))
            return TextBoxKeyEvents.KeyCode(e);
        // #7866 reasons from the measured TextBox keyboard sweep (#2325).
        return e.Key switch
        {
            Key.Tab when e.KeyModifiers == KeyModifiers.Control => 9,
            Key.Enter when e.KeyModifiers is KeyModifiers.Shift or KeyModifiers.Control => 13,
            Key.Escape when e.KeyModifiers == KeyModifiers.Shift => 27,
            _ => TextBoxKeyEvents.KeyCode(e),
        };
    }

    private static int? GridKeyAscii(KeyEventArgs e) => (e.Key, e.KeyModifiers) switch
    {
        // Avalonia on Windows filters out the Backspace character before TextInput (#7866).
        (Key.Back, KeyModifiers.None or KeyModifiers.Shift) => 8,
        (Key.Back, KeyModifiers.Control) => 127,
        (Key.Enter, KeyModifiers.None or KeyModifiers.Shift) => 13,
        (Key.Enter, KeyModifiers.Control) => 10,
        (Key.Escape, KeyModifiers.None or KeyModifiers.Shift) => 27,
        (>= Key.A and <= Key.Z, KeyModifiers.Control) => 1 + e.Key - Key.A,
        (Key.OemOpenBrackets, KeyModifiers.Control) => 27,
        (Key.OemCloseBrackets, KeyModifiers.Control) => 29,
        (Key.Oem7 or Key.Oem5, KeyModifiers.Control) => 28,
        _ => null,
    };

    private static void RaiseKey(Control control, KeyEventArgs e, bool up)
    {
        // A combo's popup is on its routed input path, though it is not a visual child.
        if (e.Handled || HeldKey.IsGoing(e) || !Eligible(control, e.Source))
            return;
        var grid = control as VBMSFlexGrid;
        if (grid is not null)
            grid.SynthesizedKeyAscii = null;
        var gridControlTab = grid is not null && e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.Control;
        // Buttons give arrows to focus navigation, but not with Shift (measured, #9058). A combo that receives their release still raises KeyUp.
        if (e.Key == Key.Tab && !gridControlTab
            || grid is not null && VBMSFlexGrid.IsNavigationKey(e.Key)
            || Button(control) && e.Key is Key.Left or Key.Up or Key.Right or Key.Down && e.KeyModifiers != KeyModifiers.Shift)
            return;
        var code = grid is null ? TextBoxKeyEvents.KeyCode(e) : GridKeyCode(e);
        if (code == 0)
        {
            if (!up && control is VBComboBox { IsEditable: true } && ControlCharacter.OfCommand(e) is { } asked)
                PressWithCtrl(control, e, asked);
            return;
        }
        // A Locked combo box doesn't hear these, which would choose an item, and a Locked Dropdown List only the KeyPress of an Enter. KeyUp comes of all
        // (measured, #9068).
        var unheardEnter = !up && e.Key == Key.Enter && control is VBComboBox { Locked: true, IsDropdownList: true };
        if (!up && control is VBComboBox { Locked: true } && e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown && !e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            e.Handled = true;
            return;
        }
        var movingBar = !up && e.KeyModifiers == KeyModifiers.None && control is VBScrollBar
            && e.Key is Key.Left or Key.Up or Key.Right or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End;
        if (movingBar)
            e.Handled = true; // Suppress Avalonia's move even if delivery completes after this routed event.
        var pressesButton = !up && Button(control) && e.Key == Key.Space;
        var pressed = pressesButton ? new SpaceKey() : null;
        if (pressed is not null)
            Spaces.AddOrUpdate(control, pressed);
        var released = up && Button(control) && e.Key == Key.Space && Spaces.TryGetValue(control, out var space) ? space : null;
        if (released is not null)
            e.Handled = true;
        void Answered(int result)
        {
            // The Click comes after KeyUp, which still reads the Value from before it, and even where KeyUp has hidden, disabled or left the button (measured, #9108).
            if (released is not null)
                TextBoxKeyEvents.AfterItsEvents(control, () => LetGo((Button)control, released, e));
            if (movingBar && result != 0)
                ((VBScrollBar)control).MoveFromKey(e.Key);
            // A Space that isn't one any more doesn't press the button, though its KeyPress still comes (measured, #9058). Nor does one that finds it disabled
            // (measured, #9108).
            if (pressed is null)
                return;
            if (result != code || !control.IsEffectivelyEnabled)
            {
                e.Handled = true;
                return;
            }
            pressed.Presses = true;
            // Its press takes the focus back from where KeyDown has moved it (measured, #9108).
            if (HasLeft(control))
            {
                // Its events come behind those of that move, which wait for this handler (measured, #9108).
                using var posting = FocusMoves.ViewOf(control)?.Context.Events.Posting();
                control.Focus();
            }
        }
        if (!up)
            LetterOfKey.IsPressed(control, e);
        if (!up && !unheardEnter && control is VBListBox or VBComboBox)
            TextBoxKeyEvents.DeliverKeyDown(control, e, code, Shift(e.KeyModifiers));
        else if (!unheardEnter)
            TextBoxKeyEvents.Deliver(control, up ? ComponentBaseClass.KeyUpEvent : ComponentBaseClass.KeyDownEvent, code, Shift(e.KeyModifiers), Answered);
        if (grid is not null)
        {
            if (!up && GridKeyAscii(e) is { } ascii)
            {
                grid.SynthesizedKeyAscii = ascii;
                TextBoxKeyEvents.Deliver(grid, ComponentBaseClass.KeyPressEvent, ascii, null, _ => { });
            }
            if (!up && (gridControlTab || e.Key is Key.Enter or Key.Escape && e.KeyModifiers == KeyModifiers.None))
                e.Handled = true;
            return;
        }
        if (!up && e.Key is Key.Enter or Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            // The Click of an item that Enter chooses comes before the KeyPress (measured, #8908).
            // Both come after its KeyDown's handler.
            if (control is VBComboBox { IsDropDownOpen: true } openCombo)
                TextBoxKeyEvents.AfterItsEvents(control, () => openCombo.CloseList(e.Key));
            TextBoxKeyEvents.Deliver(control, ComponentBaseClass.KeyPressEvent, code, null, ascii =>
            {
                if (ascii == 27)
                    ((control as VBListBox)?.Letters ?? (control as VBComboBox)?.Letters)?.Forget();
            });
            e.Handled = true;
        }
        if (!up && e.Key == Key.Back)
            RaiseBackspace(control, e);
        if (!up && CharacterWithCtrl(e) is { } character)
            PressWithCtrl(control, e, character);
        if (!up && List(control) && e.Key == Key.Space && !e.KeyModifiers.HasFlag(KeyModifiers.Alt))
            TextBoxKeyEvents.Deliver(control, ComponentBaseClass.KeyPressEvent, 32, null, ascii =>
            {
                if (TextBoxKeyEvents.ReplacementText(ascii) is { } text)
                    TypeInto(control, e, text);
            });
        // Space presses a button whatever KeyAscii is made (measured, #8372).
        if (!up && Button(control) && e.Key == Key.Space)
            TextBoxKeyEvents.Deliver(control, ComponentBaseClass.KeyPressEvent, 32, null, _ =>
            {
                // A held button that KeyPress hides, disables or leaves has its Click at once, and hears of no KeyUp (measured, #9108).
                if (control is VBCheckBox or VBCommandButton && HasLeft(control) && pressed is { Presses: true, Clicked: false })
                {
                    pressed.Clicked = true;
                    e.Handled = true;
                    ClickHeld((Button)control, e);
                }
            });
    }

    // Ctrl with a letter, a bracket or a backslash raises KeyPress in every control and on a form (measured, #9060, #8372).
    private static int? CharacterWithCtrl(KeyEventArgs e) => ControlCharacter.OfLetter(e) ?? (e.KeyModifiers != KeyModifiers.Control ? null : e.Key switch
    {
        Key.OemOpenBrackets => 27,
        Key.OemPipe or Key.OemQuotes => 28,
        Key.OemCloseBrackets => 29,
        _ => null,
    });

    /// <summary>
    /// Lets a letter with Ctrl go on after its KeyDown to the control it was pressed in: its KeyPress, and what the control does then. Where a menu's item has it as
    /// its shortcut and can't be chosen (measured, #9160). False for a control that does nothing with it.
    /// </summary>
    internal static bool GoOnWithCtrl(KeyEventArgs e)
    {
        if (ControlCharacter.OfLetter(e) is not { } character)
            return false;
        switch ((e.Source as ILogical)?.GetSelfAndLogicalAncestors().FirstOrDefault(at => at is VBTextBox or VBRichTextBox or VBComboBox or VBListBox || at is Control button && Button(button)))
        {
            case VBTextBox box:
                HeldKey.Go(box, e, e.Key);
                return true;
            case VBRichTextBox box:
                box.GoOn(e);
                return true;
            case Control control:
                PressWithCtrl(control, e, character);
                return true;
            default:
                return false;
        }
    }

    private static void PressWithCtrl(Control control, KeyEventArgs e, int character)
    {
        // A combo box's text waits with its own work on the key for what KeyPress says.
        var edits = control is VBComboBox { IsEditable: true };
        e.Handled |= edits && character is 1 or 3 or 8 or 22 or 24 or 25 or 26;
        TextBoxKeyEvents.Deliver(control, ComponentBaseClass.KeyPressEvent, character, null, ascii =>
        {
            // Avalonia's redo, which VB6 hasn't got on Ctrl+Y, and which is a second Ctrl+Z there.
            if (edits && ascii == character && e.Key is Key.Y or Key.Z)
                HeldKey.Go(control, e, e.Key);
            // A list looks for the letter, as without Ctrl. Backspace, which Ctrl+H is, looks for what's typed once more (measured, #8372).
            else if (List(control) && ascii is > 0 and <= 26)
                TypeInto(control, e, ascii == 8 ? "\b" : ((char)('@' + ascii)).ToString());
            else if (TextBoxKeyEvents.ReplacementText(ascii) is { } text)
                TypeInto(control, e, text);
        });
    }

    // Every control raises a KeyPress for Backspace (measured, #9045), and a combo box takes the letter away after it, unless the handler says otherwise.
    private static void RaiseBackspace(Control control, KeyEventArgs e)
    {
        var combo = control as VBComboBox;
        var edits = combo?.IsEditable == true;
        e.Handled |= edits;
        // With Alt it's Undo, and with the others it does nothing. There's no KeyPress for either (measured, #9058). A Mac's Option takes a word, as Ctrl does.
        var word = e.KeyModifiers == KeyModifiers.Control || e.KeyModifiers == CaretPlace.Words;
        if (!word && e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            if (edits && e.KeyModifiers == KeyModifiers.Alt)
                TextBoxKeyEvents.AfterItsEvents(control, combo!.UndoTyping);
            return;
        }
        var keyAscii = word ? 127 : 8;
        TextBoxKeyEvents.Deliver(control, ComponentBaseClass.KeyPressEvent, keyAscii, null, ascii =>
        {
            // The search of a drive, a directory or a file list is Avalonia's, and hasn't a way back.
            if (ascii == 8 && List(control) && control is not (VBFileSystemListBox or VBDriveListBox))
                TypeInto(control, e, "\b");
            if (!edits || ascii == 0)
                return;
            if (ascii == keyAscii || ascii == 8)
                HeldKey.Go(control, e, Key.Back);
            else if (TextBoxKeyEvents.ReplacementText(ascii) is { } text)
                TypeInto(control, e, text);
        });
    }

    // Types text into the part of the control that the key went to. A combo box's text does its work on a character below 32 (measured, #8372).
    private static void TypeInto(Control control, RoutedEventArgs e, string text)
    {
        if (text is [< ' ' and var character] && control is VBComboBox { IsEditable: true })
        {
            if (ControlCharacter.KeyFor(character) is { } key)
                HeldKey.Go(control, e as KeyEventArgs ?? new KeyEventArgs { Source = e.Source }, key);
            return;
        }
        var forwarded = new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text };
        Forwarded.Add(forwarded);
        try
        {
            // The row it was pressed in is gone where the handler has filled the list anew.
            (e.Source is InputElement part && part.IsAttachedToVisualTree() ? part : control).RaiseEvent(forwarded);
        }
        finally
        {
            Forwarded.Remove(forwarded);
        }
    }

    // Whether a handler of its key has hidden or disabled the control, or given the focus to another one of its form.
    private static bool HasLeft(Control control) => !control.IsEffectivelyEnabled || !control.IsEffectivelyVisible
        || TopLevel.GetTopLevel(control)?.FocusManager?.GetFocusedElement() is Visual focused && focused != control && !control.IsVisualAncestorOf(focused);

    // Space has gone up. There's no Click where KeyDown isn't through by now, in a DoEvents of its own (measured, #9108).
    private static void LetGo(Button button, SpaceKey space, KeyEventArgs e)
    {
        if (Spaces.TryGetValue(button, out var last) && ReferenceEquals(last, space))
            Spaces.Remove(button);
        if (!space.Presses || space.Clicked)
            HeldKey.LetGo(button, e);
        else if (button is VBOptionButton)
            HeldKey.Release(button, e);
        else
            ClickHeld(button, e);
    }

    private static void ClickHeld(Button button, KeyEventArgs e)
    {
        HeldKey.LetGo(button, e);
        if (button is VBCheckBox box)
            box.ClickByKey();
        else
            button.ExecuteSub(ComponentBaseClass.ClickEvent);
    }

    private static void Text(Control control, TextInputEventArgs e)
    {
        if (e.Handled || Forwarded.Contains(e) || string.IsNullOrEmpty(e.Text))
            return;
        if (!Eligible(control, e.Source))
            return;
        if ((Button(control) || List(control)) && e.Text == " ")
        {
            e.Handled = true; // Space's KeyPress precedes the button's release-time Click.
            return;
        }
        if (control is VBMSFlexGrid grid)
        {
            GridText(grid, e, e.Text);
            return;
        }
        // Windows sends one for Ctrl+Backspace, whose KeyPress has come with the key.
        if (e.Text == "\x7f")
        {
            e.Handled = true;
            return;
        }
        foreach (var character in e.Text)
            if (character is '\r' or '\x1b' or '\t')
                return;
        TextBoxKeyEvents.DeliverText(control, e, (code, changed, completed) =>
            TextBoxKeyEvents.Deliver(control, ComponentBaseClass.KeyPressEvent, code, null, completed, changed), text => TypeInto(control, e, text));
    }

    // A grid has no text of its own for a character to go into, so it only raises KeyPress (#7866).
    private static void GridText(VBMSFlexGrid grid, TextInputEventArgs e, string text)
    {
        var synthesized = grid.SynthesizedKeyAscii;
        grid.SynthesizedKeyAscii = null;
        // A host can still send text after a synthesized KeyPress, notably DEL from Ctrl+Backspace on Windows.
        if (text.Length == 1 && text[0] == synthesized)
        {
            e.Handled = true;
            return;
        }
        foreach (var character in text)
            if (character > 127 || character is '\r' or '\x1b' or '\t')
                return; // Non-ASCII input on a grid is unmeasured. #7939 measured the TextBox and the ComboBox.
        e.Handled = true;
        foreach (var character in text)
            if (character != '\b')
                TextBoxKeyEvents.Deliver(grid, ComponentBaseClass.KeyPressEvent, character, null, _ => { });
    }

    // The form's control that has the focus, where Tab, or Shift+Tab, would come back to it. An open list closes on Tab instead, and a UserControl has controls of its own.
    private static Control? OnlyStop(Control form, VBWindowContext context, KeyModifiers modifiers)
    {
        if (modifiers is not (KeyModifiers.None or KeyModifiers.Shift) || TopLevel.GetTopLevel(form)?.FocusManager is not FocusManager focus
            || focus.GetFocusedElement() is not ILogical focused || VBFormRuntime.FindControl(form, focused) is not { } control
            || control is VBUserControl or VBComboBox { IsDropDownOpen: true })
            return null;
        // Back it starts at the control itself, for a part of it leads there and back again.
        var back = modifiers == KeyModifiers.Shift;
        var direction = back ? NavigationDirection.Previous : NavigationDirection.Next;
        var seen = new HashSet<IInputElement>();
        IInputElement? at = back ? control : (IInputElement)focused;
        while (true)
        {
            at = focus.FindNextElement(direction, new FindNextElementOptions { FocusedElement = at });
            // Behind the last control of a form with a menu bar there's nothing, and Tab goes on from the first one.
            if (at is null || !seen.Add(at))
                return context.HasOtherTabStop(control) ? null : control;
            // On the way it passes parts of the control itself, disabled and hidden ones, and what isn't one of the form's, as its menu.
            if (at.IsEffectivelyEnabled && VBFormRuntime.FindControl(form, at as ILogical) is { } next && !ReferenceEquals(next, control) && UserControlKeys.Shows(next))
                return null;
        }
    }

    internal static void AttachFormKeys(Control form, VBWindowContext context)
    {
        // #7352, kh0–kh6: the form raises its own keys when no control has focus, with either KeyPreview setting.
        // Read live focus because the form's ActiveControl remembers the last control (#2437). A focused menu item is one of
        // the form's controls too, so keys that move through an open menu stay off the form.
        // Oracle 1218c (km0, km1, kc0, kc1) measured the same rule on modal forms and MDI children.
        // An MDI parent has no form key events and lets input tunnel to the child.
        bool ReceivesOwnKeys() => !context.IsMdiForm
            && VBFormRuntime.FindControl(form, TopLevel.GetTopLevel(form)?.FocusManager?.GetFocusedElement() as ILogical) is null;
        void Deliver(EventClass ev, int code, int? shift = null, Action<int>? completed = null)
        {
            IReadOnlyList<Vb6Value> args = shift is { } mask
                ? [new Vb6Value(code), new Vb6Value(mask)] : [new Vb6Value(code)];
            context.ExecuteKeyboardEvent($"Form_{ev.Name}", args, 0, completed ?? (_ => { }));
        }
        form.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            // Tab with nowhere to go is heard by the control that has the focus, which keeps it, and its handlers have no say. No KeyUp follows (measured, #9146).
            if (!e.Handled && !HeldKey.IsGoing(e) && e.Key == Key.Tab && OnlyStop(form, context, e.KeyModifiers) is { } only)
            {
                e.Handled = true;
                TextBoxKeyEvents.Deliver(only, ComponentBaseClass.KeyDownEvent, 9, Shift(e.KeyModifiers), _ => { });
                TextBoxKeyEvents.Deliver(only, ComponentBaseClass.KeyPressEvent, 9, null, _ => { });
                return;
            }
            // Oracle 1218c (kt1, kt6) measured Tab down and press without a tab stop. Keep navigation if a control can take focus.
            // A held key is its control's still, though the control's KeyDown left the form without a focus.
            if (e.Handled || HeldKey.IsGoing(e) || !ReceivesOwnKeys() || e.Key == Key.Tab && context.FirstTabStop() is not null) return;
            context.MenuShortcut?.Invoke(e);
            if (e.Handled) return;
            var code = e.Key switch
            {
                Key.Enter when e.KeyModifiers == KeyModifiers.None => 13,
                Key.Escape when e.KeyModifiers == KeyModifiers.None => 27,
                Key.Tab when e.KeyModifiers == KeyModifiers.None => 9,
                _ => TextBoxKeyEvents.KeyCode(e),
            };
            if (code == 0) return;
            LetterOfKey.IsPressed(form, e);
            Deliver(ComponentBaseClass.KeyDownEvent, code, Shift(e.KeyModifiers));
            if (e.Key is Key.Enter or Key.Escape or Key.Tab)
                Deliver(ComponentBaseClass.KeyPressEvent, code);
            else if (CharacterWithCtrl(e) is { } character)
                Deliver(ComponentBaseClass.KeyPressEvent, character);
        }, RoutingStrategies.Tunnel);
        form.AddHandler(InputElement.KeyUpEvent, (_, e) =>
        {
            if (e.Handled || e.Key == Key.Tab || !ReceivesOwnKeys()) return;
            var code = e.Key switch
            {
                Key.Enter when e.KeyModifiers == KeyModifiers.None => 13,
                Key.Escape when e.KeyModifiers == KeyModifiers.None => 27,
                _ => TextBoxKeyEvents.KeyCode(e),
            };
            if (code != 0) Deliver(ComponentBaseClass.KeyUpEvent, code, Shift(e.KeyModifiers));
        }, RoutingStrategies.Tunnel);
        form.AddHandler(InputElement.TextInputEvent, (_, e) =>
        {
            if (e.Handled || string.IsNullOrEmpty(e.Text)) return;
            // The letter of a key that it heard itself is the form's, and a control's isn't, whatever has the focus by now (measured, #9058).
            if (LetterOfKey.GoingTo(e) is { } to ? !ReferenceEquals(to, form) : !ReceivesOwnKeys()) return;
            TextBoxKeyEvents.DeliverText(form, e, (code, _, completed) =>
                Deliver(ComponentBaseClass.KeyPressEvent, code, completed: completed), type: null);
        }, RoutingStrategies.Tunnel);
    }
}
