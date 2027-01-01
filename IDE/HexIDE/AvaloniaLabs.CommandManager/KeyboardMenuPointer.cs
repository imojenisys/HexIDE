using System;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Avalonia.Labs.Input;

internal static class KeyboardMenuPointer
{
    private sealed class PointerPosition
    {
        public PixelPoint Position;
    }

    private sealed class MenuInput
    {
        public PixelPoint? Position;
        public bool OpenedByKeyboard;
        public bool WaitingForPointer;
    }

    private static readonly ConditionalWeakTable<TopLevel, PointerPosition> LastPositions = new();
    private static readonly ConditionalWeakTable<MenuBase, MenuInput> Openings = new();

    static KeyboardMenuPointer()
    {
        InputElement.PointerMovedEvent.AddClassHandler<TopLevel>(RememberPosition, RoutingStrategies.Tunnel, handledEventsToo: true);
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>(RememberPosition, RoutingStrategies.Tunnel, handledEventsToo: true);
        InputElement.PointerExitedEvent.AddClassHandler<TopLevel>((root, e) =>
        {
            if (e.Pointer.Type == PointerType.Mouse) LastPositions.Remove(OwnerOf(root));
        });

        MenuItem.PointerEnteredItemEvent.AddClassHandler<MenuBase>(SuppressHover);   // before the menu's own, which it gets as it is shown
        MenuItem.PointerExitedItemEvent.AddClassHandler<MenuBase>(SuppressHover);
        InputElement.PointerMovedEvent.AddClassHandler<MenuBase>(OnMoved, handledEventsToo: true);
        InputElement.PointerPressedEvent.AddClassHandler<MenuBase>((menu, _) =>
        {
            if (Openings.TryGetValue(menu, out var opening)) opening.WaitingForPointer = false;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        InputElement.KeyDownEvent.AddClassHandler<MenuBase>((menu, e) =>
        {
            // Right can bring a submenu to the mouse again, even after it has been used in the parent.
            if (Openings.TryGetValue(menu, out var opening) && IsNavigationKey(e.Key)
                && (opening.OpenedByKeyboard || OpensSubmenu(e)))
            {
                opening.Position = LastPosition(menu) ?? opening.Position;
                opening.WaitingForPointer = true;
            }
        }, RoutingStrategies.Tunnel);
        MenuBase.ClosedEvent.AddClassHandler<MenuBase>((menu, e) =>
        {
            if (e.Source == menu) Disarm(menu);
        });
    }

    internal static void Begin(MenuBase menu, Visual anchor, bool byPointer = false)
    {
        var opening = Openings.GetOrCreateValue(menu);
        opening.OpenedByKeyboard = !byPointer;
        opening.WaitingForPointer = !byPointer;
        opening.Position = LastPosition(anchor);
    }

    private static PixelPoint? LastPosition(Visual anchor) =>
        TopLevel.GetTopLevel(anchor) is { } root
            && LastPositions.TryGetValue(OwnerOf(root), out var last) ? last.Position : null;

    internal static void Disarm(MenuBase menu) => Openings.Remove(menu);

    private static TopLevel OwnerOf(TopLevel root)
    {
        while (root is PopupRoot popup) root = popup.ParentTopLevel;
        return root;
    }

    private static void RememberPosition(TopLevel root, PointerEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Mouse)
            LastPositions.GetOrCreateValue(OwnerOf(root)).Position = root.PointToScreen(e.GetPosition(root));
    }

    private static void SuppressHover(MenuBase menu, RoutedEventArgs e)
    {
        if (Openings.TryGetValue(menu, out var opening) && opening.WaitingForPointer) e.Handled = true;
    }

    private static void OnMoved(MenuBase menu, PointerEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Mouse || TopLevel.GetTopLevel(e.Source as Visual) is not { } root
            || !Openings.TryGetValue(menu, out var opening)
            || !(opening.WaitingForPointer || opening.OpenedByKeyboard)) return;
        var now = root.PointToScreen(e.GetPosition(root));
        // The first place the mouse is seen at says nothing: a list that opens under it reports that too, and Windows as a move.
        var before = opening.Position ??= now;
        // The same place can come back a pixel off, since it's kept in whole ones.
        if (Math.Abs(now.X - before.X) < 2 && Math.Abs(now.Y - before.Y) < 2) return;
        opening.Position = now;
        opening.WaitingForPointer = false;
        // Entry can precede the move on the same input, or the mouse can already be over this item.
        if ((e.Source as Visual)?.FindAncestorOfType<MenuItem>(includeSelf: true) is { IsSelected: false } item)
            item.RaiseEvent(new RoutedEventArgs(MenuItem.PointerEnteredItemEvent));
    }

    private static bool IsNavigationKey(Key key) => key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter;

    private static bool OpensSubmenu(KeyEventArgs e) => e.Key is Key.Right or Key.Enter
        && e.Source is MenuItem { HasSubMenu: true, IsSubMenuOpen: false };

    internal sealed class MenuBarInteraction() : DefaultMenuInteractionHandler(false)
    {
        protected override void KeyDown(object? sender, KeyEventArgs e)
        {
            if (sender is Menu menu && (e.Key is Key.Up or Key.Down
                    && e.Source is MenuItem { Parent: Menu, HasSubMenu: true, IsSubMenuOpen: false }
                || OpensSubmenu(e)))
                Begin(menu, menu);
            base.KeyDown(sender, e);
        }

        protected override void AccessKeyPressed(object? sender, RoutedEventArgs e)
        {
            if (sender is Menu menu) Begin(menu, menu);
            base.AccessKeyPressed(sender, e);
        }
    }
}
