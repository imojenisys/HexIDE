using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;

namespace HexIDE.Runtime.BuiltinControls;

public class VBOptionButton : RadioButton, IPictureButton
{
    public static readonly StyledProperty<VBAppearance> AppearanceProperty = AvaloniaProperty.Register<VBOptionButton, VBAppearance>(nameof(Appearance), VBAppearance._3D);

    public VBAppearance Appearance
    {
        get => GetValue(AppearanceProperty);
        set => SetValue(AppearanceProperty, value);
    }

    /// <summary>
    /// VB6's <c>Value</c> — a <b>Boolean</b>, and the one property an option button is for. See
    /// <see cref="VBProperties.OptionValueProperty"/> for why this is not the check box's tri-state.
    /// </summary>
    public static readonly StyledProperty<bool> ValueProperty = AvaloniaProperty.Register<VBOptionButton, bool>(nameof(Value));

    public bool Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    internal static readonly StyledProperty<VBMarkAlignment> AlignmentProperty = AvaloniaProperty.Register<VBOptionButton, VBMarkAlignment>("Alignment");

    internal VBMarkAlignment Alignment
    {
        get => GetValue(AlignmentProperty);
        set => SetValue(AlignmentProperty, value);
    }

    internal static readonly StyledProperty<VBButtonStyle> StyleProperty = AvaloniaProperty.Register<VBOptionButton, VBButtonStyle>("Style");

    internal VBButtonStyle Style
    {
        get => GetValue(StyleProperty);
        set => SetValue(StyleProperty, value);
    }

    // With Style 1 it's a button, and VB6 draws that the same for either Appearance (measured, #8902).
    private void UpdateTheme()
    {
        object? key = Style == VBButtonStyle.Graphical ? typeof(GraphicalOptionButton) : Appearance == VBAppearance.Flat ? "FlatVBOptionButton" : null;
        Theme = key is null ? null : Application.Current?.FindResource(key) as ControlTheme;
    }

    private ButtonPictures? pictures;
    internal ButtonPictures Pictures => pictures ??= new ButtonPictures(this, () => face?.Update());
    ButtonPictures IPictureButton.Pictures => Pictures;

