using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Utils;

namespace HexIDE.Runtime.BuiltinControls;

// Shared by in-box controls: the owner supplies events and the label's location, never a live Text binding.
internal sealed class LabelEditor : TextBox
{
    protected override Type StyleKeyOverride => typeof(TextBox);
    private readonly Control owner;
    private readonly string original;
    private readonly Func<string, Task<string?>> commit;
    private readonly Action close;
    private readonly Action<string> apply;
    private Rect label;
    private double leftOffset;
    private bool fitTreeLabel;
    private bool grown;

    internal bool IsOpen { get; private set; }
    internal bool TextHasChanged { get; private set; }
    internal bool DeferredOwnerFocus { get; private set; }
    internal bool CanOpen => IsOnAForm && owner.IsEffectivelyVisible;
    private bool IsOnAForm => owner.IsAttachedToVisualTree() && TopLevel.GetTopLevel(owner) is not Window { IsVisible: false };

    internal LabelEditor(Control owner, string text, Func<string, Task<string?>> commit, Action<string> apply, Action close)
    {
        this.owner = owner;
        original = text;
        this.commit = commit;
        this.apply = apply;
        this.close = close;
        Canvas.SetLeft(this, 0);
        Canvas.SetTop(this, 0);
        Text = text;
        Width = Height = MinWidth = MinHeight = 0;
        KeyboardNavigation.SetIsTabStop(this, false);
        Padding = new Thickness(1, 0);
        // A line high, as VB6's box is, which leaves a TextBox's scroll bars no room: shown, one covered the label.
        ScrollViewer.SetVerticalScrollBarVisibility(this, ScrollBarVisibility.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Hidden);
        BorderThickness = new Thickness(1);
        BorderBrush = Brushes.Black;
        Background = Brushes.White;
        Foreground = Brushes.Black;
        FontSize = 13;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == TextProperty && IsOpen && Text != original)
            TextHasChanged = true;
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty && fitTreeLabel && grown) Place();
    }

    internal void Open(Rect bounds, double offset, bool deferOwnerFocus)
    {
        fitTreeLabel = true;
        label = bounds;
        leftOffset = offset;
        Place();
        Open(deferOwnerFocus);
    }

    internal void Open(bool deferOwnerFocus = false)
    {
        DeferredOwnerFocus = deferOwnerFocus;
        IsOpen = true;
        Focus();
        SelectAll();
    }

    internal void MoveTo(Rect bounds)
    {
        label = bounds;
        Place();
    }

    private void Place()
    {
        var text = new FormattedText(Text ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily, FontStyle, FontWeight), FontSize, Brushes.Black);
        Canvas.SetLeft(this, label.X - leftOffset);
        Canvas.SetTop(this, label.Y - 1 - (grown ? 2 : 0));
        Width = text.Width + 14;
        Height = label.Height + 1 + (grown ? 4 : 0);
    }

    internal void Discard()
    {
        IsOpen = false;
        if (IsFocused)
            owner.Focus();
        close();
    }

    /// <summary>
    /// Ends the edit inside a statement of the program's, which goes on once the handlers are through (measured, #9337): the item is removed, another edit begins,
    /// the list is disabled.
    /// </summary>
    /// <param name="keepText">Whether the item takes what was typed. One that's being removed doesn't.</param>
    /// <param name="validate">The list's Validate, where it comes first.</param>
    internal async Task FinishNow(bool keepText = true, Func<Task>? validate = null)
    {
        if (!IsOpen)
            return;
        // Nothing that happens in the handlers ends it once more.
        IsOpen = false;
        if (validate is not null)
            await validate();
        var text = Text ?? "";
        if (IsFocused)
            owner.Focus();
        close();
        if (text != original && await commit(text) is { } accepted && keepText && owner.IsAttachedToVisualTree())
            apply(accepted);
    }

    /// <summary>Ends an edit that's under way before <paramref name="pressed"/>, a button that's pressed by its letter, has its Click (measured, #9306).</summary>
    internal static void FinishBefore(Control pressed)
    {
        if (TopLevel.GetTopLevel(pressed)?.FocusManager?.GetFocusedElement() is LabelEditor editor)
            editor.Finish(returnFocus: true, atOnce: true);
    }

    /// <param name="atOnce">Whether it comes before the focus events that are being held, and the Click with them.</param>
    private void Finish(bool discard = false, bool returnFocus = false, bool atOnce = false)
    {
        if (!IsOpen)
            return;
        IsOpen = false;
        var text = Text ?? "";
        // The list has the focus before its box goes, so that it neither loses nor gets it (measured, #8035).
        if (returnFocus && IsFocused)
            owner.Focus();

        async Task Complete()
        {
            // The handler can open a modal box, unload the form, or start another edit of its own (#9306).
            close();
            // A list that code has just hidden keeps what was typed (measured, #9306).
            if (!discard && text != original && IsOnAForm && await commit(text) is { } accepted && owner.IsAttachedToVisualTree())
                apply(accepted);
        }

        if (FocusMoves.ViewOf(owner) is { Context: var context })
        {
            // Queue the edit ahead of the focus events without resuming VB code inside Avalonia's focus change.
            void Run() => context.ExecuteControlInput($"{VBProps.GetName(owner)}_LabelEdit", Complete);
            if (!context.TakesControlInput)
                close();
            else if (atOnce)
                Run();
            else
                PressOrder.Raise(owner, Run);
        }
        else
        {
            var task = Complete();
            if (task.IsCompleted)
                task.GetAwaiter().GetResult();
            else
                task.ListenErrors();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (fitTreeLabel && !grown)
        {
            grown = true;
            Place();
        }
        // Editing keys belong to the child, including Enter/Escape, never to the ListView.
        if (e.Key is Key.Enter or Key.Escape)
        {
            e.Handled = true;
            Finish(discard: e.Key == Key.Escape, returnFocus: true);
        }
        else if (e.Key == Key.Tab && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            // On from the list, as the box is no stop of its own. The list's Validate is asked first, and the edit ends as the focus goes (measured, #9306).
            e.Handled = true;
            var direction = e.KeyModifiers == KeyModifiers.Shift ? NavigationDirection.Previous : NavigationDirection.Next;
            if ((TopLevel.GetTopLevel(owner)?.FocusManager as FocusManager)?.FindNextElement(direction, new FindNextElementOptions { FocusedElement = owner }) is { } next)
                next.Focus(NavigationMethod.Tab, e.KeyModifiers);
        }
        else
            base.OnKeyDown(e);
    }

    // A Tab that the list's Validate has refused leaves no character behind (measured, #9337).
    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (e.Text != "\t")
            base.OnTextInput(e);
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Finish();
    }

    internal static void FinishOnFormSwitch(Control? form)
    {
        // Activation can precede native LostFocus. Finish before the program queues the old form's LostFocus.
        if (form is not null)
            foreach (var visual in form.GetVisualDescendants())
                if (visual is LabelEditor { IsOpen: true } editor)
                {
                    editor.Finish();
                    break;
                }
    }
}
