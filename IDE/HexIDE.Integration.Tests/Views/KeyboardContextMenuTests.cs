using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Labs.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using HexIDE.Bookmarks;
using HexIDE.Debugging;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Lsp;
using HexIDE.Projects;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.Tools;
using HexIDE.Utils;

namespace HexIDE.Integration.Tests.Views;

public class KeyboardContextMenuTests
{
    [AvaloniaTheory]
    [InlineData("code", "elsewhere", 1)]
    [InlineData("code", "rest", 1)]
    [InlineData("code", "one pixel", 1.5)]
    [InlineData("code", "five pixels", 1)]
    [InlineData("code", "click", 1)]
    [InlineData("code", "right click", 1)]
    [InlineData("project", "elsewhere", 1)]
    [InlineData("project", "rest", 1)]
    [InlineData("project", "one pixel", 1)]
    [InlineData("project", "five pixels", 1.5)]
    [InlineData("project", "click", 1)]
    [InlineData("project", "right click", 1)]
    [InlineData("watches", "elsewhere", 1)]
    [InlineData("watches", "rest", 1)]
    [InlineData("watches", "one pixel", 1)]
    [InlineData("watches", "five pixels", 1)]
    [InlineData("watches", "click", 1)]
    [InlineData("watches", "right click", 1)]
    public void A_context_menu_chooses_by_the_input_that_opened_it(string surface, string pointer, double scaling)
    {
        using var scene = new Scene(surface, scaling);
        scene.Open();
        var entries = scene.Entries.Where(item => item.IsEffectivelyVisible).ToArray();
        var first = entries.First(item => item.IsEffectivelyEnabled);
        // Watches has only three entries.
        var under = entries[Math.Min(3, entries.Length - 1)];
        under.IsEffectivelyEnabled.Should().BeTrue();
        under.Should().NotBeSameAs(first);
        var there = scene.Middle(under);
        scene.Press(Key.Escape, PhysicalKey.Escape);
        scene.IsOpen.Should().BeFalse();

        if (pointer == "right click")
        {
            scene.Window.MouseDown(scene.OwnerPoint, MouseButton.Right);
            scene.Window.MouseUp(scene.OwnerPoint, MouseButton.Right);
            scene.Settle();
            scene.IsOpen.Should().BeTrue();
            scene.Entries.Should().OnlyContain(item => !item.IsSelected);
            scene.Window.MouseMove(scene.Middle(under));
            scene.Settle();
            under.IsFocused.Should().BeTrue();
            return;
        }

        scene.Window.MouseMove(pointer == "elsewhere" ? new Point(780, 10) : there);
        scene.Settle();
        scene.Open();
        scene.Middle(under).Should().Be(there);
        if (pointer != "elsewhere")
        {
            scene.Window.MouseMove(there); // A platform can report the same position when the popup opens.
            scene.Settle();
            under.IsPointerOver.Should().BeTrue();
        }

        var chosen = new List<int>();
        for (var index = 0; index < entries.Length; index++)
        {
            var itemIndex = index;
            entries[index].AddHandler(MenuItem.ClickEvent, (_, _) => chosen.Add(itemIndex), handledEventsToo: true);
        }
        if (pointer == "click")
        {
            scene.Window.MouseDown(there, MouseButton.Left);
            scene.Window.MouseUp(there, MouseButton.Left);
        }
        else
        {
            if (pointer is "one pixel" or "five pixels")
            {
                scene.Window.MouseMove(there + new Point((pointer == "one pixel" ? 1 : 5) / scaling, 0));
                scene.Settle();
            }
            var expected = pointer == "five pixels" ? under : first;
            expected.IsFocused.Should().BeTrue("entry {0} should have focus", Array.IndexOf(entries, expected) + 1);
            expected.IsSelected.Should().BeTrue();
            scene.Press(Key.Enter, PhysicalKey.Enter);
        }
        scene.Settle();
        if (pointer is "click" or "five pixels" && under.Items.Count > 0)
        {
            under.IsSubMenuOpen.Should().BeTrue();
            chosen.Should().BeEmpty();
        }
        else
            chosen.Should().Equal(Array.IndexOf(entries, pointer is "click" or "five pixels" ? under : first));
    }

