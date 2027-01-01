using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Labs.Input;

namespace HexIDE.Forms.Views;

/// <summary>
/// A list that a key opens wherever the mouse happens to lie. A menu chooses the entry the mouse is over, also when it was the menu
/// that came to the mouse, and Enter would take that one. Here the mouse chooses only by moving (#8970). A menu also takes Enter
/// whatever is held with it, so an Alt+Enter that opened the list would choose from it when pressed again or held down. Here Enter
/// chooses only by itself, and once it has been let go. Made anew for each opening.
/// </summary>
/// <param name="enterIsDown">Whether Enter was pressed last and is still down, so that it goes on repeating.</param>
internal sealed class KeyboardMenuFlyout(bool enterIsDown) : MenuFlyout
{
    private bool _enterIsDown = enterIsDown;

    protected override Control CreatePresenter()
    {
        var presenter = base.CreatePresenter();
        if (presenter is MenuFlyoutPresenter menu && Target is { } target)
            KeyboardMenuPointer.Begin(menu, target);
        presenter.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        presenter.AddHandler(InputElement.KeyUpEvent, (_, e) => _enterIsDown &= e.Key != Key.Enter, RoutingStrategies.Tunnel);
        return presenter;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        _enterIsDown |= e.KeyModifiers != KeyModifiers.None;
        e.Handled = _enterIsDown;
    }
}
