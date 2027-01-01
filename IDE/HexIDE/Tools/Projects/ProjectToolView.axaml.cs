using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

namespace HexIDE.Tools;

public partial class ProjectToolView : UserControl
{
    public ProjectToolView()
    {
        InitializeComponent();
        ProjectTree.AddHandler(KeyDownEvent, MoveToTreeEnd, RoutingStrategies.Tunnel);
    }

    private void MoveToTreeEnd(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Home or Key.End)) return;
        e.Handled = true;
        if (e.KeyModifiers != KeyModifiers.None || ProjectTree.ItemCount == 0) return;

        var row = ProjectTree.ContainerFromIndex(e.Key == Key.Home ? 0 : ProjectTree.ItemCount - 1) as TreeViewItem;
        if (e.Key == Key.End)
            while (row is { IsExpanded: true, ItemCount: > 0 } && row.ContainerFromIndex(row.ItemCount - 1) is TreeViewItem child)
                row = child;
        if (row is null) return;

        ProjectTree.SelectedItem = row.DataContext;
        row.Focus(NavigationMethod.Directional);
        // An expanded item's bounds include its children. Bring its header into view.
        ((Control?)row.HeaderPresenter ?? row).BringIntoView();
    }

    private void TreeView_OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control c &&
            c.FindAncestorOfType<TreeViewItem>(true) != null)
        {
            if (DataContext is ProjectToolViewModel vm)
            {
                vm.OpenSelected();
            }
        }
    }
}
