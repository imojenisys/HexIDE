using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// A ComboBox. Its Text, at Style 0 (Dropdown Combo) and Style 1 (Simple Combo), is its edit box's, as measured on vb6.exe
/// (the oracle's "A ComboBox's Text, at each Style", #926): code's Text selects no item, and choosing an item puts its text
/// in the box. At Style 2 (Dropdown List) its Text is its selected item: code's Text selects the first item it matches,
/// without regard to case, or is 383 (#1428).
/// </summary>
/// <remarks>
/// Its events, measured with real input (the oracle's "A ComboBox's Click, Change and DropDown", #1429):
/// <list type="bullet">
/// <item>Click is a choice: every pick of an item by the mouse, the one already selected too, every arrow key that moves
/// the selection, with the list open or closed, a Dropdown List's letter key, and code's ListIndex when it moves.</item>
/// <item>Change is the edit box's, from typing and from code's Text, never from choosing an item. Typing selects
/// nothing, even an item's whole text.</item>
/// <item>DropDown comes as the list opens.</item>
/// </list>
/// So Click is raised where the input is taken, not from Avalonia's selection, which also moves for a list edit that
/// raises nothing.
/// </remarks>
public partial class VBComboBox : ComboBox
{
    // A theme of its own, so that the look of the IDE's combo boxes doesn't reach a program's.
    protected override Type StyleKeyOverride => typeof(VBComboBox);

    internal bool Sorted { get; init; }
    internal VBAppearance LoadedAppearance { get; init; } = VBAppearance._3D;
    internal const int SimpleMinimumWidthPixels = 26;

    // Avalonia's editable combo selects the first item its Text matches, without regard to case, whether code or typing
    // put the Text there. VB6's selects none. So every item reads as this, which no Text can be, and none matches; but not
    // while Avalonia puts the selected item's own text in the box.
    private static readonly string NoItemText = $"no item {Guid.NewGuid():N}";
    private static readonly Binding NoItemMatches = new(".") { Converter = new FuncValueConverter<object?, string>(_ => NoItemText) };

    // Set while the box takes the selected item's text, or code's: neither raises Change from here.
    private bool textFromSelection;
    private bool textFromCode;
    private readonly HeldChange byHand;
    private TextBox? editBox;
    private Control? editEdge;
    private Control? listBorder;

    static VBComboBox()
    {
        ControlKeyEvents.Attach<VBComboBox>();
        AvaloniaInterop.TabOrder.AsOneStop<VBComboBox>();
        // One GotFocus as the combo is entered, whether the combo or its text box takes the focus (measured, #1101).
        AttachedEvents.AttachFocusEvents<VBComboBox>();
        AttachedProperties.FontProperty.Changed.AddClassHandler<VBComboBox>((combo, _) =>
        {
            // A drop-down's Height reads as the file has it, until it's given a font (measured, #8908).
            if (!combo.IsSimpleCombo)
                combo.Height = combo.EditHeight;
            combo.textMargins = default;
            combo.FitToFont();
        });
        WidthProperty.Changed.AddClassHandler<VBComboBox>((combo, change) => combo.TakeTextMargins(change.GetOldValue<double>()));
        // By Tab or SetFocus the combo passes the focus on to its text while Avalonia is still giving it to the combo, and Avalonia then asks the combo for what an input method
        // types into. Without an answer it switches the input method off, and nobody could type Korean here (measured, #9219).
        TextInputMethodClientRequestedEvent.AddClassHandler<VBComboBox>((combo, e) =>
        {
            if (!ReferenceEquals(e.Source, combo) || combo is not { IsEditable: true, editBox: { } box })
                return;
            var asked = new TextInputMethodClientRequestedEventArgs { RoutedEvent = TextInputMethodClientRequestedEvent };
            box.RaiseEvent(asked);
            e.Client = asked.Client;
        });
        // A box that's disabled or that nobody can see has no open list: a KeyDown can hide it, or unload its form, before F4 does its work. Avalonia closes the list as soon as
        // anything the box is in says that it isn't visible, in the middle of the notification that opens it, and never comes to an end (#9108). IsEffectivelyVisible is still
        // True in a closed window.
        IsDropDownOpenProperty.OverrideMetadata<VBComboBox>(new StyledPropertyMetadata<bool>(coerce: (box, open) =>
            open && box is VBComboBox { IsEffectivelyEnabled: true } combo && combo.GetSelfAndVisualAncestors().All(visual => visual.IsVisible)));
    }

