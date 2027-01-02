using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.AvaloniaInterop;

// #1631 part B, issuecomment-6425849231: form-wide tab order and forwarded access keys.
internal static class UserControlKeys
{
    internal static void Attach(Control root, FormControls form)
    {
        var hasUserControls = form.All.Any(UserControlMembers.IsUserControl);
        // Keep valid file indices, including holes left by controls with no TabIndex. Out-of-range indices take
        // the free places in form order, as cmdOut (17 -> 3) and Command1 (16 -> 8) did in the measured probe.
        var indexed = form.All.Where(c => TabOrder.HasTabIndex(c) || TabOrder.Get(c) < int.MaxValue).ToList();   // A grid's saved one counts too.
        var used = indexed.Where(c => TabOrder.Get(c) < indexed.Count).Select(TabOrder.Get).ToHashSet();
        foreach (var control in indexed.Where(c => hasUserControls && TabOrder.Get(c) >= indexed.Count))
        {
            var free = Enumerable.Range(0, indexed.Count).First(i => !used.Contains(i));
            KeyboardNavigation.SetTabIndex(control, free);
            used.Add(free);
        }
        root.AddHandler(InputElement.GotFocusEvent, (_, _) => Update(form), handledEventsToo: true);
        foreach (var control in form.All.Prepend(root))
            control.PropertyChanged += (_, e) =>
            {
                if (e.Property == InputElement.IsEffectivelyEnabledProperty || e.Property == Visual.IsVisibleProperty)
                    Update(form);
            };
        Update(form);
        var taken = new Dictionary<Key, Action?>();
        root.AddHandler(InputElement.KeyUpEvent, (_, e) =>
        {
            if (taken.Remove(e.Key, out var released))
            {
                e.Handled = true;
                released?.Invoke();
            }
        }, RoutingStrategies.Tunnel);
        root.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            taken.Remove(e.Key);
            // An open menu has every key: Enter chooses its item, and Escape leaves it (#8065, measured,
            // docs/vb6-fidelity-oracle/a-menu-and-the-default-button.md).
            if (e.Handled || (TopLevel.GetTopLevel(root)?.FocusManager?.GetFocusedElement() as ILogical)?.FindLogicalAncestorOfType<VBMenuBar>(includeSelf: true) is not null)
                return;
            var order = form.All.Where(c => c is not MenuItem && (TabOrder.UsesFormKeyOrder(c) || c.Focusable && TabOrder.Get(c) < int.MaxValue))
                .OrderBy(TabOrder.Get).ToList();
            var focused = form.All.LastOrDefault(c => c.IsKeyboardFocusWithin);
            if (focused is VBDTPicker { CalendarOpen: true })
                return;
            bool Eligible(Control c) => c.Focusable && c.IsEffectivelyEnabled && Shows(c);
            Control? After(Control from, bool tab = false) => order.Skip(order.IndexOf(from) + 1).Concat(order.Take(order.IndexOf(from) + 1))
                .FirstOrDefault(c => Eligible(c) && (!tab || TabOrder.GetTabStop(c)));
            if (hasUserControls && e.Key == Key.Tab && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift && focused is not null and not VBSSTab { IsFocused: true }
                && Next(form, UserControlFocus.Path(TopLevel.GetTopLevel(root)?.FocusManager?.GetFocusedElement()), back: e.KeyModifiers == KeyModifiers.Shift) is { } next)
            {
                e.Handled = true;
                next.Focus(NavigationMethod.Tab);
            }
            else if (e.KeyModifiers == KeyModifiers.Alt && LetterOf(e) is { } letter)
                e.Handled = AnswerAccessKey(letter);
            else if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Enter or Key.Escape)
            {
                // A focused button owns Enter; an open combo owns both keys (#2325, #4371).
                if (focused is VBDTPicker { OwnsReturnKey: true })
                    return;
                if (focused is ComboBox { IsDropDownOpen: true })
                {
                    if (Receivers(form, e.Key).Length == 1)
                        taken[e.Key] = null;
                    return;
                }
                if (e.Key == Key.Escape && focused is VBTreeView { IsEditingLabel: true } or VBListView { IsEditingLabel: true })
                    return;
                if (e.Key == Key.Enter && focused is VBCommandButton button)
                {
                    e.Handled = true;
                    taken[e.Key] = null;
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return;
                }
                var receivers = Receivers(form, e.Key);
                if (receivers.Length == 1)
                {
                    if (receivers[0] is VBCommandButton dialogButton && focused is not null
                        && RouteLibraryDialogKey(focused, dialogButton, e, taken))
                        return;
                    e.Handled = true;
                    taken[e.Key] = null;
                    if (receivers[0] is VBCommandButton command)
                    {
                        if (e.Key == Key.Enter && focused is VBTreeView { IsEditingLabel: false } tree)
                            tree.ToggleSelectedNode();
                        command.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    else if (receivers[0] is VBUserControl receiver)
                        receiver.AccessKey(e.Key == Key.Enter ? 13 : 27);
                }
            }

            // Alt and a letter some control's caption marks (measured, #7908). Whether it answered.
            bool AnswerAccessKey(char letter)
            {
                var sources = !hasUserControls ? [] : form.All.OfType<VBUserControl>()
                    .Where(c => UserControlMembers.HasAccessKeys(c) && c.IsEffectivelyEnabled && Shows(c)
                        && c.AccessKeys.Contains(letter, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                // Which duplicate key wins was not measured. Leave it to the existing host handling.
                if (sources.Length > 1)
                    return false;
                if (sources.FirstOrDefault() is { } source)
                    return Give(UserControlMembers.ForwardFocus(source) ? After(source)
                        : !UserControlMembers.CanGetFocus(source) ? order.FirstOrDefault(Eligible) : Eligible(source) ? source : null);

                // A menu on the bar keeps its letter, as it always has here. Which of the two VB6 opens was not measured.
                if (MenuAnswers(root, letter))
                    return false;
                var answering = order.Where(c => c.IsEffectivelyEnabled && Shows(c) && Answers(c, letter)).ToList();
                if (answering.Count == 0)
                {
                    // #8036: the form's route sees loaded controls and gives menus and existing caption keys first refusal.
                    // Two SSTabs sharing a letter were unmeasured. Use the first in tab order.
                    var view = FocusMoves.ViewOf(root);
                    return VBMenuBar.InUse is not { IsOpen: true }
                        && ((e.Source as Visual)?.FindAncestorOfType<IFormView>(includeSelf: true) ?? view) == view
                        && order.OfType<VBSSTab>().Any(tab => tab.TryMnemonic(letter, e.Key));
                }
                // A letter two or more share goes to the next of them after the focus, round and round, and never clicks.
                var shared = answering.Count > 1;
                var at = focused is null ? -1 : order.IndexOf(focused);
                var answer = answering.FirstOrDefault(c => !shared || order.IndexOf(c) > at) ?? answering[0];
                // A Label and a Frame pass it to the next control the Tab key would stop at.
                var target = answer is VBLabel or VBFrame ? After(answer, tab: true) : answer;
                if (!shared && answer is VBCommandButton accessButton
                    && focused is not (null or VBUserControl or ComboBox { IsDropDownOpen: true })
                    && e.Key is >= Key.A and <= Key.Z)
                {
                    e.Handled = true;
                    // A form with KeyPreview hears the letter go up again, whichever control had the focus. These four hear it go down, before the button takes the
                    // focus, and otherwise the button only clicks (measured, #9305).
                    var code = TextBoxKeyEvents.TextBoxKeyCode(e);
                    taken[e.Key] = () => TextBoxKeyEvents.DeliverToForm(focused, ComponentBaseClass.KeyUpEvent, code, 4, _ => { });
                    if (focused is VBSSTab or VBRichTextBox or VBMSFlexGrid or VBMaskEdBox)
                        TextBoxKeyEvents.DeliverToControl(focused, ComponentBaseClass.KeyDownEvent, code, 4, _ => accessButton.PressAccessKey());
                    else
                        accessButton.PressAccessKey();
                    return true;
                }
                // A CommandButton or a CheckBox is clicked by it, its own letter or a Label's before it.
                if (!shared && Press(target, own: ReferenceEquals(target, answer)))
                    return true;
                return Give(target);

                bool Give(Control? target)
                {
                    if (target is null)
                        return false;
                    // The control being left is asked first, and when it refuses, the target gets nothing (measured, #7947). That a
                    // UserControl's AccessKeyPress is part of that is reasoned.
                    FocusMoves.ByUser(target, () =>
                    {
                        if (target is VBUserControl receiver)
                            receiver.AccessKey(letter);
                        target.Focus(NavigationMethod.Tab);
                    });
                    return true;
                }
            }
        }, RoutingStrategies.Tunnel);
    }

