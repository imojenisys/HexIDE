using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using HexIDE.IDE;

namespace HexIDE.Controls;

/// <summary>
/// Shift+Delete in a text box of HexIDE's own windows, such as Find What. It cuts there, as everywhere on Windows and Linux. Avalonia deletes without
/// the clipboard, and then what somebody meant to move is gone (#9078). The boxes of a running program do it by themselves, as measured in VB6 (#9064).
/// </summary>
internal static class ShiftDeleteCuts
{
    static ShiftDeleteCuts() => InputElement.KeyDownEvent.AddClassHandler<TextBox>(Cut, RoutingStrategies.Tunnel);

    internal static void Initialize() { }

    private static void Cut(TextBox box, KeyEventArgs e)
    {
        if (OperatingSystem.IsMacOS() || e.Handled || e is not { Key: Key.Delete, KeyModifiers: KeyModifiers.Shift }
            || box.IsReadOnly || box.SelectionStart == box.SelectionEnd
            || TopLevel.GetTopLevel(box) is Window window && RunningProgram.Current.Form(window) is not null)
            return;
        e.Handled = true;
        // What's hidden doesn't go to the clipboard, and stays where it is.
        if (box.PasswordChar == default) box.Cut();
    }
}
