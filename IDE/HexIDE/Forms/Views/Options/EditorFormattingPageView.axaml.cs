using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using HexIDE.Forms.ViewModels.Options;

namespace HexIDE.Forms.Views.Options;

public partial class EditorFormattingPageView : UserControl
{
    public EditorFormattingPageView()
    {
        InitializeComponent();
        FontBox.AddHandler(KeyDownEvent, FocusFontChoice, RoutingStrategies.Tunnel);
    }

    private void FontListOpened(object? sender, EventArgs e)
    {
        if (DataContext is EditorFormattingPageViewModel page)
            page.LoadFontChoices();
    }

    private void FontListClosed(object? sender, EventArgs e)
    {
        if (DataContext is EditorFormattingPageViewModel page)
            page.PreviewFontChoice(null);
    }

    private void FontChoiceFocused(object? sender, FocusChangedEventArgs e)
    {
        if (FontBox.IsDropDownOpen && e.Source is ComboBoxItem { Content: string family }
            && DataContext is EditorFormattingPageViewModel page)
            page.PreviewFontChoice(family);
    }

    private void FocusFontChoice(object? sender, KeyEventArgs e)
    {
        // The editable template leaves focus in the text box when the list opens without a selection.
        if (FontBox.IsDropDownOpen && e.Source is TextBox && e.KeyModifiers == KeyModifiers.None
            && e.Key is Key.Down or Key.Up && FontBox.ItemCount > 0)
        {
            var index = Math.Max(FontBox.SelectedIndex, 0);
            FontBox.ScrollIntoView(index);
            if (FontBox.ContainerFromIndex(index) is ComboBoxItem item)
                e.Handled = item.Focus(NavigationMethod.Directional);
        }
    }
}

internal sealed class EditorFontPicker : ComboBox
{
    protected override Type StyleKeyOverride => typeof(ComboBox);

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        // The editable ComboBox redirects focus to its text box even when the event bubbles from a list item.
        if (e.Source is not ComboBoxItem)
            base.OnGotFocus(e);
    }
}