    internal static void MoveTab(Control from, bool back)
    {
        var focus = TopLevel.GetTopLevel(from)?.FocusManager;
        if (FormControls.TryOf(from, out var form) && form.All.Any(UserControlMembers.IsUserControl))
            Next(form, UserControlFocus.Path(from), back)?.Focus(NavigationMethod.Tab);
        else
            focus?.TryMoveFocus(back ? NavigationDirection.Previous : NavigationDirection.Next);
    }

    // #9305: only a CommandButton's dialog keys take these routes. With no button, leave the key to the control.
    private static bool RouteLibraryDialogKey(Control focused, VBCommandButton button, KeyEventArgs e, Dictionary<Key, Action?> taken)
    {
        if (e.Key == Key.Enter && focused is VBRichTextBox { MultiLine: true } or VBSSTab)
            return true;
        if (focused is VBSSTab or VBRichTextBox)
        {
            var code = e.Key == Key.Enter ? 13 : 27;
            e.Handled = true;
            taken[e.Key] = () => TextBoxKeyEvents.DeliverToControl(focused, ComponentBaseClass.KeyUpEvent, code, 0, _ => { });
            TextBoxKeyEvents.DeliverToControl(focused, ComponentBaseClass.KeyDownEvent, code, 0, result =>
            {
                if (result != 0 || code == 27)
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            });
            return true;
        }
        return false;
    }

