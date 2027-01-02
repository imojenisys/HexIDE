using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.LogicalTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>SSTab runtime pages and tab strip (#1090).</summary>
public sealed class VBSSTab : Decorator, IVBContainerControl
{
    /// <summary>The most tabs it takes: 380 for one more.</summary>
    internal const int MostTabs = 99;

    private SSTabPages? pages;
    private readonly List<string> captions = ["Tab 0", "Tab 1", "Tab 2"];
    private readonly List<bool> enabled = [true, true, true];
    private readonly List<bool> visible = [true, true, true];

    private readonly List<Lazy<PanelPicture>> pictures =
        [new(EmptyPicture()), new(EmptyPicture()), new(EmptyPicture())];

    private readonly SSTabStrip strip;
    private readonly LibraryControlKeyEvents keys;
    static VBSSTab()
    {
        AttachedEvents.AttachMouse<VBSSTab>(AttachedEvents.DblClick.InPlaceOfMouseDown);
        AttachedEvents.AttachFocusEvents<VBSSTab>();
    }

    public VBSSTab(Canvas host)
    {
        ChildHost = host;
        strip = new SSTabStrip(this) { IsHitTestVisible = false };
        Child = new Grid { Background = Brushes.Transparent, Children = { strip, host } };
        Focusable = true;
        ClipToBounds = true;
        strip.Refresh();
        AttachedProperties.SetFont(this, BuiltinTypes.VBFont.Default);
        AddHandler(KeyDownEvent, HandleKey, RoutingStrategies.Tunnel);
        keys = new LibraryControlKeyEvents(this, MoveFromKey);
        AddHandler(PointerPressedEvent, HandlePress);
    }

    internal int? DesignerTabAt(Avalonia.Point point) => strip.TabAt(point);

    private void HandlePress(object? sender, PointerPressedEventArgs e)
    {
        if (!AttachedEvents.OwnsThePointerEvent(this, e.Source))
            return;
        e.Pointer.Capture(this);
        var at = e.GetPosition(strip);
        if (strip.TabAt(at) is not null)
        {
            Focus();
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && e.ClickCount % 2 == 1)
            {
                // MouseDown may yield in the interpreter. Switch on its queue, before the later MouseUp (#2358).
                if (this.FindLogicalAncestorOfType<IModuleExecutionRoot>()?.Events is { } events)
                    events.Raise("SSTab select", () =>
                    {
                        Select();
                        return Task.CompletedTask;
                    });
                else
                    Select();
            }
        }

        // The tab that is there once MouseDown is through, which can have added, hidden or removed some (measured, #9156).
        void Select()
        {
            if (strip.TabNowAt(at) is { } index && TabEnabled(index))
                Tab = index;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (ReferenceEquals(e.Pointer.Captured, this))
            e.Pointer.Capture(null);
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        // A held key belongs to a control on the page, whose KeyDown may have given the focus to the tabs.
        if (e.Handled || HeldKey.IsGoing(e))
            return;
        var command = Avalonia.Application.Current!.PlatformSettings!.HotkeyConfiguration.CommandModifiers;
        if (!IsFocused)
        {
            // #2325: Ctrl+Tab reaches a TextBox on the page without changing the selected tab.
            if (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.Control && e.Source is VBTextBox)
                return;
            if ((e.Key == Key.Tab && (e.KeyModifiers == command || e.KeyModifiers == (command | KeyModifiers.Shift)))
                || (e.Key == Key.PageDown && e.KeyModifiers == command))
                e.Handled = true;
            return;
        }
        if (e.Key != Key.Tab)
            return;
        if (e.KeyModifiers == command || e.KeyModifiers == (command | KeyModifiers.Shift))
        {
            SwitchTab(e.KeyModifiers == command ? 1 : -1);
            e.Handled = true;
        }
    }

    internal bool TryMnemonic(char letter, Key key)
    {
        if (!CanTakeMnemonic())
            return false;
        for (var i = 0; i < Tabs; i++)
        {
            if (!TabVisible(i) || !TabEnabled(i)
                || VBCaption.Parse(Caption(i), VBCaption.KeyChoice.First) is not { AccessKey: { } at } caption
                || char.ToLowerInvariant(caption.Shown[at]) != letter)
                continue;
            var chosen = i;
            FocusMoves.ByUser(this, () =>
            {
                if (!CanTakeMnemonic() || chosen >= Tabs || !TabVisible(chosen) || !TabEnabled(chosen))
                    return;
                keys.Mnemonic(key);
                if (IsKeyboardFocusWithin)
                {
                    Tab = chosen;
                    Focus();
                    return;
                }

                // #8036: the SSTab is already ActiveControl in Click, and both focus events follow it (VB6 SP6, #7948).
                using (PressOrder.Hold())
                {
                    Focus();
                    Tab = chosen;
                }
            });
            return true;
        }
        return false;
    }

    private bool CanTakeMnemonic()
    {
        if (!FocusMoves.CanTake(this) || !UserControlKeys.Shows(this) || FocusMoves.IsInputTaken(this))
            return false;
        // A child on another page stays visible in the tree and is moved out of sight.
        for (Control child = this; VBEnabled.ContainerOrParent(child) is { } parent; child = parent)
            if (parent is Canvas host && host.Parent?.Parent is VBSSTab outer && outer.ChildHost == host
                && outer.pages?.IsOnHiddenPage(child) == true)
                return false;
        return true;
    }

    private void MoveFromKey(Key key, KeyModifiers modifiers)
    {
        if (key == Key.Tab)
        {
            AvaloniaInterop.UserControlKeys.MoveTab(this, modifiers == KeyModifiers.Shift);
            return;
        }
        if (modifiers != KeyModifiers.None)
            return;
        if (key is Key.Up or Key.Down)
            ArrowNavigation.Move(this, key == Key.Up ? -1 : 1);
        else if (key is Key.Left or Key.Right)
            SwitchTab(key == Key.Left ? -1 : 1);
    }

    private void SwitchTab(int direction)
    {
        var next = (Tab + direction + Tabs) % Tabs;
        if (TabVisible(next) && TabEnabled(next))
            Tab = next;
    }

    public Canvas ChildHost { get; }
    private SSTabPages Pages
    {
        get
        {
            if (pages is null)
            {
                pages = new SSTabPages(ChildHost, 0, [[], [], []]);
                AttachPageEvents();
            }
            return pages;
        }
    }

    private void AttachPageEvents()
    {
        pages!.Changed += previous =>
        {
            strip.Refresh();
            RaiseClick(previous);
        };
    }

    private void RaiseClick(int previous)
    {
        ControlEvents.Raise(this, "Click", () => [new Vb6Value((short)previous)]);
    }

    internal void LoadPages(int showing, IReadOnlyList<IReadOnlyList<Control>> lists, IReadOnlyList<bool> flags)
    {
        pages = new SSTabPages(ChildHost, showing, lists, flags);
        AttachPageEvents();
        strip.Refresh();
    }

    public int Tab
    {
        get => Pages.Tab;
        set
        {
            if (value < 0 || value >= Tabs || !visible[value])
                throw new VBRunTimeException(VBStandardError.InvalidPropertyValue);
            Pages.Select(value);
        }
    }

    public int Tabs
    {
        get => Pages.Tabs;
        set
        {
            // Where the tab in front goes, the first one comes to the front, and the Click for it still finds every tab (measured, #9131). A refusal comes after it too.
            if (value > 0 && value <= Tab && Pages.CanDrop(value))
            {
                Pages.Select(0);
                ControlTurns.OnceHandled(this, "Click", () => SetTabs(value));
            }
            else
                SetTabs(value);
        }
    }

    private void SetTabs(int value)
    {
        // Click has gone back to a tab that goes. VB6 leaves it in front of the tabs that are left; here the first one comes again, and its Click finds those.
        int? gone = value > 0 && value <= Tab && Pages.CanDrop(value) ? Tab : null;
        if (gone is not null)
            Pages.Show(0);
        var oldRows = Rows;
        Pages.Resize(value);
        while (captions.Count < value)
        {
            captions.Add($"Tab {captions.Count}");
            enabled.Add(true);
            visible.Add(true);
            pictures.Add(new(EmptyPicture()));
        }
        if (captions.Count > value)
        {
            captions.RemoveRange(value, captions.Count - value);
            enabled.RemoveRange(value, enabled.Count - value);
            visible.RemoveRange(value, visible.Count - value);
            pictures.RemoveRange(value, pictures.Count - value);
        }
        MoveChildren(Pages.RecordedChildren.Where(c => ChildHost.Children.Contains(c)),
            (Rows - oldRows) * Math.Round(TabHeight), TabOrientation);
        strip.Refresh();
        if (gone is { } previous)
            RaiseClick(previous);
    }

    private int tabsPerRow = 3;
    public int TabsPerRow
    {
        get => tabsPerRow;
        set { tabsPerRow = value; strip.Refresh(); }
    }
    public int Rows => (visible.Count(v => v) + TabsPerRow - 1) / TabsPerRow;
    private int style;
    public int VbStyle
    {
        get => style;
        set { style = value; strip.Refresh(); }
    }
    private int orientation;
    public int TabOrientation
    {
        get => orientation;
        set
        {
            var thickness = Rows * Math.Round(TabHeight);
            MoveChildren(ChildHost.Children, -thickness, orientation);
            orientation = value;
            MoveChildren(ChildHost.Children, thickness, orientation);
            strip.Refresh();
        }
    }

    private static void MoveChildren(IEnumerable<Control> children, double distance, int side)
    {
        foreach (var child in children)
        {
            if (side == 0)
                Canvas.SetTop(child, Canvas.GetTop(child) + distance);
            else if (side == 2)
                Canvas.SetLeft(child, Canvas.GetLeft(child) + distance);
        }
    }
    private double tabHeightHimetric = 520;
    internal double TabHeightHimetric
    {
        get => tabHeightHimetric;
        set { tabHeightHimetric = value; strip.Refresh(); }
    }
    public double TabHeight
    {
        get => TabHeightHimetric * 96 / 2540;
        set => TabHeightHimetric = value * 2540 / 96;
    }
    private double tabMaxWidthHimetric;
    internal double TabMaxWidthHimetric
    {
        get => tabMaxWidthHimetric;
        set { tabMaxWidthHimetric = value; strip.Refresh(); }
    }
    public double TabMaxWidth
    {
        get => TabMaxWidthHimetric * 96 / 2540;
        set => TabMaxWidthHimetric = value * 2540 / 96;
    }
    private bool wordWrap = true;
    public bool WordWrap
    {
        get => wordWrap;
        set { wordWrap = value; strip.Refresh(); }
    }
    private bool showFocusRect = true;
    public bool ShowFocusRect
    {
        get => showFocusRect;
        set { showFocusRect = value; strip.Refresh(); }
    }

    protected override void OnPropertyChanged(Avalonia.AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsEffectivelyEnabledProperty || change.Property == AttachedProperties.FontProperty)
            strip?.Refresh();
        else if (change.Property == IsFocusedProperty)
            strip?.RefreshFocus();
    }

    /// <summary>
    /// For a control array's new element, which has the tabs with their captions and pictures and shows the same one. TabEnabled and TabVisible aren't
    /// kept (measured, #9011).
    /// </summary>
    internal void CopyTo(VBSSTab element)
    {
        (element.tabsPerRow, element.style, element.wordWrap, element.showFocusRect) = (tabsPerRow, style, wordWrap, showFocusRect);
        (element.tabHeightHimetric, element.tabMaxWidthHimetric, element.orientation) = (tabHeightHimetric, tabMaxWidthHimetric, orientation);
        if (element.Tabs != Tabs)
            element.Tabs = Tabs;
        for (var i = 0; i < Tabs; i++)
            (element.captions[i], element.pictures[i]) = (captions[i], pictures[i]);
        if (element.Tab != Tab && element.visible[Tab])
            element.Tab = Tab;
        element.strip.Refresh();
    }

    public void CheckIndex(int index)
    {
        if (index < 0 || index >= Tabs)
            throw new VBRunTimeException(VBStandardError.InvalidPropertyArrayIndex);
    }

    // #7566 and #3426 measured the empty handle, including after clearing a tab.
    internal static PanelPicture EmptyPicture() => new([]);

    internal PanelPicture TabPicture(int index) { CheckIndex(index); return pictures[index].Value; }
    internal void TabPicture(int index, PanelPicture value)
    {
        CheckIndex(index);
        value.RequireDrawable();
        // A New StdPicture that nothing has read leaves an empty picture of the tab's own (measured, #9134).
        if (value.Touch())
            value = EmptyPicture();
        StoreTabPicture(index, value);
    }

    // #9361 measured storing a runtime EMF through Picture. Drawing it still needs #6526.
    internal void SetCurrentPicture(PanelPicture value)
    {
        if (!value.IsEnhancedMetafile)
            TabPicture(Tab, value);
        else
            StoreTabPicture(Tab, value);
    }

    private void StoreTabPicture(int index, PanelPicture value)
    {
        pictures[index] = new(value);
        strip.Refresh();
    }

    // Saved pictures decode once the strip needs their size or the program reads them. By then the tab has its host's limit.
    internal void TabPicture(int index, Func<long, PanelPicture> decode)
    {
        CheckIndex(index);
        pictures[index] = new(() => decode(VBProps.GetPictureLimit(this)));
        strip.Refresh();
    }

    public string Caption(int index) { CheckIndex(index); return captions[index]; }
    public void Caption(int index, string value) { CheckIndex(index); captions[index] = value; strip.Refresh(); }
    public bool TabEnabled(int index) { CheckIndex(index); return enabled[index]; }
    public void TabEnabled(int index, bool value) { CheckIndex(index); enabled[index] = value; strip.Refresh(); }
    public bool TabVisible(int index) { CheckIndex(index); return visible[index]; }
    public void TabVisible(int index, bool value)
    {
        CheckIndex(index);
        visible[index] = value;
        if (index == Tab && !value && visible.IndexOf(true) is >= 0 and var first)
            Tab = first;
        strip.Refresh();
    }
}
