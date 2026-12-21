using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace HexIDE.Integration.Tests.Controls;

/// <summary>
/// Spike for #7491's design §4 (tasks.md 1.1): can a subtree keep the core's type-keyed control theme while its window
/// carries a look's theme for the same type? Scratch only: not for merging.
/// </summary>
public class LookScopeSpikeTests
{
    private const string LookMarker = "LookMarker";

    private static ControlTheme LookTheme<T>() where T : TemplatedControl => new(typeof(T))
    {
        Setters =
        {
            new Setter(TemplatedControl.TemplateProperty,
                new FuncControlTemplate<T>((_, _) => new Border { Name = LookMarker, Background = Brushes.Red, MinWidth = 10, MinHeight = 10 })),
        },
    };

    private static bool HasLook(Control control) =>
        control.GetVisualDescendants().OfType<Border>().Any(border => border.Name == LookMarker);

    private static ControlTheme CoreTheme(System.Type type)
    {
        Application.Current!.TryGetResource(type, Application.Current.ActualThemeVariant, out var value).Should().BeTrue();
        return value.Should().BeOfType<ControlTheme>().Subject;
    }

    /// <summary>A window with the look merged before anything attaches, as the design's §4 would do it.</summary>
    private static Window LookedWindow(params Control[] children)
    {
        var window = new Window { Width = 300, Height = 200 };
        window.Resources[typeof(Button)] = LookTheme<Button>();
        var panel = new StackPanel();
        foreach (var child in children)
            panel.Children.Add(child);
        window.Content = panel;
        return window;
    }

    /// <summary>A core-look scope: the core's themes in its own resources before its child attaches.</summary>
    private static Border CoreScope(Control child)
    {
        var scope = new Border();
        scope.Resources[typeof(Button)] = CoreTheme(typeof(Button));
        scope.Child = child;
        return scope;
    }

    private static void Show(params Window[] windows)
    {
        foreach (var window in windows)
        {
            window.Show();
            window.UpdateLayout();
        }
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void A_scope_keeps_the_core_theme_inside_a_window_with_a_look()
    {
        var outside = new Button { Content = "outside" };
        var inside = new Button { Content = "inside" };
        var window = LookedWindow(outside, CoreScope(inside));
        Show(window);
        try
        {
            HasLook(outside).Should().BeTrue("the window's look should reach a button outside the scope");
            HasLook(inside).Should().BeFalse("the scope should keep the core theme");
            inside.GetVisualDescendants().OfType<ContentPresenter>().Should().NotBeEmpty("the core template should have applied");
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void A_control_keyed_on_its_base_type_takes_the_scope_too()
    {
        // VB6's controls set StyleKeyOverride to their base Avalonia type, as this one does.
        var outside = new BaseKeyedButton { Content = "vb" };
        var inside = new BaseKeyedButton { Content = "vb" };
        var window = LookedWindow(outside, CoreScope(inside));
        Show(window);
        try
        {
            HasLook(outside).Should().BeTrue();
            HasLook(inside).Should().BeFalse();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void A_window_without_the_look_is_untouched()
    {
        // A running program's window is its own root: a look merged into the IDE's windows never reaches it.
        var ideButton = new Button { Content = "ide" };
        var ide = LookedWindow(ideButton);
        var programButton = new Button { Content = "program" };
        var program = new Window { Width = 100, Height = 100, Content = programButton };
        Show(ide, program);
        try
        {
            HasLook(ideButton).Should().BeTrue();
            HasLook(programButton).Should().BeFalse();
        }
        finally
        {
            program.Close();
            ide.Close();
        }
    }

    [AvaloniaFact]
    public void A_look_added_after_the_content_attached_is_not_picked_up()
    {
        // Records the finding behind design §7's "at start-up only": implicit themes aren't looked up again.
        var button = new Button { Content = "late" };
        var window = new Window { Width = 100, Height = 100, Content = button };
        window.Resources[typeof(Button)] = LookTheme<Button>();
        Show(window);
        try
        {
            HasLook(button).Should().BeFalse();
        }
        finally { window.Close(); }
    }

    private sealed class BaseKeyedButton : Button
    {
        protected override System.Type StyleKeyOverride => typeof(Button);
    }
}