    // Tab goes through a UserControl's own controls, and on from the last to the form's next. Shift+Tab goes back the same way, and into a
    // UserControl at its first control too (measured, #8063).
    private static Control? Next(FormControls form, List<Control> path, bool back)
    {
        for (var level = path.Count - 1; level >= 0; level--)
        {
            var controls = level == 0 ? form : (path[level - 1] as VBUserControl)?.Context?.FormInstance?.Controls;
            // Two controls with one TabIndex go in file order.
            var order = (controls?.All ?? []).OrderBy(TabOrder.Get).ToList();
            var place = order.IndexOf(path[level]);
            var stops = UserControlFocus.Stops(controls).Where(c => !ReferenceEquals(c, path[level])).ToList();
            var next = back ? stops.FindLast(c => order.IndexOf(c) < place) : stops.Find(c => order.IndexOf(c) > place);
            if (level == 0)
                next ??= back ? stops.LastOrDefault() : stops.FirstOrDefault();
            if (next is not null)
                return next;
        }
        return null;
    }

    // A hidden Frame or PictureBox stays visible to Avalonia, so that what it holds keeps running (VBVisibility). Neither it nor
    // anything in it answers a key or takes the focus.
    internal static bool Shows(Control control)
    {
        if (!control.IsEffectivelyVisible)
            return false;
        for (Control? at = control; at is not null; at = VBEnabled.ContainerOrParent(at))
            if (!VBVisibility.GetOwn(at))
                return false;
        return true;
    }

    /// <summary>The letter or digit Alt was pressed with. macOS makes another character of it, so there it's the key's.</summary>
    private static char? LetterOf(KeyEventArgs e) =>
        !OperatingSystem.IsMacOS() && e.KeySymbol is [var symbol] && char.IsLetterOrDigit(symbol) ? char.ToLowerInvariant(symbol)
        : e.Key is >= Key.A and <= Key.Z ? (char)('a' + (e.Key - Key.A)) : null;

    // Read from the caption, not from the AccessText it's drawn with, which holds one letter at most, and none after an
    // underscore (#920). VB6 answers to every letter a control's caption marks.
    private static bool Answers(Control control, char letter) => control switch
    {
        VBLabel label => label.RecognizesAccessKey && VBCaption.Marks(label.Text, letter),
        VBFrame frame => VBCaption.Marks(frame.Header as string, letter),
        VBCommandButton or VBCheckBox or VBOptionButton => VBCaption.Marks(((ContentControl)control).Content as string, letter),
        _ => false,
    };

    private static bool MenuAnswers(Control root, char letter) =>
        TopLevel.GetTopLevel(root)?.GetVisualDescendants().OfType<Menu>().SelectMany(menu => menu.Items.OfType<MenuItem>())
            .Any(item => item.IsEffectivelyVisible && item.IsEffectivelyEnabled && item.Header is string header
                && VBCaption.Parse(header, VBCaption.KeyChoice.First) is { AccessKey: { } key } parsed
                && char.ToLowerInvariant(parsed.Shown[key]) == letter) == true;

    // An OptionButton answers to its own letter. What a Label's does to one after it was not measured, so it only gets the focus.
    private static bool Press(Control? control, bool own)
    {
        switch (control)
        {
            case VBCommandButton button: button.PressAccessKey(); return true;
            case VBCheckBox check: check.PressAccessKey(); return true;
            case VBOptionButton option when own: option.PressAccessKey(); return true;
            default: return false;
        }
    }

    private static Control[] Receivers(FormControls form, Key key) => form.All.Where(c =>
        (c is VBCommandButton command ? key == Key.Enter ? command.Default : command.Cancel
            : key == Key.Enter ? UserControlMembers.IsDefault(c) : UserControlMembers.IsCancel(c))
        && c.IsEffectivelyEnabled && c.IsEffectivelyVisible).Take(2).ToArray();

    internal static void UpdateDefault(Control control)
    {
        if (FormControls.TryOf(control, out var form))
            Update(form);
    }

    private static void Update(FormControls form)
    {
        var focused = form.All.OfType<VBCommandButton>().FirstOrDefault(c => c.IsKeyboardFocusWithin);
        var receivers = Receivers(form, Key.Enter);
        var displayed = focused ?? (receivers.Length == 1 ? receivers[0] as VBCommandButton : null);
        foreach (var button in form.All.OfType<VBCommandButton>())
            button.SetDisplayAsDefault(button == displayed);
        var buttonFocused = focused is not null;
        foreach (var control in form.All.OfType<VBUserControl>())
            control.SetDisplayAsDefault(UserControlMembers.IsDefault(control) && !buttonFocused);
    }
}
