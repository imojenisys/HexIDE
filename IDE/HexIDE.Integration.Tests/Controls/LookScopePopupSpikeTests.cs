using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace HexIDE.Integration.Tests.Controls;

/// <summary>
/// Spike for #7491's tasks.md 1.1b: a scope around a control whose context menu opens in a popup, and a menu item pinned
/// to the core look inside a menu that has the look. The look here is the core theme plus a marker setter, so menus
/// still open under it. Scratch only: not for merging.
/// </summary>
public class LookScopePopupSpikeTests
{
    private const string Marker = "look";

    private static ControlTheme Core<T>()
    {
        Application.Current!.TryGetResource(typeof(T), Application.Current.ActualThemeVariant, out var value).Should().BeTrue();
        return value.Should().BeOfType<ControlTheme>().Subject;
    }

    /// <summary>The core theme with one marker setter added, so the control still works but shows it took the look.</summary>
    private static ControlTheme Look<T>() => new(typeof(T))
    {
        BasedOn = Core<T>(),
        Setters = { new Setter(Control.TagProperty, Marker) },
    };

    private static bool HasLook(Control control) => Equals(control.Tag, Marker);

    private static Window LookedWindow(Control content)
    {
        var window = new Window { Width = 400, Height = 300 };
        window.Resources[typeof(MenuItem)] = Look<MenuItem>();
        window.Resources[typeof(ContextMenu)] = Look<ContextMenu>();
        window.Content = content;
        return window;
    }

    private static void Pump(Window window)
    {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void A_context_menu_opened_from_inside_a_scope_keeps_the_core_theme()
    {
        var insideItem = new MenuItem { Header = "Stop" };
        var insideTarget = new Border { Width = 50, Height = 20, ContextMenu = new ContextMenu { Items = { insideItem } } };
        var scope = new Border();
        scope.Resources[typeof(MenuItem)] = Core<MenuItem>();
        scope.Resources[typeof(ContextMenu)] = Core<ContextMenu>();
        scope.Child = insideTarget;

        var outsideItem = new MenuItem { Header = "Other" };
        var outsideTarget = new Border { Width = 50, Height = 20, ContextMenu = new ContextMenu { Items = { outsideItem } } };

        var window = LookedWindow(new StackPanel { Children = { outsideTarget, scope } });
        window.Show();
        Pump(window);
        try
        {
            outsideTarget.ContextMenu!.Open(outsideTarget);
            Pump(window);
            outsideTarget.ContextMenu.IsOpen.Should().BeTrue();
            HasLook(outsideItem).Should().BeTrue("the positive control: the window's look reaches a context menu outside the scope");
            outsideTarget.ContextMenu.Close();

            insideTarget.ContextMenu!.Open(insideTarget);
            Pump(window);
            insideTarget.ContextMenu.IsOpen.Should().BeTrue();
            HasLook(insideTarget.ContextMenu).Should().BeFalse("the scope should reach the popup's menu");
            HasLook(insideItem).Should().BeFalse("the scope should reach the popup's items");
            insideItem.GetVisualDescendants().Should().NotBeEmpty("the core template should have applied");
            insideTarget.ContextMenu.Close();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void A_menu_item_pinned_by_its_Theme_keeps_the_core_theme_but_its_submenu_does_not()
    {
        var sub = new MenuItem { Header = "Sub" };
        var pinned = new MenuItem { Header = "Stop Automation", Theme = Core<MenuItem>(), Items = { sub } };
        var sibling = new MenuItem { Header = "Options" };
        var tools = new MenuItem { Header = "Tools", Items = { pinned, sibling } };
        var window = LookedWindow(new Menu { Items = { tools } });
        window.Show();
        Pump(window);
        try
        {
            tools.Open();
            Pump(window);
            tools.IsSubMenuOpen.Should().BeTrue();
            // A top-level item takes its theme from the menu's ItemContainerTheme, not from the implicit MenuItem key.
            HasLook(tools).Should().BeFalse($"theme={tools.Theme?.GetHashCode()} core={Core<MenuItem>().GetHashCode()} itemContainerTheme={((Menu)tools.Parent!).ItemContainerTheme?.GetHashCode()}");
            tools.Theme.Should().NotBeNull().And.BeSameAs(((Menu)tools.Parent!).ItemContainerTheme);
            HasLook(sibling).Should().BeTrue();
            HasLook(pinned).Should().BeFalse("a local Theme outranks the implicit one");
            pinned.Open();
            Pump(window);
            HasLook(sub).Should().BeTrue("a Theme pin covers the item only, not what it holds");
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void A_menu_item_pinned_by_its_own_resources_keeps_the_core_theme_with_its_submenu()
    {
        var sub = new MenuItem { Header = "Sub" };
        var pinned = new MenuItem { Header = "Stop Automation" };
        pinned.Resources[typeof(MenuItem)] = Core<MenuItem>();
        pinned.Items.Add(sub);
        var sibling = new MenuItem { Header = "Options" };
        var tools = new MenuItem { Header = "Tools", Items = { pinned, sibling } };
        var window = LookedWindow(new Menu { Items = { tools } });
        window.Show();
        Pump(window);
        try
        {
            tools.Open();
            Pump(window);
            HasLook(sibling).Should().BeTrue();
            HasLook(pinned).Should().BeFalse("an element's own resources are searched first");
            pinned.Open();
            Pump(window);
            HasLook(sub).Should().BeFalse("and they cover what it holds");
        }
        finally { window.Close(); }
    }
}