    [AvaloniaTheory]
    [InlineData("code")]
    [InlineData("watches")]
    public void A_disabled_first_entry_is_skipped_under_a_resting_mouse(string surface)
    {
        using var scene = new Scene(surface, 1);
        scene.Entries[0].IsEnabled = false;
        scene.Open();
        var visible = scene.Entries.Where(item => item.IsEffectivelyVisible).ToArray();
        var first = visible.First(item => item.IsEffectivelyEnabled);
        var under = visible[Math.Min(3, visible.Length - 1)];
        var there = scene.Middle(under);
        scene.Press(Key.Escape, PhysicalKey.Escape);
        scene.Window.MouseMove(there);
        scene.Open();
        scene.Window.MouseMove(there);
        scene.Settle();

        under.IsPointerOver.Should().BeTrue();
        first.IsFocused.Should().BeTrue();
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter, PhysicalKey.Enter)]
    [InlineData(Key.Space, PhysicalKey.Space)]
    public void A_toolbar_button_keeps_the_first_item_when_opened_by_key(Key key, PhysicalKey physical)
    {
        CommandManager.InvalidateRequerySuggested();
        var first = new MenuItem { Header = "First" };
        var under = new MenuItem { Header = "Second" };
        var flyout = new MenuFlyout { Items = { first, under } };
        var button = new Button { Content = "Open", Flyout = flyout };
        var panel = new StackPanel { Children = { button } };
        var window = new Window { Content = panel, Width = 400, Height = 300 };
        try
        {
            window.Show();
            Open();
            var there = window.PointToClient(under.PointToScreen(new Point(20, under.Bounds.Height / 2)));
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            flyout.IsOpen.Should().BeFalse();
            window.MouseMove(there);
            Open();
            window.MouseMove(there);
            Dispatcher.UIThread.RunJobs();

            under.IsPointerOver.Should().BeTrue();
            first.IsFocused.Should().BeTrue();
        }
        finally { window.Close(); }

        void Open()
        {
            button.Focus().Should().BeTrue();
            window.KeyPress(key, RawInputModifiers.None, physical, null);
            window.KeyRelease(key, RawInputModifiers.None, physical, null);
            Dispatcher.UIThread.RunJobs();
            flyout.IsOpen.Should().BeTrue();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Right_opens_the_Project_submenu_on_its_first_entry(bool byPointer)
    {
        using var scene = new Scene("project", 1);
        scene.Open(byPointer);
        var branch = scene.Entries.Single(item => item.Items.Count > 0);
        var children = branch.Items.OfType<MenuItem>().ToArray();
        var enabled = scene.Entries.Where(item => item.IsEffectivelyVisible && item.IsEffectivelyEnabled).ToArray();
        var steps = Array.IndexOf(enabled, branch) + (byPointer ? 1 : 0);
        for (var i = 0; i < steps; i++)
            scene.Press(Key.Down, PhysicalKey.ArrowDown);
        branch.IsFocused.Should().BeTrue();
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        branch.IsSubMenuOpen.Should().BeTrue();
        var there = scene.Middle(children[2]);
        scene.Press(Key.Left, PhysicalKey.ArrowLeft);
        branch.IsFocused.Should().BeTrue();
        branch.IsSubMenuOpen.Should().BeFalse();
        scene.Window.MouseMove(there);
        scene.Settle();
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        branch.IsSubMenuOpen.Should().BeTrue();

        scene.Middle(children[2]).Should().Be(there);
        scene.Window.MouseMove(there);
        scene.Settle();
        children[2].IsPointerOver.Should().BeTrue();
        children[0].IsFocused.Should().BeTrue();
    }

    private sealed class Scene : IDisposable
    {
        private readonly Control focus;
        private readonly MenuFlyout? flyout;
        private readonly ContextMenu? menu;
        private readonly CodeEditorViewModel? editorModel;
        public Window Window { get; }
        public MenuItem[] Entries => (flyout?.Items ?? menu!.Items).OfType<MenuItem>().ToArray();
        public bool IsOpen => flyout?.IsOpen ?? menu!.IsOpen;
        public Point OwnerPoint => focus.TranslatePoint(new Point(36, 10), Window)!.Value;

        public Scene(string surface, double scaling)
        {
            CommandManager.InvalidateRequerySuggested();
            var localization = new LocalizationService();
            localization.Apply("en");
            Control view;
            TextEditor? codeEditor = null;
            if (surface == "code")
            {
                var settings = Substitute.For<ISettingsService>();
                settings.TabWidth.Returns(4);
                var client = Substitute.For<ILspClient>();
                client.IsRunning.Returns(true);
                editorModel = new CodeEditorViewModel(Substitute.For<IWindowManager>(), Substitute.For<IEditorService>(),
                    Substitute.For<IProjectService>(), Substitute.For<IEventBus>(), client, settings,
                    Substitute.For<IStatusBarService>(), new BookmarkService(), new BreakpointService(),
                    Substitute.For<IDebugController>(), new RunScope(), localization);
                var module = new ModuleDefinition(new ProjectDefinition(VBProjectType.EXE, "P"), "Main", ModuleKind.StandardModule);
                module.UpdateCode("Sub Main()\r\nEnd Sub\r\n");
                editorModel.Initialize(module);
                view = new CodeEditorView { DataContext = editorModel };
                codeEditor = view.FindControl<TextEditor>("TextEditor")!;
            }
            else if (surface == "project")
            {
                var project = new ProjectDefinition(VBProjectType.EXE, "P");
                var form = new FormDefinition(project, FormComponentClass.Instance, "Form1");
                project.AddForm(form);
                var events = new EventBus();
                var editor = Substitute.For<IEditorService>();
                var manager = new ProjectManager(editor, events);
                manager.AddProject(project);
                var vm = new ProjectToolViewModel(new RunScope(), manager, events, Substitute.For<IProjectService>(), editor, localization);
                view = new ProjectToolView { DataContext = vm };
            }
            else
            {
                var watches = new WatchService();
                watches.Add(new WatchExpression("total", WatchType.Expression, "Main"));
                var vm = new WatchesToolViewModel(localization, watches, Substitute.For<IDebugController>(), Substitute.For<IWindowManager>());
                vm.SelectedItem = vm.Rows.Single();
                view = new WatchesToolView { DataContext = vm };
            }

            Window = new Window { Content = view, Width = 800, Height = 600 };
            Window.Show();
            Window.SetRenderScaling(scaling);
            Settle();
            if (codeEditor is not null)
            {
                focus = codeEditor.TextArea;
                flyout = (MenuFlyout)codeEditor.ContextFlyout!;
            }
            else if (surface == "project")
            {
                var tree = view.FindControl<TreeView>("ProjectTree")!;
                flyout = (MenuFlyout)tree.ContextFlyout!;
                focus = tree.GetVisualDescendants().OfType<TreeViewItem>().Single(item => item.DataContext is FormViewModel);
                tree.SelectedItem = focus.DataContext;
            }
            else
            {
                var tree = view.GetVisualDescendants().OfType<TreeView>().Single();
                menu = tree.ContextMenu!;
                focus = tree.GetVisualDescendants().OfType<TreeViewItem>().Single();
            }
            // Keep unrelated commands from opening dialogs. Their enabled state still comes from the view.
            foreach (var item in Entries.Concat(Entries.SelectMany(item => item.Items.OfType<MenuItem>())))
            {
                if (item.Command is not { } command) continue;
                item.Command = new DelegateCommand(() => { }, () => command.CanExecute(item.CommandParameter));
            }
        }

        public void Open(bool byPointer = false)
        {
            focus.Focus().Should().BeTrue();
            if (byPointer)
            {
                Window.MouseDown(OwnerPoint, MouseButton.Right);
                Window.MouseUp(OwnerPoint, MouseButton.Right);
                Settle();
            }
            else
                Press(Key.Apps, PhysicalKey.ContextMenu);
            IsOpen.Should().BeTrue();
        }

        public Point Middle(MenuItem item) => Window.PointToClient(item.PointToScreen(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2)));

        public void Press(Key key, PhysicalKey physical)
        {
            Window.KeyPress(key, RawInputModifiers.None, physical, null);
            Window.KeyRelease(key, RawInputModifiers.None, physical, null);
            Settle();
        }

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose()
        {
            flyout?.Hide();
            menu?.Close();
            Window.Close();
            editorModel?.Dispose();
        }
    }
}
