using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Dialogs;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBDTPicker
{
    private const int NoField = -2, BoxField = -1;
    private const int FirstKeyYear = 1753, FirstTypedYear = 1601, LastYear = 9999;
    private static readonly TimeSpan DigitInterval = TimeSpan.FromSeconds(2);

    private readonly LibraryControlKeyEvents keys;
    private TopLevel? inputRoot;
    private IPointer? fieldPress;
    private int selectedField = NoField;
    private bool selectedOnEntry;
    private string pendingDigits = "";
    private long lastDigit;
    private IDisposable? digitTimer;
    private int inputGeneration;

    private VBWindowContext? FormContext => this.FindLogicalAncestorOfType<IFormView>()?.Context;
    internal bool AcceptsPickerInput => inputRoot is not null && IsEffectivelyEnabled && IsEffectivelyVisible
        && FormContext is not { Unloaded: true } and not { Events.IsClosed: true }
        && !MessageBoxFormHold.IsInputHeld(this);
    internal int InputGeneration => inputGeneration;
    private bool InputPaused => FormContext?.Interpreter?.DebugController?.State == DebugState.Paused;
    internal bool OwnsReturnKey => CalendarOpen || pendingDigits.Length != 0;
    private bool Spins => upDown || format == 2;
    private VBFont FieldFont => AttachedProperties.GetFont(this) ?? VBFont.Default;
    // The fields stand where VB6's letters put them. Where the drawn font has them wider, they stand closer (LetterFit).
    private double FieldWidth(string text) => text.Length == 0 ? 0 : Math.Ceiling(CaptionWidths.Of(FieldFont, text));
    private IReadOnlyList<TextField> Fields() => TextFields(VbLocale.Current, FieldWidth);

    private static void AttachInput()
    {
        FocusableProperty.OverrideDefaultValue<VBDTPicker>(true);
        FocusAdornerProperty.OverrideDefaultValue<VBDTPicker>(null);
        AttachedEvents.AttachFocusEvents<VBDTPicker>();
        AttachedEvents.AttachMouse<VBDTPicker>(AttachedEvents.DblClick.InPlaceOfMouseDown,
            raiseDoubleClick: true, suppressSecondMouseUp: true, mouseMove: true);
        AttachedEvents.AttachClick<VBDTPicker>();
        PointerPressedEvent.AddClassHandler<VBDTPicker>((picker, e) => picker.SelectByPress(e), handledEventsToo: true);
        PointerReleasedEvent.AddClassHandler<VBDTPicker>((picker, e) =>
        {
            if (picker.fieldPress == e.Pointer)
                e.Pointer.Capture(null);
        }, handledEventsToo: true);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        inputRoot = TopLevel.GetTopLevel(this);
        inputRoot?.AddHandler(PointerPressedEvent, RootPressed, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        inputRoot?.RemoveHandler(PointerPressedEvent, RootPressed);
        inputRoot = null;
        CancelInput();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled
            || change.Property == IsVisibleProperty && !IsVisible)
            CancelInput();
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        SelectOnEntry();
        InvalidateVisual();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        if (pendingDigits.Length != 0)
            keys.Dispatch(_ => CommitDigits().AsTask());
        InvalidateVisual();
    }

    // The OCX recreates its window for a change to these styles (#1094, real input).
    private void StyleChanged(bool resetSelection)
    {
        CancelInput();
        if (resetSelection)
        {
            selectedOnEntry = false;
            selectedField = NoField;
        }
        if (!IsFocused || !AcceptsPickerInput)
            return;
        SelectOnEntry();
        var generation = inputGeneration;
        this.ExecuteSub(ComponentBaseClass.LostFocusEvent);
        this.ExecuteSubIf(ComponentBaseClass.GotFocusEvent, () => IsFocused && CanContinue(generation));
    }

    private void SelectOnEntry()
    {
        if (selectedOnEntry)
            return;
        selectedOnEntry = true;
        if (checkBox)
        {
            selectedField = BoxField;
            return;
        }
        var fields = Fields();
        var wanted = format == 2 ? FieldKind.Hour24 : FieldKind.Day;
        for (var i = 0; i < fields.Count; i++)
            if (fields[i].Kind == wanted || format == 2 && fields[i].Kind == FieldKind.Hour12)
            {
                selectedField = i;
                return;
            }
    }

    private void SelectByPress(PointerPressedEventArgs e)
    {
        if (fieldPress != e.Pointer || !ReferenceEquals(e.Source, this) || AttachedEvents.IsSecondPress(this)
            || e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
            return;
        var point = e.GetPosition(this);
        PressOrder.Raise(this, () => keys.Dispatch(_ =>
        {
            if (!AcceptsPickerInput)
                return Task.CompletedTask;
            if (checkBox && new Rect(BoxInset, BoxInset, BoxSize, BoxSize).ContainsExclusive(point))
            {
                ClearDigits();
                isNull = !isNull;
                return ChangedByInput().AsTask();
            }
            if (isNull)
                return Task.CompletedTask;
            var fields = Fields();
            for (var i = fields.Count - 1; i >= 0; i--)
                if (fields[i].Kind != FieldKind.Literal && fields[i].Left <= point.X)
                {
                    if (selectedField != i)
                    {
                        ClearDigits();
                        Select(i);
                    }
                    break;
                }
            return Task.CompletedTask;
        }));
    }

    private void RootPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled || !ReferenceEquals(e.Source, this) || !AcceptsPickerInput || !FocusMoves.MayPress(this, e))
            return;
        var point = e.GetCurrentPoint(this);
        if (point.Properties.PointerUpdateKind is not (PointerUpdateKind.LeftButtonPressed
            or PointerUpdateKind.RightButtonPressed or PointerUpdateKind.MiddleButtonPressed))
            return;
        if (point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed && ButtonBounds().ContainsExclusive(point.Position))
        {
            e.Handled = true;
            var generation = inputGeneration;
            if (!Spins)
                AttachedEvents.RaiseMouse(this, e, ComponentBaseClass.MouseDownEvent);
            var down = point.Position.Y >= Edge + Math.Ceiling(ButtonBounds().Height / 2);
            keys.Dispatch(async _ =>
            {
                if (!CanContinue(generation))
                    return;
                Focus(NavigationMethod.Pointer);
                if (!CanContinue(generation) || isNull)
                    return;
                if (Spins)
                {
                    await CommitDigits();
                    if (CanContinue(generation))
                        await Step(down ? Key.Down : Key.Up);
                }
                else
                    await OpenCalendar();
            });
            return;
        }
        fieldPress = e.Pointer;
        e.Pointer.Capture(this);
    }

    // The dropdown button raises MouseDown explicitly; its release and both spin button events stay off the picker.
    internal bool HasFieldPress(PointerEventArgs e) => fieldPress == e.Pointer && AcceptsPickerInput;

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        fieldPress = null;
    }

    private void CancelInput()
    {
        inputGeneration++;
        ClearDigits();
        CloseCalendar();
        var pointer = fieldPress;
        fieldPress = null;
        pointer?.Capture(null);
    }

    void IHeldControl.LetGo() => CancelInput();

    private bool CanContinue(int generation) => generation == inputGeneration && AcceptsPickerInput;

    private async ValueTask MoveFromKey(Key key, KeyModifiers modifiers)
    {
        if (!AcceptsPickerInput || isNull)
            return;
        if (!Spins && (key == Key.F4 && modifiers == KeyModifiers.None
                       || key == Key.Down && modifiers == KeyModifiers.Alt))
        {
            await OpenCalendar();
            return;
        }
        if (modifiers != KeyModifiers.None)
            return;
        var generation = inputGeneration;
        switch (key)
        {
            case Key.F6:
                await CommitDigits();
                break;
            case Key.Left or Key.Right:
                await CommitDigits();
                if (CanContinue(generation))
                    MoveSelection(key == Key.Right ? 1 : -1);
                break;
            case Key.Up or Key.Down or Key.Home or Key.End or Key.Add or Key.Subtract:
                await CommitDigits();
                if (CanContinue(generation))
                    await Step(key);
                break;
        }
    }

    private void MoveSelection(int direction)
    {
        var fields = Fields();
        var first = checkBox ? BoxField : 0;
        var next = selectedField == NoField ? (direction < 0 ? fields.Count : first - 1) : selectedField;
        for (var i = first; i < fields.Count; i++)
        {
            next += direction;
            if (next >= fields.Count) next = first;
            if (next < first) next = fields.Count - 1;
            if (next == BoxField || fields[next].Kind != FieldKind.Literal)
            {
                Select(next);
                return;
            }
        }
    }

    private void Select(int field)
    {
        selectedField = field;
        selectedOnEntry = true;
        InvalidateVisual();
    }

    private FieldKind SelectedKind()
    {
        if (selectedField < 0)
            return FieldKind.Literal;
        var fields = Fields();
        return selectedField < fields.Count ? fields[selectedField].Kind : FieldKind.Literal;
    }

    private async ValueTask Step(Key key)
    {
        if (isNull)
            return;
        var kind = SelectedKind();
        if (Limits(kind) is not { } limits)
            return;
        var (value, first, last) = limits;
        var next = key switch
        {
            Key.Home => first,
            Key.End => last,
            Key.Up or Key.Add => kind == FieldKind.AmPm ? (value + 12) % 24 : value >= last ? first : value + 1,
            _ => kind == FieldKind.AmPm ? (value + 12) % 24 : value <= first ? last : value - 1,
        };
        await SetFromInput(WithPart(kind, next), clamp: true);
    }

    private (int Value, int First, int Last)? Limits(FieldKind kind) => kind switch
    {
        FieldKind.Day or FieldKind.Weekday => (current.Day, 1, DateTime.DaysInMonth(current.Year, current.Month)),
        FieldKind.Month => (current.Month, 1, 12),
        FieldKind.Year => (current.Year, FirstKeyYear, LastYear),
        FieldKind.Hour12 or FieldKind.Hour24 or FieldKind.AmPm => (current.Hour, 0, 23),
        FieldKind.Minute => (current.Minute, 0, 59),
        FieldKind.Second => (current.Second, 0, 59),
        _ => null,
    };

    private DateTime WithPart(FieldKind kind, int number)
    {
        var year = kind == FieldKind.Year ? number : current.Year;
        var month = kind == FieldKind.Month ? number : current.Month;
        var day = kind is FieldKind.Day or FieldKind.Weekday ? number : Math.Min(current.Day, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, day,
            kind is FieldKind.Hour12 or FieldKind.Hour24 or FieldKind.AmPm ? number : current.Hour,
            kind == FieldKind.Minute ? number : current.Minute,
            kind == FieldKind.Second ? number : current.Second).AddTicks(current.Ticks % TimeSpan.TicksPerSecond);
    }

    internal async ValueTask TypeFromKey(int character, long timestamp, Key key)
    {
        if (!AcceptsPickerInput)
            return;
        if (character == ' ' && checkBox && (isNull || selectedField == BoxField))
        {
            isNull = !isNull;
            await ChangedByInput();
        }
        if (isNull)
            return;
        var kind = SelectedKind();
        switch (character)
        {
            case >= '0' and <= '9' when kind is not (FieldKind.Literal or FieldKind.AmPm):
                AddDigit((char)character, kind, timestamp);
                break;
            case '\r':
                await CommitDigits();
                break;
            case 27:
                ClearDigits();
                break;
            case '/' or '.' or '-' or ',' when key != Key.Subtract && pendingDigits.Length != 0:
                var generation = inputGeneration;
                await CommitDigits();
                if (CanContinue(generation))
                    MoveSelection(1);
                break;
            case 'P' or 'p' or 'A' or 'a' when kind == FieldKind.AmPm:
                await SetFromInput(WithPart(kind, current.Hour % 12 + (character is 'P' or 'p' ? 12 : 0)), clamp: true);
                break;
        }
    }

    private void AddDigit(char digit, FieldKind kind, long timestamp)
    {
        if (pendingDigits.Length >= (kind == FieldKind.Year ? 4 : 2))
            return;
        pendingDigits += digit;
        lastDigit = timestamp;
        InvalidateVisual();
        digitTimer?.Dispose();
        digitTimer = DispatcherTimer.Run(DigitsDue, DigitInterval);
    }

    private bool DigitsDue()
    {
        if (InputPaused)
            return true;
        digitTimer = null;
        var timestamp = lastDigit;
        keys.Dispatch(async _ =>
        {
            if (AcceptsPickerInput && lastDigit == timestamp && !InputPaused)
                await CommitDigits();
        });
        return false;
    }

    private void ClearDigits()
    {
        digitTimer?.Dispose();
        digitTimer = null;
        lastDigit = 0;
        if (pendingDigits.Length == 0)
            return;
        pendingDigits = "";
        InvalidateVisual();
    }

    private async ValueTask CommitDigits()
    {
        if (pendingDigits.Length == 0)
            return;
        var digits = pendingDigits;
        ClearDigits();
        if (isNull || !AcceptsPickerInput)
            return;
        var kind = SelectedKind();
        if (Limits(kind) is not { } limits)
            return;
        var value = int.Parse(digits, CultureInfo.InvariantCulture);
        if (kind == FieldKind.Year)
        {
            if (digits.Length == 3) return;
            // The measured Windows pivot is 2049 (#1094), including for one-digit years.
            if (digits.Length < 3)
                value = new GregorianCalendar { TwoDigitYearMax = 2049 }.ToFourDigitYear(value);
            if (value < FirstTypedYear) return;
        }
        else if (value < limits.First || value > limits.Last)
            return;
        if (kind == FieldKind.Hour12 && value < 12 && current.Hour >= 13)
            value += 12;
        await SetFromInput(WithPart(kind, value), clamp: false);
    }

    private async ValueTask SetFromInput(DateTime next, bool clamp)
    {
        if (!clamp && (next < min || next > max))
            return;
        if (next < min)
            (current, savedCurrent) = (min, savedMin);
        else if (next > max)
            (current, savedCurrent) = (max, savedMax);
        else if (next != current)
            (current, savedCurrent) = (next, null);
        await ChangedByInput();
    }

    private ValueTask ChangedByInput()
    {
        InvalidateVisual();
        return RaiseInputEvent(DTPickerComponentClass.ChangeEvent);
    }

    private async ValueTask RaiseInputEvent(EventClass @event)
    {
        this.ExecuteSub(@event);
        if (this.FindLogicalAncestorOfType<IModuleExecutionRoot>()?.Events is { } pump)
            await pump.WaitForRaised();
    }
}
