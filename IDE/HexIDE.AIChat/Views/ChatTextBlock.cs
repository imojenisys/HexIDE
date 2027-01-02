using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace HexIDE.AIChat.Views;

internal sealed class ChatTextBlock : SelectableTextBlock
{
    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    public ChatTextBlock()
    {
        TextWrapping = TextWrapping.Wrap;
        Background = Brushes.Transparent;
        ContextFlyout = null;
        var copy = new MenuItem { [!MenuItem.HeaderProperty] = new DynamicResourceExtension("Str.Menu.Edit.Copy") };
        var copyReply = CreateReplyCopyItem(this);
        copy.Click += (_, _) => _ = CopyTextAsync(this, SelectedText);
        ContextMenu = new ContextMenu { Items = { copy, copyReply } };
        ContextMenu.Opening += (_, _) =>
        {
            copy.IsEnabled = CanCopy;
            copyReply.IsVisible = FindMessage(this) is { IsUser: false };
        };
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (CanCopy && Application.Current?.PlatformSettings?.HotkeyConfiguration.Copy.Any(gesture => gesture.Matches(e)) == true)
        {
            e.Handled = true;
            _ = CopyTextAsync(this, SelectedText);
            return;
        }
        base.OnKeyDown(e);
    }

    internal static MenuItem CreateReplyCopyItem(Control source)
    {
        var item = new MenuItem { [!MenuItem.HeaderProperty] = new DynamicResourceExtension("Str.AIChat.CopyReply") };
        item.Click += (_, _) =>
        {
            if (FindMessage(source) is { } message)
                _ = CopyTextAsync(source, message.RawContent);
        };
        return item;
    }

    internal static async Task CopyTextAsync(Control source, string text)
    {
        if (TopLevel.GetTopLevel(source)?.Clipboard is not { } clipboard)
            return;
        try
        {
            await clipboard.SetTextAsync(text);
        }
        catch (Exception ex)
        {
            // On Windows another application can hold the clipboard (#8566).
            Trace.TraceWarning("AI Chat could not copy to the clipboard ({0}).", ex.GetType().Name);
        }
    }

    private static ChatMessageViewModel? FindMessage(Control source) => source.DataContext as ChatMessageViewModel
        ?? source.GetVisualAncestors().OfType<Control>().Select(control => control.DataContext)
            .OfType<ChatMessageViewModel>().FirstOrDefault();
}
