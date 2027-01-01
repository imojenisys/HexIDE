using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

// Measured in #1088 and #2373; captions use the host font and visuals use the host theme.
public sealed class VBToolbar : UserControl, ICSharpPropertyBag, IVBContainerControl, IHoldsTags
{
    IEnumerable<InBoxTag> IHoldsTags.Tags => Buttons.Tags;

    protected override Type StyleKeyOverride => typeof(UserControl);

    // The buttons sit along the bar's top. A bar at Align 3 or 4 is taller than its row (#7378), and a stretched strip of
    // fixed height would be centred in it; at Align 1 and 2 the bar is the row's height, so this changes nothing there.
    private readonly Canvas strip = new() { VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
    internal Canvas? ChildHost { get; private set; }
    Canvas? IVBContainerControl.ChildHost => ChildHost;

    internal void HostControls(Canvas host)
    {
        ChildHost = host;
        VBEnabled.SetOwner(host, this);
        Content = null;
        Content = new Grid { Children = { strip, host } };
    }

    internal Canvas CreateRuntimeHost()
    {
        var host = new Canvas { ClipToBounds = true };
        KeyboardNavigation.SetTabNavigation(host, KeyboardNavigationMode.Continue);
        HostControls(host);
        return host;
    }

    private Control? focusBeforeHide;

    // th1 (#7309): the hidden bar relinquishes focus, and showing it again lets the held control regain it.
    // th1 had no control outside the bar. Where the focus goes when one can take it isn't measured: here it goes to the
    // first tab stop, inferred from the control a shown form focuses (the-control-a-shown-form-focuses.md).
    internal void SetVisible(bool visible)
    {
        if (IsVisible == visible)
            return;
        var form = ChildHost is null ? null : RuntimePaint.Form(this) as VBFormRuntime;
        var program = form?.Context.Program;
        if (!visible)
            focusBeforeHide = form is { IsShown: true } && program?.ActiveControl is { } active
                && this.IsLogicalAncestorOf(active) ? active : null;
        IsVisible = visible;
        if (form is null || focusBeforeHide is not { } previous)
            return;
        if (!visible)
            form.MoveFocusFromHiddenToolbar(previous);
        else
        {
            focusBeforeHide = null;
            if (program is { ActiveControl: null } && ReferenceEquals(program.ActiveForm, form.Context.FormInstance))
                previous.Focus();
        }
    }

    public VBToolbar()
    {
        Content = strip;
        Background = VBColor.FromSystemColor(VbSystemColor.Btnface).ToBrush();
        AddHandler(PointerPressedEvent, Press, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, Release, RoutingStrategies.Tunnel);
        Styles.Add(new Style(x => x.Is<Button>().Class("flat").Not(y => y.Class(":pointerover")).Not(y => y.Class(":checked")).Not(y => y.Class(":pressed")))
        {
            Setters = { new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent) }
        });
        Styles.Add(new Style(x => x.Is<Button>().Class("flat").Class("normalImages").Class(":pointerover")
            .Not(y => y.Class(":checked")).Not(y => y.Class(":pressed")))
        {
            Setters = { new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent) }
        });
    }

    private readonly Dictionary<Control, ToolbarItem> targets = [];
    private bool suppressRelease;
    // The place among the buttons of the one that the left button went down on.
    private int pressedPlace = -1;
    private bool secondBackgroundPress;

    private (ToolbarItem? Item, bool Arrow) Target(PointerEventArgs e, Visual? source)
    {
        for (var visual = source; visual is not null && visual != this; visual = visual.GetVisualParent())
            if (visual is Control control && targets.TryGetValue(control, out var target))
            {
                target.TryGetProperty("Style", out var kind);
                // VB6's dropdown arrow strip is 13 px wide and spans the button's height (#2328).
                var arrow = Convert.ToInt64(kind.Value) == 5 &&
                    e.GetPosition(control).X >= control.Bounds.Width - 13;
                return (target, arrow);
            }
        return (null, false);
    }

    private void ItemEvent(EventClass kind, ToolbarItem item, Func<bool>? when = null)
    {
        ControlEvents.Raise(this, kind.Name, () => [new Vb6Value(item)], when: when);
    }

    private void Activate(ToolbarItem? item)
    {
        if (item is null) return;
        // Apply the value at the event's turn, after the preceding Click handler.
        ItemEvent(ToolbarComponentClass.ButtonClickEvent, item, () =>
        {
            item.TryGetProperty("Enabled", out var enabled);
            item.TryGetProperty("Style", out var kind);
            item.TryGetProperty("Value", out var value);
            var style = Convert.ToInt64(kind.Value);
            if (!(bool)enabled.Value! || style is 3 or 4 || style == 2 && Convert.ToInt64(value.Value) == 1) return false;
            if (style is 1 or 2) item.TrySetProperty("Value", new Vb6Value(style == 2 || Convert.ToInt64(value.Value) == 0 ? 1L : 0L));
            return true;
        });
    }

    private void Press(object? sender, PointerPressedEventArgs e)
    {
        if (ChildHost is not null && !AttachedEvents.OwnsThePointerEvent(this, e.Source)) return;
        if (AttachedEvents.IsPressHeld(this)) return;
        var (item, arrow) = Target(e, e.Source as Visual);
        var left = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed;
        var second = left && e.ClickCount % 2 == 0;
        secondBackgroundPress = second && item is null;
        suppressRelease = left && (arrow || second && item is not null);
        pressedPlace = left && item is not null ? Buttons.Items.IndexOf(item) : -1;
        e.Handled = suppressRelease || secondBackgroundPress;
        if (second)
        {
            if (secondBackgroundPress) this.ExecuteSub(ComponentBaseClass.DblClickEvent);
            else Activate(item);
            return;
        }
        AttachedEvents.RaiseMouse(this, e, ComponentBaseClass.MouseDownEvent);
        if (!left || !arrow || item is null) return;
        ItemEvent(ToolbarComponentClass.ButtonDropDownEvent, item);
        // The handler can fill the menu, or take the button away (#9108).
        ControlTurns.Raise(this, () =>
        {
            if (targets.FirstOrDefault(t => t.Value == item).Key is { } anchor) OpenMenu(item, anchor);
            return ValueTask.CompletedTask;
        });
    }

    private void OpenMenu(ToolbarItem item, Control anchor)
    {
        item.TryGetProperty("ButtonMenus", out var menus);
        var flyout = new MenuFlyout();
        foreach (var menu in ((ToolbarItems)menus.Value!).Items)
        {
            if (!menu.IsVisible) continue;
            menu.TryGetProperty("Text", out var text);
            menu.TryGetProperty("Enabled", out var enabled);
            var entry = new MenuItem { Header = text.Value, IsEnabled = (bool)enabled.Value! };
            entry.Click += (_, _) => ItemEvent(ToolbarComponentClass.ButtonMenuClickEvent, menu);
            flyout.Items.Add(entry);
        }
        FlyoutBase.SetAttachedFlyout(anchor, flyout);
        flyout.ShowAt(anchor);
    }

    private void Release(object? sender, PointerReleasedEventArgs e)
    {
        if (ChildHost is not null && !AttachedEvents.OwnsThePointerEvent(this, e.Source)) return;
        var (pressed, background) = (pressedPlace, secondBackgroundPress);
        (pressedPlace, secondBackgroundPress) = (-1, false);
        e.Handled = suppressRelease;
        if (suppressRelease) { suppressRelease = false; return; }
        if (AttachedEvents.IsPressHeld(this)) return;
        // A bar that the MouseDown has hidden raises MouseUp and Click, and one that it has disabled neither. The button's click comes from both (measured, #9108). Nothing
        // hidden or disabled is found under the pointer, so its place counts.
        var disabled = !IsEffectivelyEnabled;
        var unseen = disabled || !IsEffectivelyVisible;
        var hit = AttachedEvents.ReleaseTarget(this, e);
        var overBar = !disabled && (unseen ? new Rect(Bounds.Size).Contains(e.GetPosition(this)) : AttachedEvents.OwnsThePointerEvent(this, hit));
        var over = unseen ? targets.FirstOrDefault(t => new Rect(t.Key.Bounds.Size).Contains(e.GetPosition(t.Key))).Value
            : overBar ? Target(e, hit as Visual).Item : null;
        // Off the button and back on it is a whole click, and let go on another button it's none (measured, #9302).
        var place = e.InitialPressMouseButton == MouseButton.Left && over is not null && Buttons.Items.IndexOf(over) == pressed ? pressed : -1;
        if (!disabled)
            AttachedEvents.RaiseMouse(this, e, ComponentBaseClass.MouseUpEvent);
        // The button at that place once MouseUp is through, whatever the handlers have done to the bar: they can disable it, or take buttons away (measured, #9108).
        ToolbarItem? chosen = null;
        ControlTurns.Raise(this, () =>
        {
            chosen = Buttons.Items.ElementAtOrDefault(place);
            return ValueTask.CompletedTask;
        });
        if ((overBar || !disabled && e.InitialPressMouseButton == MouseButton.Middle) && !background)
            this.ExecuteSub(ComponentBaseClass.ClickEvent);
        ControlTurns.Raise(this, () =>
        {
            if (chosen is not null && Buttons.Items.Contains(chosen)) Activate(chosen);
            RefreshButtons();
            return ControlTurns.HandlersDone(this);
        });
    }

    internal void InvalidateImages()
    {
        foreach (var image in strip.GetVisualDescendants().OfType<ToolbarImage>()) image.InvalidateVisual();
    }

    internal void RefreshButtons()
    {
        UpdateButtonSize();
        WrapsButtons = Buttons.Items.Count != 0 && lastHeight > ButtonHeight + HeightPadding;
        if (WrapsButtons && assignedAlign != 0)
            loadedUnalignedHeight = null;
        strip.Children.Clear();
        targets.Clear();
        foreach (var item in Buttons.Items)
        {
            if (!item.IsVisible) continue;
            item.TryGetProperty("Style", out var kind);
            item.TryGetProperty("Caption", out var caption);
            item.TryGetProperty("Value", out var value);
            item.TryGetProperty("Enabled", out var enabled);
            item.TryGetProperty("ToolTipText", out var tip);
            var displayCaption = DisplayCaption((string)caption.WithoutOddBytes("VBToolbar text use").Value!);
            object captionContent = displayCaption.Contains('&')
                ? new AccessText { Text = displayCaption.Replace("_", "__").Replace("&", "_"), ShowAccessKey = true }
                : displayCaption;
            ToolbarImage? disabledImage = null;
            Control visual;
            switch (Convert.ToInt64(kind.Value))
            {
                case 3:
                    visual = new Border { Child = new Border { Width = 1, Background = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center } };
                    break;
                case 4:
                    visual = new Border { Width = Math.Max(0, item.LayoutWidth / 15) };
                    break;
                case 1: case 2:
                    visual = new ToggleButton { Content = captionContent, IsChecked = Convert.ToInt64(value.Value) == 1 };
                    break;
                case 5:
                    var face = new StackPanel { Orientation = Orientation.Horizontal };
                    face.Children.Add(captionContent as Control ?? new TextBlock { Text = displayCaption });
                    var arrow = new TextBlock { Text = "▾" };
                    face.Children.Add(arrow);
                    visual = Convert.ToInt64(value.Value) == 1
                        ? new ToggleButton { Content = face, IsChecked = true }
                        : new Button { Content = face };
                    break;
                default:
                    visual = Convert.ToInt64(value.Value) == 1
                        ? new ToggleButton { Content = captionContent, IsChecked = true }
                        : new Button { Content = captionContent };
                    break;
            }
            if (ImageList is not null && visual is Button imageButton)
            {
                var captionVisual = imageButton.Content as Control ?? new TextBlock { Text = displayCaption };
                // Released before the face takes it: replacing the content afterwards would leave the caption in the
                // face with no logical parent, which Avalonia refuses once the bar is in a shown form.
                imageButton.Content = null;
                var face = new Canvas();
                face.SetValue(TextElement.FontFamilyProperty, FontFamily);
                face.SetValue(TextElement.FontSizeProperty, FontSize);
                if (Flat && HotImageList is null) imageButton.Classes.Add("normalImages");
                var image = new ToolbarImage(this, item, imageButton);
                face.Children.Add(image);
                face.Children.Add(captionVisual);
                image.Width = imageButton.Width = Math.Max(0, item.LayoutWidth / 15);
                image.Height = ButtonHeight / 15;
                face.Width = image.Width;
                face.Height = image.Height;
                captionVisual.Measure(Size.Infinity);
                Canvas.SetLeft(captionVisual, TextBelow ? (face.Width - captionVisual.DesiredSize.Width) / 2 : face.Width - captionVisual.DesiredSize.Width - 4);
                Canvas.SetTop(captionVisual, TextBelow ? ImageList.ImageHeight + 7 : (face.Height - captionVisual.DesiredSize.Height) / 2);
                if (!(bool)enabled.Value! && image.SelectedPicture() is not null)
                {
                    // Keep the caption under the disabled theme; its image must not inherit Button opacity.
                    face.Children.Remove(image);
                    image.IsHitTestVisible = false;
                    disabledImage = image;
                }
                imageButton.Content = face;
                imageButton.PointerEntered += (_, _) => image.InvalidateVisual();
                imageButton.PointerExited += (_, _) => image.InvalidateVisual();
                imageButton.PropertyChanged += (_, change) =>
                {
                    if (change.Property == Button.IsPressedProperty || change.Property == ToggleButton.IsCheckedProperty)
                        image.InvalidateVisual();
                };
            }
            visual.Width = Math.Max(0, item.LayoutWidth / 15);
            visual.Height = ButtonHeight / 15;
            Canvas.SetLeft(visual, Buttons.Left(item) / 15);
            Canvas.SetTop(visual, Buttons.Top(item) / 15);
            if (visual is Button button)
            {
                // A Toolbar never takes the focus, so ActiveControl in ButtonClick is still the control being worked in (measured).
                button.Focusable = false;
                button.Padding = new Thickness(0);
                button.MinWidth = 0;
                button.MinHeight = 0;
            }
            visual.IsEnabled = (bool)enabled.Value!;
            if (style == 1) visual.Classes.Add("flat");
            if (showTips && (string)tip.WithoutOddBytes("VBToolbar text use").Value! != "") ToolTip.SetTip(visual, tip.WithoutOddBytes("VBToolbar text use").Value);
            targets[visual] = item;
            strip.Children.Add(visual);
            if (disabledImage is not null)
            {
                Canvas.SetLeft(disabledImage, Buttons.Left(item) / 15);
                Canvas.SetTop(disabledImage, Buttons.Top(item) / 15);
                strip.Children.Add(disabledImage);
            }
        }
        SizeStrip();
    }

    private void SizeStrip()
    {
        if (HasHadButtons || emptyHeight.HasValue || loadedUnalignedHeight.HasValue)
        {
            strip.Height = LayoutHeight / 15;
            if (!KeepsLoadedGeometry && !IsRuntimeSideAligned)
                Height = strip.Height;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WidthProperty || change.Property == FontFamilyProperty || change.Property == FontSizeProperty)
            RefreshButtons();
    }

    private long appearance, borderStyle, style, textAlignment, mousePointer, oleDropMode;
    private bool allowCustomize = true, showTips = true, wrappable = true;
    private bool resizedAfterShow;
    private string helpFile = "";
    internal VBImageList? ImageList;
    internal VBImageList? HotImageList, DisabledImageList;
    internal string? SavedImageListName;
    internal bool UnresolvedSavedImageList;
    internal bool SavedAlternateImageList;
    private ToolbarItems? buttons;
    // #7400 measured a bar as its .frm saved it, with no images and its buttons in one row.
    // #8371 and #9011 measured live settings, buttons and ImageList bindings.
    internal bool CanCloneArrayTemplate => !HasAssignedAlign && !SavedAlternateImageList && !UnresolvedSavedImageList
        && (SavedImageListName is null || ImageList is not null)
        && (ImageList is not null || Buttons.Items.All(item => item.Image == new Vb6Value(0)))
        && !WrapsButtons && Math.Abs(Height * 15 - LayoutHeight) < 0.5;

    internal void CopyTo(VBToolbar element)
    {
        element.LoadedAlign = LoadedAlign;
        (element.appearance, element.borderStyle, element.style, element.textAlignment, element.mousePointer, element.oleDropMode) =
            (appearance, borderStyle, style, textAlignment, mousePointer, oleDropMode);
        (element.allowCustomize, element.showTips, element.wrappable, element.helpFile) =
            (allowCustomize, showTips, wrappable, helpFile);
        (element.placedUnaligned, element.sizedUnaligned, element.loadedUnalignedHeight) =
            (placedUnaligned, sizedUnaligned, loadedUnalignedHeight);
        (element.SavedButtonHeight, element.emptyHeight, element.lastHeight, element.HasHadButtons) =
            (SavedButtonHeight, emptyHeight, lastHeight, HasHadButtons);
        (element.buttonWidth, element.buttonHeight) = (buttonWidth, buttonHeight);
        (element.loadedFlatEmptyButtonHeight, element.unmeasuredEmptyHeight) = (loadedFlatEmptyButtonHeight, unmeasuredEmptyHeight);
        (element.ImageList, element.HotImageList, element.DisabledImageList) = (ImageList, HotImageList, DisabledImageList);
        foreach (var list in new[] { ImageList, HotImageList, DisabledImageList }.OfType<VBImageList>().Distinct())
            list.BoundToolbars.Add(new WeakReference<VBToolbar>(element));
        Buttons.CopyTo(element.Buttons);
        element.Width = Width;
        element.RefreshButtons();
    }

    internal void DetachImageLists()
    {
        foreach (var list in new[] { ImageList, HotImageList, DisabledImageList })
            list?.BoundToolbars.RemoveAll(reference => !reference.TryGetTarget(out var bar) || ReferenceEquals(bar, this));
        ImageList = HotImageList = DisabledImageList = null;
    }

    internal Vb6Value ValidateImage(Vb6Value image)
    {
        // #4147: Strings are exact keys; numeric selectors use CInt rounding and storage.
        if (image.IsNull || image.WithoutOddBytes("VBToolbar text use").Type == Vb6Value.ValueType.String && ((string)image.Value!).Length == 0)
            throw ToolbarItems.Error(35603);
        if (image.Type == Vb6Value.ValueType.String)
        {
            if (ImageList is null) throw ToolbarItems.Error(35613);
            foreach (var entry in ImageList.Images.Values)
                if (((ImageListImage)entry.Value!).Key == (string)image.WithoutOddBytes("VBToolbar text use").Value!) return image;
            throw ToolbarItems.Error(35601);
        }
        if (image.Type != Vb6Value.ValueType.Integer && image.Type != Vb6Value.ValueType.Long &&
            image.Type != Vb6Value.ValueType.Byte && image.Type != Vb6Value.ValueType.Single &&
            image.Type != Vb6Value.ValueType.Double && image.Type != Vb6Value.ValueType.Currency &&
            image.Type != Vb6Value.ValueType.Decimal && image.Type != Vb6Value.ValueType.Date &&
            image.Type != Vb6Value.ValueType.Boolean &&
            image.Type != Vb6Value.ValueType.EmptyVariant)
            throw ToolbarItems.Unmeasured();
        var index = image.Type == Vb6Value.ValueType.Integer || image.Type == Vb6Value.ValueType.Long
            ? ToolbarItems.Number(image)
            : Convert.ToInt64(VbNumeric.CoerceOnStore(image, Vb6Value.ValueType.Integer, null).Value);
        if (index == 0) return new Vb6Value(0);
        if (index < 0) throw ToolbarItems.Error(35600);
        if (ImageList is null) throw ToolbarItems.Error(35613);
        if (index > ImageList.Images.Count) throw ToolbarItems.Error(35600);
        return new Vb6Value((int)index);
    }

    private static NotImplementedException UnmeasuredListBinding() =>
        new("Toolbar list binding value types or geometry are not implemented (#4407)");

    internal static bool IsImageListMember(string name) =>
        name.ToLowerInvariant() is "imagelist" or "hotimagelist" or "disabledimagelist";

    // The list a form's file names, while there's no picture in it. The bar is as without a list until the program adds the first one.
    private VBImageList? emptySavedImageList;

    internal void BindSavedImages(VBImageList images)
    {
        if (images.Images.Count != 0)
        {
            TrySetProperty("ImageList", new Vb6Value((Control)images));
            return;
        }
        emptySavedImageList = images;
        images.WaitingToolbars.Add(new WeakReference<VBToolbar>(this));
    }

    internal void FirstPictureAdded(VBImageList images)
    {
        if (ReferenceEquals(emptySavedImageList, images))
            TrySetProperty("ImageList", new Vb6Value((Control)images));
    }

    private void BindImages(Vb6Value value)
    {
        if (value.Type == Vb6Value.ValueType.String) throw new VBRunTimeException(VBStandardError.TypeMismatch);
        if (value.Value is not null && value.Value is not VBImageList)
        {
            if (value.Type == Vb6Value.ValueType.Object || value.Type == Vb6Value.ValueType.Control ||
                value.Type == Vb6Value.ValueType.CSharpProxyObject) throw ToolbarItems.Error(35610);
            throw UnmeasuredListBinding();
        }
        if (value.Value is null && value.Type != Vb6Value.ValueType.Object) throw UnmeasuredListBinding();
        var images = value.Value as VBImageList;
        if (images is not null && images.Images.Count == 0) throw ToolbarItems.Error(35613);
        var resetImages = ImageList is not null && !ReferenceEquals(ImageList, images) || images is null;
        ImageList = images;
        (UnresolvedSavedImageList, emptySavedImageList) = (false, null);
        if (resetImages)
            foreach (var item in Buttons.Items) item.Image = new Vb6Value(0);
        if (images is not null) images.BoundToolbars.Add(new WeakReference<VBToolbar>(this));
    }
    public ToolbarItems Buttons => buttons ??= new(this);
    internal bool HasHadButtons;
    internal int LoadedAlign;
    private int? assignedAlign;
    internal int Align => assignedAlign ?? LoadedAlign;
    internal bool HasAssignedAlign => assignedAlign.HasValue;
    internal bool IsRuntimeSideAligned => HasAssignedAlign && Align is 3 or 4;
    internal bool KeepsLoadedGeometry;
    internal bool KeepsLoadedSideGeometry => KeepsLoadedGeometry && LoadedAlign is 3 or 4;
    private bool directlyOnOrdinaryForm;
    private bool measuredSidePlacement;
    private bool usesMeasuredSideLayout;
    private bool isPairedTopBar;
    internal bool CanHideLoadedBar => measuredSidePlacement && MatchesMeasuredSideLayout();
    internal int? SavedButtonHeight;

    internal bool Flat => style == 1;
    internal bool TextBelow => textAlignment == 0;
    private float buttonWidth = 345.2604f, buttonHeight = 569.7643f;
    internal float ButtonWidth => buttonWidth;
    internal float ButtonHeight => buttonHeight;
    internal bool Wrappable => wrappable;
    internal bool WrapsButtons { get; private set; }
    internal float DropdownWidth => 225;
    internal float ButtonTop => style == 1 ? 0 : 30;
    internal bool ReadsSpecialGeometry => !Flat && TextBelow && (Align == 0 || KeepsLoadedGeometry ||
        Align == 1 && ChildHost is null && RuntimePaint.Form(this) is VBFormRuntime { Context.IsMdiForm: false });
    internal bool ReadsWrappedRows => !IsRuntimeSideAligned && resizedAfterShow && Wrappable && ButtonHeight == 570 &&
        double.IsFinite(Width) && ReadsSpecialGeometry;
    internal float LayoutHeight => loadedUnalignedHeight ?? (Buttons.Items.Count == 0 ? emptyHeight ?? lastHeight
        : Buttons.DrawingRowHeight + HeightPadding);
    private float HeightPadding => (style == 1 ? 0 : 60) +
        (borderStyle == 1 || appearance == 1 && (Align is 1 or 2 || IsRuntimeSideAligned) ? 30 : 0);
    private float lastHeight = 660;
    private float? emptyHeight;
    private float? loadedUnalignedHeight;
    private bool placedUnaligned;
    private bool sizedUnaligned;
    private float? loadedFlatEmptyButtonHeight;
    private bool unmeasuredEmptyHeight;

    internal void CheckLoadedGeometry(bool directlyOnOrdinaryForm, out bool realignOnResize)
    {
        this.directlyOnOrdinaryForm = directlyOnOrdinaryForm;
        var hasCaptions = Buttons.Items.Any(item => item.Caption.Length != 0);
        var fitsPreviousLayout = Buttons.Items.Count > 0
            && !(KeepsLoadedSideGeometry && (Flat || !Wrappable || hasCaptions))
            && Buttons.FitsOneRow();
        if (!fitsPreviousLayout && (!IsVisible || !MatchesMeasuredSideLayout()))
            throw ToolbarItems.Unmeasured(7432);
        realignOnResize = !fitsPreviousLayout;
    }

    private bool MatchesMeasuredSideLayout(bool sharesTop = false)
    {
        var hasCaptions = Buttons.Items.Any(item => item.Caption.Length != 0);
        // #7432's side bars had plain, visible buttons and no held controls or images.
        return KeepsLoadedSideGeometry && directlyOnOrdinaryForm && ChildHost is null
            && TextBelow && SavedImageListName is null && ImageList is null && HotImageList is null && DisabledImageList is null
            && Buttons.Items.Count > 0 && Buttons.Items.All(item => item.IsPushButton && item.IsVisible)
            && (!sharesTop || !hasCaptions && Buttons.FitsOneRow())
            && (Flat ? Wrappable && !hasCaptions
                : !hasCaptions || Wrappable && Buttons.Items.All(item => item.Caption.Length != 0));
    }

    internal void CheckSideToolbarPlacement(double clientWidth, bool realignOnResize, VBToolbar? topBar)
    {
        usesMeasuredSideLayout = realignOnResize || topBar is not null;
        if (topBar is not null)
        {
            // #7432: the pair was saved with the left bar at 0, 420 and the right one at 5000, 0, both on a client 6000 wide.
            var savedAt = (Math.Round(Canvas.GetLeft(this) * 15), Math.Round(Canvas.GetTop(this) * 15));
            if (!IsVisible || !MatchesMeasuredSideLayout(sharesTop: true) || topBar.HasUnmeasuredEmptyHeight
                || savedAt != (LoadedAlign == 3 ? (0, 420) : (5000, 0)))
                throw ToolbarItems.Unmeasured(7432);
            topBar.isPairedTopBar = true;
            measuredSidePlacement = true;
            return;
        }

        var left = Math.Round(Canvas.GetLeft(this) * 15);
        var width = Math.Round(Width * 15);
        // #7432: nar on the right was saved at Left 5000 and Width 700 on a client 6000 wide.
        measuredSidePlacement = Canvas.GetTop(this) == 0 && (LoadedAlign == 3 ? left == 0
            : left + width == clientWidth * 15 || left == 5000 && width == 700 && clientWidth == 400);
        if (realignOnResize && !measuredSidePlacement)
            throw ToolbarItems.Unmeasured(7432);
    }

    internal bool HasMeasuredSideLayout => usesMeasuredSideLayout || isPairedTopBar;

    internal void RefuseUnmeasuredLayoutChange()
    {
        if (HasMeasuredSideLayout)
            throw ToolbarItems.Unmeasured(7432);
        // A bar main already ran still takes the change, but it's no longer where VB6 was measured hiding it.
        measuredSidePlacement = false;
    }

    internal void SetFormWidth(double width, bool shown)
    {
        if (shown && Width != width) resizedAfterShow = true;
        Width = width;
    }

    // #9319: a bar put on a side from code takes the thickness of one row, not its saved Width
    // or the height of its new stack of buttons.
    internal double AlignmentThickness
    {
        get
        {
            if (Align is not (3 or 4))
                return LayoutHeight / 15d;
            if (!IsRuntimeSideAligned)
                return Width;
            return (Buttons.Items.Count == 0 ? LayoutHeight : ButtonHeight + HeightPadding) / 15d;
        }
    }

    internal void ApplyAlign(int align)
    {
        var oldHeight = (float)(Height * 15);
        assignedAlign = align;
        KeepsLoadedGeometry = usesMeasuredSideLayout = isPairedTopBar = false;
        placedUnaligned = align == 0;
        loadedUnalignedHeight = placedUnaligned ? oldHeight : null;
        if (placedUnaligned)
            return;

        if (Buttons.Items.Count == 0)
        {
            // #9319: an empty bar takes a bare row, or the last row's size if it has had buttons.
            var row = HasHadButtons ? ButtonHeight : SavedButtonHeight.HasValue ? SavedButtonPixels * 15
                : ((ImageList?.ImageHeight ?? 16) + 6) * 15;
            emptyHeight = (float)row + HeightPadding;
        }
        RefreshButtons();
    }

    private double SavedButtonPixels => Math.Round(SavedButtonHeight is { } himetric ? himetric * 96d / 2540 : ButtonHeight / 15d);
    private float EmptyHeightForStyle => (float)((SavedButtonPixels + (Flat ? 2 : 6)) * 15);

    // #7233, oracle PR #7267: the load heights for saved Style 1, in twips.
    private static float? SavedFlatEmptyHeight(int? buttonHeight) => buttonHeight switch
    {
        582 => 570,
        1005 => 600,
        _ => null,
    };

    // Oracle PR #7197: an empty MDI bar takes its saved height or its rounded button height plus six pixels.
    // A bar that has had buttons keeps their height when they're cleared (Clear retains the last dimensions, below).
    internal void SetLoadedEmptyHeight(bool aloneOnItsEdge)
    {
        if (LoadedAlign == 0)
        {
            placedUnaligned = true;
            // #7432: the saved 22 px ButtonHeight can keep the saved bar height even with bare buttons.
            // In #9300, an untouched empty bar without ButtonHeight also keeps its saved height.
            if (!HasHadButtons && SavedButtonHeight is null ||
                !Flat && SavedButtonHeight is 400 or 582 && (!HasHadButtons || ButtonHeight == 330 && !WrapsButtons))
                loadedUnalignedHeight = (float)(Height * 15);
            else if (!HasHadButtons)
                emptyHeight = (float)(Math.Max(0, SavedButtonPixels) * 15) + HeightPadding;
            SizeStrip();
            return;
        }
        if (HasHadButtons || Buttons.Items.Count > 0)
        {
            SizeStrip();
            return;
        }
        if (Flat)
        {
            // #7268, oracle PR #7682 (sa4 to sa6): one bar on the ordinary form's top edge, holding nothing.
            (float? Height, float? ButtonHeight) measured = SavedButtonHeight switch
            {
                688 when aloneOnItsEdge && LoadedAlign == 1 => (420, 390.0478f),
                847 when aloneOnItsEdge && LoadedAlign == 1 => (510, 480.1895f),
                1270 when aloneOnItsEdge && LoadedAlign == 1 => (750, 720.0006f),
                _ => (SavedFlatEmptyHeight(SavedButtonHeight), null),
            };
            loadedFlatEmptyButtonHeight = measured.ButtonHeight;
            unmeasuredEmptyHeight = measured.Height is null;
            // #7268: an unmeasured ordinary bar draws at its button height plus two pixels.
            // Retain the inferred 38-pixel minimum below 26 pixels, the smallest button height measured by sa4 to sa6.
            emptyHeight = measured.Height ?? (SavedButtonPixels >= 26 ? EmptyHeightForStyle : 570);
        }
        else
        {
            // #7233: applying the same rule when the two heights differ on an ordinary form is inferred from MDI.
            emptyHeight = (float)Math.Max(double.IsFinite(Height) ? Height * 15 : 0, EmptyHeightForStyle);
        }
        RefreshButtons();
    }

    internal static string DisplayCaption(string caption) => caption.Replace("\t", "").Replace("\r", "").Replace("\n", "");

    // #2373, issuecomment-6445245253: one-line system-font extent, counting '&'.
    internal static double CaptionWidth(string caption, (double Text, double Tab) extent, bool textBelow, int imageWidth = 16) =>
        Math.Max(textBelow ? imageWidth + 7 : 2 * imageWidth + 11, Math.Ceiling(extent.Text) +
            caption.Count(c => c == '\t') * extent.Tab + caption.Count(c => c == '\n') * 8 +
            caption.Count(c => c == '\r') + (textBelow ? 7 : imageWidth + 11));

    private (double Text, double Tab) CaptionExtent(string caption)
    {
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var hasTab = caption.Contains('\t');
        if (OperatingSystem.IsWindows())
        {
            // VB6's Toolbar measures in the host's message font, not the control's (#4802).
            var (face, size) = ToolbarCaptionMetrics.MessageFont() ?? (typeface, FontSize);
            return ToolbarCaptionMetrics.Measure(DisplayCaption(caption), face, size, hasTab);
        }
        return (PortableCaptionExtent(caption, typeface, FontSize), hasTab ? PortableTabWidth(typeface, FontSize) : 0);
    }

    private static double PortableTabWidth(Typeface typeface, double size)
    {
        var glyphs = typeface.GlyphTypeface;
        var glyph = glyphs.CharacterToGlyphMap.GetGlyph('\t');
        return glyph != 0 && glyphs.TryGetHorizontalGlyphAdvance(glyph, out var advance)
            ? Math.Round(advance * (size / glyphs.Metrics.DesignEmHeight))
            : 8;
    }

    internal static double PortableCaptionExtent(string caption, Typeface typeface, double size)
    {
        var glyphs = typeface.GlyphTypeface;
        var scale = size / glyphs.Metrics.DesignEmHeight;
        double extent = 0;
        // #2334: whole-pixel advances per glyph, without kerning or shaping; '&' counts.
        foreach (var rune in DisplayCaption(caption).EnumerateRunes())
        {
            glyphs.TryGetHorizontalGlyphAdvance(glyphs.CharacterToGlyphMap.GetGlyph(rune.Value), out var advance);
            extent += Math.Round(advance * scale);
        }
        return extent;
    }

    internal void RefreshButtonLayout()
    {
        ChangeUnalignedLayout();
        RefreshButtons();
    }

    internal void SetUnalignedWidth(double pixels, bool fromMove)
    {
        // #9300: Move uses whole pixels for the width, while a Width assignment exposes the assigned twips.
        if (fromMove)
            pixels = Math.Round(pixels);
        ChangeUnalignedLayout();
        if (Width == pixels)
            RefreshButtons();
        else
            Width = pixels;
    }

    private void ChangeUnalignedLayout()
    {
        if (!placedUnaligned)
            return;
        sizedUnaligned = true;
        loadedUnalignedHeight = null;
        if (Buttons.Items.Count != 0)
            return;
        if (!HasHadButtons)
        {
            // #9300: the initially empty default bar settles at 24 by 22 px before its first Add.
            var width = ImageList?.ImageWidth ?? 16;
            buttonWidth = (TextBelow ? (ImageList is null ? 24 : width + 7) : 2 * width + 11) * 15;
            buttonHeight = ((ImageList?.ImageHeight ?? 16) + 6) * 15;
        }
        emptyHeight = ButtonHeight + HeightPadding;
    }

    // #2334 measured square 16/32 px images below, and 16 px images to the right.
    // #9300 measures the shared size rule for both alignments, including rectangular images.
    private void UpdateButtonSize()
    {
        if (Buttons.Items.Count == 0) return; // Clear retains the last dimensions.
        var imageWidth = ImageList?.ImageWidth ?? 16;
        var imageHeight = ImageList?.ImageHeight ?? 16;
        var items = Buttons.Items.Where(i => i.IsVisible && i.HasCaptionSpace && i.Caption.Length != 0).ToArray();
        double widest = 0;
        foreach (var item in items)
        {
            widest = Math.Max(widest, CaptionWidth(item.Caption, CaptionExtent(item.Caption), TextBelow, imageWidth));
        }
        buttonWidth = (float)(Math.Max(widest, TextBelow ? imageWidth + 7 : 2 * imageWidth + 11) * 15);
        var bareHeight = imageHeight + 6;
        buttonHeight = (items.Length == 0 ? bareHeight : TextBelow ? imageHeight + 22 : Math.Max(bareHeight, 21)) * 15;
        lastHeight = Buttons.DrawingRowHeight + HeightPadding;
        emptyHeight = null;
    }

    public bool TryGetProperty(string name, out Vb6Value value)
    {
        value = name.ToLowerInvariant() switch
        {
            "buttons" => new(Buttons),
            "imagelist" => UnresolvedSavedImageList ? throw new VBRunTimeException(VBStandardError.ClassDoesntSupportAutomation)
                : (ImageList ?? emptySavedImageList) is { } list ? new((Control)list) : Vb6Value.Nothing,
            "hotimagelist" => HotImageList is null ? Vb6Value.Nothing : new((Control)HotImageList),
            "disabledimagelist" => DisabledImageList is null ? Vb6Value.Nothing : new((Control)DisabledImageList),
            "appearance" => new(appearance),
            "borderstyle" => new(borderStyle),
            "style" => new(style),
            "textalignment" => new(textAlignment),
            "allowcustomize" => new(allowCustomize),
            "showtips" => new(showTips),
            "wrappable" => new(wrappable),
            "enabled" => new(VBEnabled.Get(this)),
            // pb3: once sized by buttons, the bar's reads match its buttons' HIMETRIC sizes.
            "buttonwidth" => new(HasHadButtons ? ToolbarItems.ReadHimetricTwips(ButtonWidth) : ButtonWidth),
            "buttonheight" => new(ReadButtonHeight()),
            "height" when KeepsLoadedGeometry || IsRuntimeSideAligned => ControlPositions.Read(this, VBProperties.HeightProperty, Height),
            "height" when placedUnaligned || HasAssignedAlign => ControlPositions.ReadTwips(this, VBProperties.HeightProperty, ReadHeight()),
            "height" => new(ReadHeight()),
            "align" => new(Align),
            "helpcontextid" => new((long)AttachedProperties.GetHelpContextID(this)),
            "helpfile" => new(helpFile),
            "mousepointer" => new(mousePointer),
            "mouseicon" => new(ControlDragIcon.ReadMouseIcon(this) ?? throw new NotImplementedException($"The Toolbar's {name} is not implemented (#1088)")),
            "oledropmode" => new(oleDropMode),
            _ => default,
        };
        if (value != default)
            return true;
        RefusePending(name);
        if (name.Equals("Font", StringComparison.OrdinalIgnoreCase) || name.Equals("TabStop", StringComparison.OrdinalIgnoreCase))
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        return false;
    }

    /// <summary>The ShowTips a form file gives. A program can't set it.</summary>
    internal void LoadShowTips(bool value)
    {
        showTips = value;
        RefreshButtons();
    }

    public bool TrySetProperty(string name, Vb6Value value)
    {
        if (name.Equals("Align", StringComparison.OrdinalIgnoreCase))
        {
            AssignAlign(value);
            return true;
        }
        var changed = SetProperty(name, value);
        if (changed)
        {
            if (name.ToLowerInvariant() is "imagelist" or "style" or "textalignment" or "appearance" or "borderstyle" or "wrappable"
                || name.Equals("Height", StringComparison.OrdinalIgnoreCase) && !HasHadButtons)
                RefreshButtonLayout();
            else
                RefreshButtons();
            // #7233: the MDI workspace follows the new bar height without a Resize event.
            if (emptyHeight.HasValue && name.Equals("Style", StringComparison.OrdinalIgnoreCase))
                MdiFormLayout.OfBar(this)?.ResizeClient();
        }
        return changed;
    }

    private bool SetProperty(string name, Vb6Value value)
    {
        if (usesMeasuredSideLayout && IsImageListMember(name) && value.Value is VBImageList)
            RefuseUnmeasuredLayoutChange();
        switch (name.ToLowerInvariant())
        {
            case "buttons": throw ToolbarItems.Error(383);
            case "imagelist": BindImages(value); return true;
            case "hotimagelist": case "disabledimagelist":
                if (value.Type == Vb6Value.ValueType.String) throw new VBRunTimeException(VBStandardError.TypeMismatch);
                // #4407 Fidelity Principle: a refused object assignment preserves the previous list.
                if (value.Value is not null && value.Value is not VBImageList &&
                    (value.Type == Vb6Value.ValueType.Object || value.Type == Vb6Value.ValueType.Control ||
                     value.Type == Vb6Value.ValueType.CSharpProxyObject)) throw ToolbarItems.Error(35610);
                if (value.Value is not VBImageList && !(value.Value is null && value.Type == Vb6Value.ValueType.Object))
                    throw UnmeasuredListBinding();
                var alternate = value.Value as VBImageList;
                if (alternate is not null)
                {
                    // #4407, oracle PR #7065: with a normal list, emptiness and unequal dimensions both raise 380.
                    if (ImageList is null)
                    {
                        if (alternate.Images.Count == 0) throw ToolbarItems.Error(35613);
                        if (alternate.ImageWidth != 16 || alternate.ImageHeight != 16) throw UnmeasuredListBinding();
                    }
                    else if (alternate.Images.Count == 0 || alternate.ImageWidth != ImageList.ImageWidth ||
                             alternate.ImageHeight != ImageList.ImageHeight)
                        throw new VBRunTimeException(new VBStandardError(380, "ImageList Image sizes must be the same"));
                }
                if (name.Equals("hotimagelist", StringComparison.OrdinalIgnoreCase)) HotImageList = alternate;
                else DisabledImageList = alternate;
                alternate?.BoundToolbars.Add(new WeakReference<VBToolbar>(this));
                return true;
            case "style":
                // Style moves the buttons and their row height; a loaded side bar holds its height (#7432).
                if (KeepsLoadedGeometry || isPairedTopBar) throw ToolbarItems.Unmeasured(7432);
                style = Choice(value, 1);
                // #7233: applying the measured resize when the assignment repeats the current Style is inferred.
                // A negative saved button size has no measured Style transition.
                if (emptyHeight.HasValue && SavedButtonHeight is not < 0) emptyHeight = EmptyHeightForStyle;
                // #7268: sa4 to sa6 never assigned Style.
                if (loadedFlatEmptyButtonHeight is not null)
                {
                    loadedFlatEmptyButtonHeight = null;
                    unmeasuredEmptyHeight = true;
                }
                return true;
            case "textalignment":
                var alignment = Choice(value, 1);
                if (usesMeasuredSideLayout && alignment != textAlignment) RefuseUnmeasuredLayoutChange();
                textAlignment = alignment;
                return true;
            case "appearance": appearance = Choice(value, 1); return true;
            case "borderstyle": borderStyle = Choice(value, 1); return true;
            case "helpcontextid": AttachedProperties.SetHelpContextID(this, (int)Long(value)); return true;
            case "helpfile":
                helpFile = InBoxValues.Shown(InBoxValues.Text(value));
                return true;
            case "mousepointer" when ControlDragIcon.IsCustomMousePointer(value): mousePointer = 99; return true;
            case "mousepointer": mousePointer = OnlyZero(value, number => number is <= 15 or 99); return true;
            case "mouseicon" when ControlDragIcon.TrySetMouseIcon(this, value): return true;
            case "mouseicon": throw new NotImplementedException($"The Toolbar's {name} is not implemented (#1088)");
            case "oledropmode": oleDropMode = OnlyZero(value, number => number <= 1); return true;
            case "allowcustomize": allowCustomize = Boolean(value); return true;
            // Only read while the program runs. A value that's no Boolean is refused for that first (measured, #8913).
            case "showtips":
                _ = Boolean(value);
                throw ToolbarItems.Error(383);
            case "wrappable":
                var wrap = Boolean(value);
                if (KeepsLoadedSideGeometry && (!wrap || !wrappable)) throw ToolbarItems.Unmeasured(7432);
                wrappable = wrap; return true;
            case "enabled": IsEnabled = Boolean(value); return true;
            // VB6 takes these three and changes nothing (measured), so the bar is still as its .frm saved it (#7400).
            // VB6 accepts these assignments without changing the size, even negative ButtonWidth (measured).
            case "buttonwidth": case "buttonheight": case "height":
                _ = InBoxValues.Double(value);
                return true;
        }
        RefusePending(name);
        if (name.Equals("Font", StringComparison.OrdinalIgnoreCase) || name.Equals("TabStop", StringComparison.OrdinalIgnoreCase))
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        return false;
    }

    private void AssignAlign(Vb6Value value)
    {
        VBProps.RefuseIfRemoved(this);
        var align = (int)Choice(value, 4);
        if (MdiFormLayout.OfBar(this) is { } mdi)
        {
            if (align == 0 || align == Align)
                return;
            mdi.AssignToolbarAlign(this, (VBAlign)align);
        }
        else if (FormToolbarLayout.Of(this) is { } form)
        {
            if (align == Align)
                return;
            form.Assign(this, align);
        }
        else
            throw new NotImplementedException("Setting the Toolbar's Align requires a Toolbar directly on an ordinary or MDI form (#9319)");
    }

    private static long Long(Vb6Value value) => InBoxValues.Long(value);

    private static bool Boolean(Vb6Value value) => InBoxValues.Boolean(value);

    private bool HasUnmeasuredEmptyHeight =>
        (unmeasuredEmptyHeight || loadedFlatEmptyButtonHeight is not null && !ControlPositions.SizesAreTwips(this))
        && !HasHadButtons;

    private float ReadHeight()
    {
        if (HasUnmeasuredEmptyHeight && !HasAssignedAlign)
            throw UnmeasuredEmptySize("Height");
        return loadedUnalignedHeight is null && Buttons.Items.Count != 0 && (ReadsWrappedRows || placedUnaligned)
            ? Buttons.RowHeight + HeightPadding : LayoutHeight;
    }

    // #7233, oracle PR #7267: the two measured empty-bar Singles are distinct from the HIMETRIC conversion.
    private float ReadButtonHeight() => HasHadButtons ? ToolbarItems.ReadHimetricTwips(ButtonHeight)
        : sizedUnaligned || emptyHeight is null && !(placedUnaligned && SavedButtonHeight.HasValue)
            ? ButtonHeight : SavedButtonHeight switch
    {
        null => ButtonHeight,
        582 => 329.9533f,
        1005 => 569.7643f,
        _ => ControlPositions.SizesAreTwips(this) && loadedFlatEmptyButtonHeight is { } measured
            ? measured : throw UnmeasuredEmptySize("ButtonHeight"),
    };

    private static NotImplementedException UnmeasuredEmptySize(string member) =>
        new($"The empty Toolbar's {member} for this saved ButtonHeight is not implemented (#7824).");

    private static NotImplementedException UnmeasuredConversion() =>
        new("Toolbar property conversions or enum values beyond the measurements are not implemented (#1088)");

    // VB6 takes these and shows them. Here only 0 is done.
    private static long OnlyZero(Vb6Value value, Func<long, bool> takes) =>
        Long(value) is not (var number and >= 0) || !takes(number) ? throw new VBRunTimeException(VBStandardError.InvalidPropertyValue)
            : number == 0 ? 0 : throw UnmeasuredConversion();

    private static long Choice(Vb6Value value, int maximum)
    {
        var number = Long(value);
        return number >= 0 && number <= maximum ? number : throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
    }

    internal static void RefusePending(string name)
    {
        if (ToolbarComponentClass.Instance.Member(name) is { Implemented: false })
            throw new NotImplementedException($"The Toolbar's {name} is not implemented (#1088)");
    }
}