    public VBComboBox() : this(VBComboStyle.DropdownCombo)
    {
    }

    /// <param name="comboStyle">The Style the form gave it, which VB6 sets at design time only.</param>
    public VBComboBox(VBComboStyle comboStyle)
    {
        ComboStyle = comboStyle;
        place = new ListPlace(this);
        byHand = new HeldChange(() =>
        {
            this.ExecuteSub(TextBoxComponentClass.ChangeEvent);
            TextBoxKeyEvents.AfterItsEvents(this, FindPlace);
        });
        // Its edit box and a Simple Combo's list are one stop with it (measured, #8026). A default for the type had no effect.
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Once);
        IsEditable = !IsDropdownList;
        if (IsSimpleCombo)
        {
            PseudoClasses.Set(":simple", true);
            // On the way down, so the press is the list's before an item takes it.
            AddHandler(PointerPressedEvent, PressList, RoutingStrategies.Tunnel);
            AddHandler(PointerReleasedEvent, ReleaseList, RoutingStrategies.Tunnel);
        }
        if (IsEditable)
            TextSearch.SetTextBinding(this, NoItemMatches);
        // On the way down, so the edit box does not take them first.
        AddHandler(KeyDownEvent, TakeKey, RoutingStrategies.Tunnel);
    }

    /// <summary>Dropdown Combo, Simple Combo or Dropdown List. Design-time only, as in VB6.</summary>
    public VBComboStyle ComboStyle { get; }

    public bool IsDropdownList => ComboStyle == VBComboStyle.DropdownList;

    public bool IsSimpleCombo => ComboStyle == VBComboStyle.SimpleCombo;

    private bool locked;

    /// <summary>
    /// Nobody can change its text or its item, by a key, the mouse or the wheel. Its list still opens, its caret moves, and code changes it as before
    /// (measured, #9068).
    /// </summary>
    internal bool Locked
    {
        get => locked;
        set
        {
            locked = value;
            if (editBox is not null)
                editBox.IsReadOnly = value;
        }
    }

    // A press on a Simple Combo's list picks the item under it, or the last item when it is below them, the one already
    // selected too, as vb6.exe's list does on the press: the selection has moved when GotFocus runs, and its Click follows.
    // A double click's second press raises DblClick and picks nothing more. Measured, #1603.
    private void PressList(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.Source is not Visual source || !IsInList(source)
            || ItemCount == 0)
            return;
        e.Handled = true;
        if (Locked)
        {
            editBox?.Focus(NavigationMethod.Pointer);
            return;
        }
        var item = ItemOf(source);
        if (item is not null && e.ClickCount == 2)
        {
            this.ExecuteSub(ComponentBaseClass.DblClickEvent);
            return;
        }
        var index = item is null ? ItemCount - 1 : IndexFromContainer(item);
        // vb6.exe's list moves its selection with the press and its edit box takes the item's text after, so a GotFocus
        // the press raises reads the new ListIndex and the Text from before (measured, #1603). That Text is held until the
        // Click's turn, which comes after the GotFocus's however the run's queue schedules the two.
        textBeforePick = editBox is { IsFocused: false } ? Text ?? "" : null;
        SelectedIndex = index;
        // The press leaves the focus in its edit box, as vb6.exe's does: what is typed next goes there. A key leaves it where the program's KeyDown put it.
        if (editBox is { IsFocused: false } box)
            box.Focus(NavigationMethod.Pointer);
        Picked();
    }

    /// <summary>Alt+Backspace.</summary>
    internal void UndoTyping()
    {
        if (!Locked)
            editBox?.Undo();
    }

    // The Text a Simple Combo shows from a press on its list that moves the focus to it, until that press's Click.
    private string? textBeforePick;

    /// <summary>
    /// Its Text as code reads it: a Dropdown List's selected item, or the edit box's, which is the Text from before a press
    /// on a Simple Combo's list while that press is moving the focus to it.
    /// </summary>
    internal string VBText => textBeforePick ?? (IsDropdownList ? ListText : Text ?? "");

    // Its release is the press's: the list's own release would pick the item a second time.
    private void ReleaseList(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Source is Visual source && IsInList(source))
            e.Handled = true;
    }

    private bool IsInList(Visual source) =>
        listBorder is { } list && (ReferenceEquals(source, list) || list.IsVisualAncestorOf(source));

    private ComboBoxItem? ItemOf(Visual source) =>
        source as ComboBoxItem ?? source.FindAncestorOfType<ComboBoxItem>();

    /// <summary>A Dropdown List's Text: its selected item's text, or "" with none selected (measured).</summary>
    internal string ListText => SelectedIndex >= 0 && SelectedIndex < ItemCount ? Items[SelectedIndex] as string ?? "" : "";

    // The edit box is one line, at a combo's height, which is too short for a TextBox's own padding: its text was cut off
    // and it showed the top of a vertical scroll bar. It scrolls only sideways, as a single-line TextBox does (#914).
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (editBox is not null)
            selectedEarly = TextSelection;
        editBox = e.NameScope.Find<TextBox>("PART_EditableTextBox");
        editEdge = e.NameScope.Find<Control>("PART_Edit");
        listBorder = e.NameScope.Find<Control>("PART_List");
        UpdateEditDecorations();
        FindDrawnParts(e.NameScope);
        if (editBox is not { } box)
            return;
        box.IsReadOnly = locked;
        box.MinHeight = 0;
        // The whole height, not its line of text's, which left a gap above and below where a click opened the list (#8140).
        box.VerticalAlignment = VerticalAlignment.Stretch;
        box.FocusAdorner = null;
        box.SelectionBrush = SystemBrush(VbSystemColor.Highlight);
        box.SelectionForegroundBrush = SystemBrush(VbSystemColor.Highlighttext);
        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(box, ScrollBarVisibility.Hidden);
        box.ClearSelectionOnLostFocus = false;
        box.IsInactiveSelectionHighlightEnabled = false;
        box.AddHandler(PointerPressedEvent, PressBesideTheText, RoutingStrategies.Tunnel);
        // Before its binding would, so that there's a text to select in. The binding stays.
        box.SetCurrentValue(TextBox.TextProperty, Text);
        SelectIn(box);
        byHand.WatchKeys(box);
        box.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (ShiftDelete.Is(e))
                ShiftDelete.Do(box, e);
            CaretPlace.Take(box, e, multiLine: false);
        }, RoutingStrategies.Tunnel);
        byHand.WatchClipboard(box);
    }

    // Avalonia's text box ignores a press on its own border, and that's what lies above and below a line of text in the middle of it. The text
    // is given the press instead, so the caret goes down at that place along the line, as in VB6 (measured, #8140), and a drag from there selects.
    private static void PressBesideTheText(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Captured is Border && (sender as TextBox)?.FindDescendantOfType<TextPresenter>() is { } text)
            e.Pointer.Capture(text);
    }

    // vb6.exe's edit box is all of a Dropdown Combo but its border and its button, and only the button opens the list: a press on the
    // border does nothing more than bring the focus (measured, #8140).
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (IsEditable && !IsSimpleCombo && !e.Handled && editBox is { } box && e.Source is Visual source
            && (ReferenceEquals(source, this) || this.IsVisualAncestorOf(source)) && e.GetPosition(box).X < box.Bounds.Width)
        {
            e.Handled = true;
            return;
        }
        base.OnPointerPressed(e);
    }

    // The LostFocus before it may have taken the focus back since the press. Its list would stay open, and the next click only close it (measured, #9058).
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (!IsDropDownOpen && !IsKeyboardFocusWithin)
        {
            PseudoClasses.Remove(":pressed");
            e.Handled = true;
            return;
        }
        base.OnPointerReleased(e);
    }

    // A key is closing its list, which gives the focus back to the text.
    private bool closing;

    // The focus comes to the text from the box itself, and the box had it before.
    private bool keepsSelection;

    // Unlike a TextBox, a combo's edit box selects all its text each time the focus comes to it, by Tab, from code or by a click
    // (measured, docs/vb6-fidelity-oracle/a-text-boxs-selection-and-the-focus.md). Avalonia does that here too, but a press then puts the
    // caret down, so it's done again after one. In VB6 the focus never goes to a menu, so when one closes the selection is as it was.
    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        var (start, end) = (editBox?.SelectionStart ?? 0, editBox?.SelectionEnd ?? 0);
        // Asked first: the call below passes the focus on to the edit box, which an open menu then takes for the one it covers.
        // A click on its button leaves the text's selection too while it has the focus.
        // Into its open list and back it doesn't move at all in VB6 (measured, #9060). SetFocus while it has the focus does select all.
        static bool InAList(object? element) => (element as ILogical)?.FindLogicalAncestorOfType<ComboBoxItem>(includeSelf: true) is not null;
        var givenBack = keepsSelection || VBMenuBar.GivesBack(this, e.OldFocusedElement) || closing || InAList(e.Source) || InAList(e.OldFocusedElement)
            || e.NavigationMethod == NavigationMethod.Pointer && (e.OldFocusedElement as ILogical)?.FindLogicalAncestorOfType<VBComboBox>(includeSelf: true) == this;
        // The call passes the focus on to the text, which comes back here for it.
        var outer = keepsSelection;
        keepsSelection = givenBack;
        try
        {
            base.OnGotFocus(e);
        }
        finally
        {
            keepsSelection = outer;
        }
        if (editBox is not { } box)
            return;
        if (!givenBack)
        {
            AvaloniaInterop.PressOrder.Raise(this, box.SelectAll);
            return;
        }
        box.CaretIndex = start;
        (box.SelectionStart, box.SelectionEnd) = (start, end);
    }

    private void UpdateSimpleLayout()
    {
        if (editEdge is { } edit)
            edit.Height = EditHeight;
        if (listBorder is { } list)
            list.IsVisible = double.IsNaN(Height) || Height > EditHeight;
    }

    internal void UpdateEditDecorations()
    {
        if (editBox is { } box)
            Inline.SetTextDecorations(box, FontDecorationDrawing.For(AttachedProperties.GetFont(this)));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == SelectedItemProperty && IsEditable)
        {
            if (textFromSelection)
            {
                base.OnPropertyChanged(change);
                return;
            }
            // The selected item's own text goes in the box, so the guard is off while Avalonia reads it.
            var chosen = SelectedIndex;
            textFromSelection = true;
            TextSearch.SetTextBinding(this, null);
            try
            {
                base.OnPropertyChanged(change);
                // Avalonia matched that text against every item without regard to case, and selected the first match:
                // for an item whose text another shares, the wrong one. The box holds the chosen item's text already, so
                // choosing it again changes no text, and nothing is matched.
                if (SelectedIndex != chosen)
                    SelectedIndex = chosen;
            }
            finally
            {
                TextSearch.SetTextBinding(this, NoItemMatches);
                textFromSelection = false;
            }
            return;
        }
        base.OnPropertyChanged(change);
        OnDrawnPropertyChanged(change.Property);
        // The list of a box that its DropDown disables closes (measured, #9108).
        if (change.Property == IsEffectivelyEnabledProperty)
            CoerceValue(IsDropDownOpenProperty);
        if (change.Property == HeightProperty)
            UpdateSimpleLayout();
        if (change.Property == IsKeyboardFocusWithinProperty && !IsKeyboardFocusWithin)
            Letters.Forget();
        if (change.Property == TextProperty && IsEditable && !textFromSelection && !textFromCode)
            byHand.Changed();
        else if (change.Property == IsDropDownOpenProperty && change.GetNewValue<bool>())
        {
            // A Simple Combo has nothing to drop, and raises no DropDown (measured, #1603).
            if (IsSimpleCombo)
                SetCurrentValue(IsDropDownOpenProperty, false);
            else if (this is not VBDriveListBox)
                // Right after this notification, and not inside it. A handler that hides or disables the box, or gives the focus away, closes the list. The two bindings
                // between the box and its popup would then answer each other without end, and that stack overflow ends HexIDE itself (#9108).
                Dispatcher.UIThread.Post(() =>
                {
                    // Its handler may fill the list. After it the text becomes the item it begins, if any, and all of an item's text is selected
                    // (measured, #9060).
                    this.ExecuteSub(ComboBoxComponentClass.DropDownEvent);
                    TextBoxKeyEvents.AfterItsEvents(this, () =>
                    {
                        CompleteText();
                        if (SelectedIndex < 0)
                            FindPlace();
                        if (IsEditable && SelectedIndex >= 0 && IsDropDownOpen)
                            SelectText(0, VBText.Length);
                    });
                }, DispatcherPriority.Send);
        }
    }

    // An item picked with the mouse is Click, even the one already selected (measured).
    public override bool UpdateSelectionFromEvent(Control container, RoutedEventArgs eventArgs)
    {
        // Nothing happens, and the list stays open (measured, #9068).
        if (Locked)
            return false;
        if (!base.UpdateSelectionFromEvent(container, eventArgs))
            return false;
        if (eventArgs is PointerEventArgs)
        {
            chosenByKey = null;
            Picked();
        }
        return true;
    }

    private LetterSearch? letters;
    internal LetterSearch Letters => letters ??= new LetterSearch(this);

    // A Dropdown List looks for a letter or a digit as a ListBox does (measured, #9060).
    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (Locked)
        {
            e.Handled = true;
            return;
        }
        if (IsDropdownList && this is not VBDriveListBox && e.Text is { Length: 1 } typed && LetterSearch.Takes(typed[0]))
        {
            e.Handled = true;
            if (Letters.Find(typed[0], ListIndex >= 0 ? ListIndex : place.ForLetters, Sorted) is { } index)
                Choose(index);
            return;
        }
        var before = SelectedIndex;
        base.OnTextInput(e);
        if (IsDropdownList && SelectedIndex != before)
            Picked();
    }

    /// <summary>
    /// ListIndex as VB6 reads it: in an open list the item with the bar, which goes with the mouse and raises nothing by that (measured, #8908).
    /// </summary>
    internal int ListIndex => IsDropDownOpen && highlighted < ItemCount ? highlighted : SelectedIndex;

    // Once somebody or SelText has changed the text, or the list has opened, it's the first item that begins with the text, or else the first of all
    // (measured, #9060). Text = from code leaves it where it is.
    private readonly ListPlace place;

    private void FindPlace() => place.Set(ItemThatBeginsWithTheText());

    private int ItemThatBeginsWithTheText()
    {
        if (IsEditable && !string.IsNullOrEmpty(Text))
            for (var index = 0; index < ItemCount; index++)
                if (Items[index] is string item && item.StartsWith(Text, StringComparison.OrdinalIgnoreCase))
                    return index;
        return -1;
    }

    // As its list opens, or closes by a key, the text becomes the item that begins with it, whoever put it there, without a Click or a Change (measured,
    // #9060). At the closing VB6's ListIndex stays at the item from before, and F4 empties the text. Neither is copied.
    private void CompleteText()
    {
        if (!IsEditable || SelectedIndex >= 0 || ItemThatBeginsWithTheText() is not (>= 0 and var index))
            return;
        SelectedIndex = index;
        Highlight(index);
        SelectText(0, IsKeyboardFocusWithin ? VBText.Length : 0);
    }

    // What a key chose in a drive list that's open. Its Change waits until the list closes, which any key does (measured, #8908).
    private int? chosenByKey;

    /// <summary>Closes an open list as a key does: F4 chooses the item with the bar, and so does Enter, but not in a Dropdown Combo.</summary>
    internal void CloseList(Key key)
    {
        var marked = Locked ? SelectedIndex : ListIndex;
        if (key == Key.F4 || key == Key.Enter && IsDropdownList) chosenByKey = null;
        else marked = chosenByKey ?? SelectedIndex;
        closing = true;
        try
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
        }
        finally
        {
            closing = false;
        }
        CompleteText();
        // The text of an item is all selected then, wherever the caret was (measured, #9060).
        if (IsEditable && SelectedIndex >= 0)
            SelectText(0, VBText.Length);
        if (marked == SelectedIndex || marked < 0)
            return;
        SelectedIndex = marked;
        Picked();
    }

    /// <summary>The focus has gone on. A list that's still open closes, as after a Click with SetFocus. Avalonia's combo box takes the focus back when an editable one's list
    /// closes, so it can't have it meanwhile.</summary>
    internal void CloseLeftList()
    {
        if (!IsDropDownOpen || !Focusable)
            return;
        SetCurrentValue(FocusableProperty, false);
        try
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
        }
        finally
        {
            SetCurrentValue(FocusableProperty, true);
        }
    }

    // Up and Down move the selection at once, list open or closed, and raise Click when they move it. In an open list they go on from the
    // item the mouse marked, which Enter and F4 choose, but not Enter in a Dropdown Combo; Escape and Tab let it go (measured).
    // Avalonia moves only the focus in an open list, and from no selection Up selects nothing; VB6's selects the first item.
    private void TakeKey(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            // The edit box would take the arrow for itself (measured, #9060).
            if (IsEditable && !IsSimpleCombo && e.Key is Key.Down or Key.Up)
            {
                if (IsDropDownOpen)
                    CloseList(e.Key);
                else
                    SetCurrentValue(IsDropDownOpenProperty, true);
                e.Handled = true;
            }
            return;
        }
        if (ItemCount == 0)
        {
            // Avalonia opens the list on Space, and VB6 doesn't (measured, #9060).
            e.Handled |= IsDropdownList && e.Key == Key.Space;
            return;
        }
        if (IsDropDownOpen && e.Key is Key.F4 or Key.Tab)
        {
            CloseList(e.Key);
            e.Handled = true;
            // Tab goes on to the next control (measured, #9060). In the open list it would only go round among the items.
            if (e.Key == Key.Tab)
            {
                // It starts in the edit box, as without a list. From the combo box itself Shift+Tab came back to it.
                InputElement from = IsEditable && editBox is { } text ? text : this;
                from.Focus();
                // Where there's no next one, this Tab is heard by nobody, for it has closed the list (measured, #9060).
                HeldKey.Go(this, new KeyEventArgs { KeyModifiers = e.KeyModifiers, KeyDeviceType = e.KeyDeviceType, Source = from }, Key.Tab);
            }
            return;
        }
        // A page is the rows shown less one, and with nothing chosen it starts at the first item. In a Dropdown List, which has no text to move in, every
        // arrow and Home and End choose an item, and Space only when none is chosen. Shift and Ctrl change nothing (measured, #9060).
        var last = ItemCount - 1;
        var at = ListIndex >= 0 ? ListIndex : place.Now;
        int? chosen = e.Key switch
        {
            Key.Up or Key.Down when ListIndex < 0 => at,
            Key.Up => at - 1,
            Key.Down => at + 1,
            Key.PageUp => at - (RowsInList() - 1),
            Key.PageDown => at + (RowsInList() - 1),
            Key.Left or Key.Right when IsDropdownList && ListIndex < 0 => at,
            Key.Left when IsDropdownList => at - 1,
            Key.Right when IsDropdownList => at + 1,
            Key.Home when IsDropdownList => 0,
            Key.End when IsDropdownList => last,
            Key.Space when IsDropdownList => at,
            _ => null,
        };
        if (chosen is not { } index)
            return;
        e.Handled = true;
        if (Locked)
            return;
        index = Math.Clamp(index, 0, last);
        if (index == ListIndex)
            return;
        Letters.Forget();
        Choose(index);
    }

    // A key has chosen the item at index.
    private void Choose(int index)
    {
        if (IsDropDownOpen && this is VBDriveListBox)
            chosenByKey = index;
        else
            SelectedIndex = index;
        Highlight(index);
        if (IsDropDownOpen)
            ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
        Picked();
    }

    // The part of a notch that the wheel has turned since the last whole one.
    private double wheel;

    // A notch over a closed combo box, whether it has the focus or not, is a Down or an Up, with its KeyDown and Click but no KeyUp (measured, #9070). Avalonia moves on a
    // Dropdown List without a Click, so the program never heard of it.
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (IsDropDownOpen || IsSimpleCombo || this is VBDriveListBox)
        {
            base.OnPointerWheelChanged(e);
            return;
        }
        if (e.Handled)
            return;
        e.Handled = true;
        if (Locked)
            return;
        wheel -= e.Delta.Y;
        var notches = (int)wheel;
        wheel -= notches;
        InputElement target = IsEditable && editBox is { } box ? box : this;
        for (var notch = 0; notch < Math.Abs(notches); notch++)
            target.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = notches > 0 ? Key.Down : Key.Up, Source = target });
        LetterOfKey.Forget();
    }

    // A choice, by a key, the mouse or the wheel. Click sees the item's text with the caret at 0 (measured, #9060). All of it is selected after that, so a
    // key typed next replaces it.
    private void Picked()
    {
        if (this is VBDriveListBox)
            return;
        if (IsEditable)
            SelectText(0, 0);
        if (textBeforePick is null)
        {
            this.ExecuteSub(ComponentBaseClass.ClickEvent);
            SelectAllAfterwards();
        }
        else
            // Behind the focus events the press is still holding (#7948).
            AvaloniaInterop.PressOrder.Raise(this, () =>
            {
                this.ExecuteSubIf(ComponentBaseClass.ClickEvent, () =>
                {
                    textBeforePick = null;
                    return true;
                });
                SelectAllAfterwards();
            });
    }

    private void SelectAllAfterwards()
    {
        if (IsEditable && IsKeyboardFocusWithin)
            TextBoxKeyEvents.AfterItsEvents(this, () => editBox?.SelectAll());
    }

    /// <summary><c>ListIndex = n</c> from code: Click when it moves the selection, and none when it doesn't (measured).</summary>
    internal void SetListIndexFromCode(int index)
    {
        if (index == ListIndex)
            return;
        SelectedIndex = index;
        // All of it is selected while the combo box has the focus, as after a pick by hand (measured, #9028).
        if (IsEditable)
            SelectText(0, IsKeyboardFocusWithin ? VBText.Length : 0);
        Highlight(index);
        if (IsSimpleCombo)
            // Once the list has its rows, which it hasn't while the form loads.
            Avalonia.Threading.Dispatcher.UIThread.Post(ShowTheChosenFirst, Avalonia.Threading.DispatcherPriority.Loaded);
        this.ExecuteSub(ComponentBaseClass.ClickEvent);
    }

    /// <summary>
    /// <c>Text = s</c> on a Dropdown Combo or a Simple Combo: nothing when <paramref name="text"/> is its Text already,
    /// compared exactly. Otherwise the edit box takes it, the selection clears, even when it is an item's text, and Change
    /// is raised, once (measured).
    /// </summary>
    public void SetTextFromCode(string text)
    {
        if (string.Equals(Text ?? "", text, StringComparison.Ordinal))
            return;
        PutText(text, 0);
        this.ExecuteSub(TextBoxComponentClass.ChangeEvent);
    }

    // An indexed List edit or a refused ListIndex drops the unselected edit text silently (#9203).
    internal void ClearUnselectedText()
    {
        if (IsEditable && !IsDropDownOpen && SelectedIndex < 0 && VBText.Length > 0)
            PutText("", 0);
    }

    // Clear empties the list and edit box without Change or Click, even with no selection (measured, #7931).
    internal void ClearFromCode()
    {
        var wasFromCode = textFromCode;
        textFromCode = true;
        try
        {
            Items.Clear();
            if (IsEditable && !string.IsNullOrEmpty(Text))
                SetCurrentValue(TextProperty, string.Empty);
        }
        finally
        {
            textFromCode = wasFromCode;
        }
    }

    // VB6's own description for this 383, not the standard "Property Set can't be used with a read-only property".
    private static readonly VBStandardError TextIsReadOnly = new(383, "'Text' property is read-only");

    /// <summary>
    /// <c>Text = s</c> on a Dropdown List: it selects the first item whose whole text is <paramref name="text"/>, without
    /// regard to case, and raises Click every time, even when that item is selected already. With no such item it is 383,
    /// and nothing changes (measured).
    /// </summary>
    internal void SetListTextFromCode(string text)
    {
        var index = -1;
        for (var i = 0; i < ItemCount && index < 0; i++)
            if (string.Equals(Items[i] as string, text, StringComparison.OrdinalIgnoreCase))
                index = i;
        if (index < 0)
            throw new VBRunTimeException(TextIsReadOnly);
        SelectedIndex = index;
        this.ExecuteSub(ComponentBaseClass.ClickEvent);
    }
}
