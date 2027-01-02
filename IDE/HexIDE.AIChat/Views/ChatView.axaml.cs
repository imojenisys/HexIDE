using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using HexIDE.Addins;

namespace HexIDE.AIChat.Views;

public partial class ChatView : UserControl, IToolWindowMinimumWidth
{
    private ChatViewModel? _vm;
    private bool _followsEnd;
    private bool _scrollPosted;

    public ChatView(IHexIdeHost host, string settingsDir)
    {
        InitializeComponent();
        _vm = new ChatViewModel(host, settingsDir);
        DataContext = _vm;
        AttachedToVisualTree += (_, _) => _vm.ReloadSettings();
        _followsEnd = _vm.Messages.Count == 0;
        Scroller.ScrollChanged += OnScrollChanged;
        // Once the new line has its height: scrolling at once stops above it, and a question would be out of sight (#8342).
        _vm.Messages.CollectionChanged += (_, e) =>
        {
            if (e.NewItems?.OfType<ChatMessageViewModel>().Any(m => m.IsUser || m.IsEgressConfirmation) != true)
                return;
            _followsEnd = true;
            ScrollToBottomAfterLayout();
        };
    }

    public double MeasureMinimumUsableWidth()
    {
        InputRow.Measure(Avalonia.Size.Infinity);
        return InputRow.DesiredSize.Width;
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        var end = Scroller.Extent.Height - Scroller.Viewport.Height;
        var atEnd = Scroller.Offset.Y + 1 >= end;
        var layoutChanged = e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0;
        if (e.OffsetDelta.Y != 0)
        {
            // A wheel move and a new extent can arrive in the same layout. The old end was the one the person saw.
            var previousEnd = end - e.ExtentDelta.Y + e.ViewportDelta.Y;
            _followsEnd = Scroller.Offset.Y + 1 >= previousEnd;
        }
        _followsEnd |= atEnd;
        if (_followsEnd && layoutChanged && !atEnd)
            ScrollToBottomAfterLayout();
    }

    private void ScrollToBottomAfterLayout()
    {
        if (_scrollPosted)
            return;
        _scrollPosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            _scrollPosted = false;
            if (_followsEnd)
                Scroller.ScrollToEnd();
        }, DispatcherPriority.Loaded);
    }

    private void OnSendClicked(object? sender, RoutedEventArgs e) =>
        _vm?.SendAsync().ConfigureAwait(false);

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Return && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            _vm?.SendAsync().ConfigureAwait(false);
        }
    }

    private void OnStopClicked(object? sender, RoutedEventArgs e) => _vm?.Stop();

    private void OnNewChatClicked(object? sender, RoutedEventArgs e) =>
        _vm?.NewChatAsync().ConfigureAwait(false);

    private void OnCopyCodeClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: MessagePart part } button)
            _ = ChatTextBlock.CopyTextAsync(button, part.Content);
    }

    private void OnApplyClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string code)
            _vm?.ApplyToActiveFileAsync(code).ConfigureAwait(false);
    }

    private void OnApproveClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ChatMessageViewModel vm }) vm.Approve();
    }

    private void OnRejectClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ChatMessageViewModel vm }) vm.Reject();
    }

    private void OnEgressSendClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ChatMessageViewModel message }) _vm?.ConfirmEgressAsync(message).ConfigureAwait(false);
    }

    private void OnEgressCancelClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ChatMessageViewModel message }) _vm?.DeclineEgress(message);
    }
}