    private GraphicalMark? face;
    private MarkedCaptionPanel? marked;
    private ContentPresenter? caption;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        caption = e.NameScope.Find<ContentPresenter>("PART_ContentPresenter");
        face = e.NameScope.Find<GraphicalMark>("Face");
        marked = e.NameScope.Find<MarkedCaptionPanel>("Marked");
        if (marked is not null)
            marked.MarkOnRight = Alignment == VBMarkAlignment.RightJustify;
        UpdateCaption();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsEnabledProperty)
        {
            UpdateCaption();
            face?.Update();
        }
        else if (change.Property == AlignmentProperty && marked is not null)
            marked.MarkOnRight = Alignment == VBMarkAlignment.RightJustify;
    }

    private void UpdateCaption() => DisabledCaption.Update(this, caption, plain: Style == VBButtonStyle.Graphical);

    // An option takes the focus first, which selects it, and its Click follows its GotFocus (measured, #7947).
    protected override void OnAccessKey(Avalonia.Interactivity.RoutedEventArgs e) => AvaloniaInterop.FocusMoves.ByUser(this, () =>
    {
        Focus();
        if (IsChecked != true)
            base.OnAccessKey(e);
    });

    static VBOptionButton()
    {
        ControlKeyEvents.Attach<VBOptionButton>();
        // MouseUp follows Click, as a CheckBox's does (#974).
        AttachedEvents.AttachMouse<VBOptionButton>(AttachedEvents.DblClick.AfterMouseDown);
        // An option button that takes the focus is selected: Windows checks an automatic radio button as it is focused. By
        // SetFocus, and by the Tab key, which reaches an option by its own TabStop (measured, #1583 and #8226).
        // Not by a press, which selects it on its own path, with Click after MouseDown
        // (measured, #974). It is selected before its GotFocus runs, which reads it selected, and its Click comes after
        // (measured, #1101 and #1583). So the Click is held here and raised by the handler after GotFocus's, whether the
        // two run at once or wait their turn behind a running handler.
        GotFocusEvent.AddClassHandler<VBOptionButton>((option, e) =>
        {
            if (!ReferenceEquals(e.Source, option) || e is not FocusChangedEventArgs { NavigationMethod: not NavigationMethod.Pointer }
                || option.IsChecked == true)
                return;
            option.clickAfterFocus = true;
            option.IsChecked = true;
        }, handledEventsToo: true);
        AttachedEvents.AttachFocusEvents<VBOptionButton>();
        // An arrow moves the focus to the previous or next control in its container, which selects an option it lands on
        // through the handler above (measured, #1625).
        ArrowNavigation.Attach<VBOptionButton>();
        GotFocusEvent.AddClassHandler<VBOptionButton>((option, _) =>
        {
            if (!option.clickAfterFocus)
                return;
            option.clickAfterFocus = false;
            // Not once the program has chosen another one since, or cleared it (measured, #9213).
            AvaloniaInterop.PressOrder.Raise(option, () => option.ExecuteSubIf(ComponentBaseClass.ClickEvent, () => option.IsChecked == true));
        }, handledEventsToo: true);
        AppearanceProperty.Changed.AddClassHandler<VBOptionButton>((option, _) => option.UpdateTheme());
        StyleProperty.Changed.AddClassHandler<VBOptionButton>((option, _) => option.UpdateTheme());

        // Value → IsChecked, including the FALSE direction. `Option1.Value = False` on the selected member
        // of a group is honoured by VB6 and leaves the group with NOTHING selected — it is not refused, and
        // no other member is promoted in its place (measured; see docs/vb6-fidelity-oracle/assigning-to-a-control-property.md). That is only
        // reachable from code: a user cannot clear a group by clicking.
        ValueProperty.Changed.AddClassHandler<VBOptionButton>((option, _) => option.IsChecked = option.Value);

        // IsChecked → Value, and the Click event, in ONE place so that a user click and a `Value = True`
        // assignment travel the same path. VB6 fires Click on the TRANSITION to selected and on nothing
        // else, whichever way the transition was caused:
        //
        //   - `Option1.Value = True` from code fires Option1_Click — the answer that was open on #95, and
        //     the reason this cannot live in OnClick, which only a user reaches;
        //   - the sibling that gets DESELECTED does not fire — only one Click per switch, not two;
        //   - re-selecting the already-selected member fires nothing, from code or from a click;
        //   - a designer-set `Value = -1 'True` fires nothing at load. That falls out rather than being
        //     special-cased: the control is instantiated before VBLoader attaches it, so ExecuteSub finds
        //     no execution root and no-ops. FiresNoClick_WhenTheDesignerSetIt pins it, because it would
        //     otherwise break silently the first time instantiation and attachment swapped order.
        IsCheckedProperty.Changed.AddClassHandler<VBOptionButton>((option, e) =>
        {
            var isChecked = option.IsChecked == true;
            if (option.Value != isChecked)
                option.Value = isChecked;
            if (isChecked && e.OldValue as bool? != true)
            {
                // Selecting it makes it its group's stop again, whatever TabStop it was given before (measured, #1974).
                KeyboardNavigation.SetIsTabStop(option, true);
                option.ClearSiblingTabStops();
                if (!option.clickAfterFocus)
                    option.ExecuteSub(ComponentBaseClass.ClickEvent);
            }
        });

        ContentTemplateProperty.OverrideDefaultValue<VBOptionButton>(AccessTextDataTemplate.Access);
        // Named as the caption reads, not with the _ the drawn text marks its access key with (#954).
        VBCaption.NameByCaption<VBOptionButton>(ContentProperty);
    }

    internal void SetValueFromCode(bool value)
    {
        // Also where nothing changes: False clears the stop of an option that isn't selected, and True gives it back to the one that is (measured, #8226).
        KeyboardNavigation.SetIsTabStop(this, value);
        if (value)
        {
            // An option that was selected as it was moved into this container left two (measured).
            if (IsChecked == true)
                foreach (var other in Siblings)
                    other.IsChecked = false;
            ClearSiblingTabStops();
        }
        Value = value;
    }

    // Set while the focus selects it, until its GotFocus has been raised.
    private bool clickAfterFocus;

    private IEnumerable<VBOptionButton> Siblings => (Parent as Panel)?.Children.OfType<VBOptionButton>()
        .Where(option => !ReferenceEquals(option, this)) ?? [];

    /// <summary>
    /// A selected option that's put into a container, by Load or from its form file, takes the selection from the one that had it, without a Click (measured, #9445).
    /// A RadioButton does so only when it becomes selected, and this one came selected.
    /// </summary>
    internal void TakeSelection()
    {
        if (IsChecked != true)
            return;
        foreach (var other in Siblings)
            other.IsChecked = false;
        KeyboardNavigation.SetIsTabStop(this, true);
        ClearSiblingTabStops();
    }

    /// <summary>
    /// The program has set Visible or Enabled, perhaps to the value it had. As in VB6 (measured, #8226), True gives the option a stop if no other one in its container that's visible
    /// and enabled has one, and a selected option takes theirs. False takes its stop away, and hands one on if nobody else has any.
    /// </summary>
    internal void VisibleOrEnabledWasSet(bool value)
    {
        if (Parent is not Panel)
            return;
        var others = Siblings.Where(other => other.CanBeReached).ToArray();
        var taken = others.Any(KeyboardNavigation.GetIsTabStop);
        if (value)
        {
            if (IsChecked == true)
                foreach (var other in others)
                    KeyboardNavigation.SetIsTabStop(other, false);
            if (IsChecked == true || !taken)
                KeyboardNavigation.SetIsTabStop(this, true);
            return;
        }
        KeyboardNavigation.SetIsTabStop(this, false);
        if (taken)
            return;
        // To the next one behind it, and from the last one round to the front, whatever the tab order is.
        if (others.OrderBy(other => other.ZIndex > ZIndex).ThenByDescending(other => other.ZIndex).FirstOrDefault() is { } next)
            KeyboardNavigation.SetIsTabStop(next, true);
    }

    private bool CanBeReached => IsVisible && IsEnabled;

    private void ClearSiblingTabStops()
    {
        foreach (var sibling in Siblings)
            KeyboardNavigation.SetIsTabStop(sibling, false);
    }

    // A form loaded but not yet shown already reads the saved selection's stops (#1974, #8226).
    internal void ApplySavedTabStops()
    {
        if (IsChecked == true)
            ClearSiblingTabStops();
        else if (Siblings.Any(option => option.IsChecked == true))
            KeyboardNavigation.SetIsTabStop(this, false);
    }

    /// <summary>Alt and a letter its caption marks (<see cref="AvaloniaInterop.UserControlKeys"/>).</summary>
    internal void PressAccessKey() => OnAccessKey(new Avalonia.Interactivity.RoutedEventArgs());
}
