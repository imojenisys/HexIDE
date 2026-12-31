using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Input.Platform;
using Avalonia.Labs.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using Dock.Model.Core;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Keymaps;
using HexIDE.Projects;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Tools;
using HexIDE.Utils;
using HexIDE.VisualDesigner;
using HexIDE.VisualDesigner.Views;

namespace HexIDE.Integration.Tests.Controls;

public class FloatingShortcutTests : IDisposable
{
    private readonly LayoutSaveRedirect layouts = new();
    private static RawInputModifiers CommandKey => OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;

    public void Dispose() => layouts.Dispose();

    [AvaloniaTheory]
    [InlineData(Key.F5, PhysicalKey.F5)]
    [InlineData(Key.F8, PhysicalKey.F8)]
    public Task Run_and_Step_into_start_the_project_from_floating_Immediate(Key key, PhysicalKey physical) => WithWorkspace(async (setup, window) =>
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode("Sub Main()\r\n    Debug.Print 12345\r\nEnd Sub\r\n");
        project.AddModule(module);
        setup.ProjectManager.AddProject(project);

        var host = await Float(setup.Root, setup.Root.Immediate);
        FocusImmediate(host);
        Press(host, key, physical);
        await Settle(window);

        if (key == Key.F5) setup.Root.Immediate.Document.Text.Should().Contain("12345");
        else setup.ProjectRunnerService.CanContinueProject.Should().BeTrue();
    });

    [AvaloniaFact]
    public Task F2_opens_the_Object_Browser_and_activates_the_workspace() => WithWorkspace(async (setup, window) =>
    {
        var host = await Float(setup.Root, setup.Root.Immediate);
        FocusImmediate(host);
        Deactivate(window);
        Press(host, Key.F2, PhysicalKey.F2);
        await Settle(window);

        setup.DocumentDockService.ActiveTab.Should().BeSameAs(setup.Root.ObjectBrowser);
        window.IsActive.Should().BeTrue();
        window.FocusManager!.GetFocusedElement().Should().BeOfType<TextBox>();
    });

    [AvaloniaTheory]
    [InlineData(Key.F4, PhysicalKey.F4, false, typeof(PropertiesToolView))]
    [InlineData(Key.R, PhysicalKey.R, true, typeof(ProjectToolView))]
    [InlineData(Key.G, PhysicalKey.G, true, typeof(ImmediateToolView))]
    public Task Tool_shortcuts_give_the_destination_pane_the_keyboard(Key key, PhysicalKey physical, bool command, Type viewType) =>
        WithWorkspace(async (setup, window) =>
        {
            var vm = setup.Root;
            setup.ProjectManager.AddProject(new ProjectDefinition(VBProjectType.EXE, "P"));
            var source = key == Key.G ? await Float(vm, vm.ProjectExplorer) : await Float(vm, vm.Immediate);
            if (key == Key.G)
                source.GetVisualDescendants().OfType<TreeViewItem>().First().Focus().Should().BeTrue();
            else FocusImmediate(source);
            Deactivate(window);
            Press(source, key, physical, command ? CommandKey : RawInputModifiers.None);
            await Settle(window);

            window.IsActive.Should().BeTrue();
            var focus = window.FocusManager!.GetFocusedElement().Should().BeAssignableTo<Control>().Which;
            focus.GetSelfAndVisualAncestors().Should().Contain(v => v.GetType() == viewType);
        });

    [AvaloniaFact]
    public Task Find_from_the_floating_Project_Explorer_opens_the_workspace_find_window() => WithWorkspace(async (setup, window) =>
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        project.AddModule(module);
        setup.ProjectManager.AddProject(project);
        setup.EditorService.EditCode(module);
        await Settle(window);
        var host = await Float(setup.Root, setup.Root.ProjectExplorer);
        host.GetVisualDescendants().OfType<TreeViewItem>().First().Focus().Should().BeTrue();
        var desktop = Substitute.For<IClassicDesktopStyleApplicationLifetime>();
        desktop.MainWindow.Returns(window);
        desktop.Windows.Returns(_ => new[] { window }.Concat(window.OwnedWindows).ToArray());
        var app = Application.Current!;
        var previous = app.ApplicationLifetime;
        var lifetime = typeof(Application).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(IApplicationLifetime));
        lifetime.SetValue(app, desktop);
        try
        {
            Press(host, Key.F, PhysicalKey.F, CommandKey);
            await Settle(window);

            var find = window.OwnedWindows.Where(w => !ReferenceEquals(w, host)).Should().ContainSingle().Subject;
            var view = find.GetVisualDescendants().OfType<FindReplaceView>().Single();
            view.FindControl<TextBox>("FindWhat")!.IsFocused.Should().BeTrue();
        }
        finally
        {
            foreach (var find in window.OwnedWindows.Where(w => !ReferenceEquals(w, host)).ToArray()) find.Close();
            lifetime.SetValue(app, previous);
        }
    });

    [AvaloniaFact]
    public Task Immediate_keeps_its_own_Find_when_the_workspace_can_also_search() => WithWorkspace(async (setup, window) =>
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        project.AddModule(module);
        setup.ProjectManager.AddProject(project);
        setup.EditorService.EditCode(module);
        await Settle(window);

        void Check(Window target)
        {
            var editor = FocusImmediate(target);
            Press(target, Key.F, PhysicalKey.F, CommandKey);
            editor.SearchPanel!.IsClosed.Should().BeFalse();
            editor.SearchPanel.Close();
        }

        Check(window);
        Check(await Float(setup.Root, setup.Root.Immediate));
    });

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task View_Code_and_View_Object_use_the_floating_Explorer_selection(bool designer) => WithWorkspace(async (setup, window) =>
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var other = new FormDefinition(project, FormComponentClass.Instance, "OtherForm");
        var selected = new FormDefinition(project, FormComponentClass.Instance, "SelectedForm");
        project.AddForm(other);
        project.AddForm(selected);
        setup.ProjectManager.AddProject(project);
        setup.EditorService.EditCode(other);
        await Settle(window);
        var tool = setup.Root.ProjectExplorer;
        var host = await Float(setup.Root, tool);
        var selectedRow = tool.LoadedProjects.Single().Elements.OfType<FormViewModel>().Single(row => row.FormDefinition == selected);
        tool.SelectedItem = selectedRow;
        var row = host.GetVisualDescendants().OfType<TreeViewItem>().Single(item => ReferenceEquals(item.DataContext, selectedRow));
        row.Focus().Should().BeTrue();
        Deactivate(window);
        Press(host, Key.F7, PhysicalKey.F7, designer ? RawInputModifiers.Shift : RawInputModifiers.None);
        await Settle(window);

        var document = setup.DocumentDockService.ActiveDocument;
        document.Should().BeOfType(designer ? typeof(FormEditViewModel) : typeof(CodeEditorViewModel));
        document!.OpenDocument!.Definition.Should().BeSameAs(selected);
        window.IsActive.Should().BeTrue();
        var focus = window.FocusManager!.GetFocusedElement().Should().BeAssignableTo<Control>().Which;
        focus.GetSelfAndVisualAncestors().OfType<UserControl>().Should().Contain(view => ReferenceEquals(view.DataContext, document));
    });

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Save_from_Immediate_keeps_the_floating_windows_keyboard(bool grouped) => WithWorkspace(async (setup, window) =>
    {
        var path = Path.Combine(layouts.Folder.FullName, "P.vbp");
        File.WriteAllText(path, "Type=Exe\r\nName=\"P\"\r\n");
        var groupPath = Path.Combine(layouts.Folder.FullName, "SavedGroup.vbg");
        if (grouped)
        {
            File.WriteAllText(Path.Combine(layouts.Folder.FullName, "Q.vbp"), "Type=Exe\r\nName=\"Q\"\r\n");
            File.WriteAllText(groupPath, "VBGROUP 5.0\r\nProject=Q.vbp\r\nStartupProject=P.vbp\r\n");
        }
        await setup.ProjectService.OpenProject(grouped ? groupPath : path);
        var projects = setup.ProjectManager;
        var order = projects.LoadedProjects.Select(p => p.Name).ToArray();
        var project = projects.StartupProject!;
        setup.EditorService.EditProjectFile(new ProjectFileSource(project));
        var tab = setup.DocumentDockService.ActiveDocument.Should().BeOfType<ProjectFileDocumentViewModel>().Which;
        tab.Document.Insert(tab.Document.TextLength, "Title=\"Saved\"\r\n");

        var host = await Float(setup.Root, setup.Root.Immediate);
        var editor = FocusImmediate(host);
        Deactivate(window);
        Press(host, Key.S, PhysicalKey.S, CommandKey);
        await Settle(window);

        File.ReadAllText(path).Should().Contain("Title=\"Saved\"");
        projects.StartupProject!.Name.Should().Be("P");
        projects.LoadedProjects.Select(p => p.Name).Should().Equal(order);
        if (grouped)
        {
            order.Should().HaveCount(2);
            projects.CurrentGroup!.Name.Should().Be("SavedGroup");
            projects.CurrentGroup.AbsolutePath.Should().Be(groupPath);
        }
        tab.IsModified.Should().BeFalse();
        setup.ProjectService.FirstUnsavedProjectName().Should().BeNull();
        host.FocusManager!.GetFocusedElement().Should().BeSameAs(editor.TextArea);
        window.IsActive.Should().BeFalse();
    });

    [AvaloniaFact]
    public Task Immediate_handles_typing_Undo_Enter_and_Copy_in_both_places() => WithWorkspace(async (setup, window) =>
    {
        async Task Check(Window target)
        {
            var editor = FocusImmediate(target);
            editor.Text = "";
            editor.Document.UndoStack.ClearAll();
            target.KeyTextInput("?1");
            editor.Text.Should().Be("?1");
            Press(target, Key.Z, PhysicalKey.Z, CommandKey);
            editor.Text.Should().BeEmpty();
            target.KeyTextInput("?2");
            editor.Select(0, 2);
            await target.Clipboard!.ClearAsync();
            Press(target, Key.C, PhysicalKey.C, CommandKey);
            (await target.Clipboard.TryGetTextAsync()).Should().Be("?2");
            Press(target, Key.Enter, PhysicalKey.Enter);
            editor.Text.ReplaceLineEndings("\n").Should().Be($"?2\n{setup.Root.Immediate.BreakModeOnlyNote}\n");
        }

        await Check(window);
        await Check(await Float(setup.Root, setup.Root.Immediate));
    });

    [AvaloniaFact]
    public Task The_tree_gets_its_keys_before_the_shell_in_both_places() => WithWorkspace(async (setup, window) =>
    {
        setup.ProjectManager.AddProject(new ProjectDefinition(VBProjectType.EXE, "P"));
        var tool = setup.Root.ProjectExplorer;
        await Settle(window);
        void Check(Window target)
        {
            var tree = target.GetVisualDescendants().OfType<ProjectToolView>().Single()
                .GetVisualDescendants().OfType<TreeView>().Single();
            var keys = new List<Key>();
            foreach (var key in new[] { Key.F2, Key.Delete, Key.A })
                tree.KeyBindings.Add(new KeyBinding { Gesture = new KeyGesture(key), Command = new DelegateCommand(() => keys.Add(key)) });
            tree.GetVisualDescendants().OfType<TreeViewItem>().First().Focus().Should().BeTrue();
            Press(target, Key.F2, PhysicalKey.F2);
            Press(target, Key.Delete, PhysicalKey.Delete);
            Press(target, Key.A, PhysicalKey.A, symbol: "a");
            keys.Should().Equal(Key.F2, Key.Delete, Key.A);
            setup.DocumentDockService.ActiveTab.Should().NotBeSameAs(setup.Root.ObjectBrowser);
        }

        Check(window);
        Check(await Float(setup.Root, tool));
    });

    [AvaloniaFact]
    public Task A_list_keeps_Copy_ahead_of_an_addin_shortcut_in_both_places() => WithWorkspace(async (setup, window) =>
    {
        setup.Root.CallStack.Frames = [new CallStackRow("Module1.Main", 1, "Module1.Main")];
        setup.Root.OpenCallStackTool();
        await Settle(window);
        var gesture = new KeyGesture(Key.C, OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control);
        var shellCalls = 0;
        using var registration = setup.HexIdeHost.RegisterCommand("test", "Test", () => shellCalls++, gesture.ToString());

        void Check(Window target)
        {
            var list = target.GetVisualDescendants().OfType<CallStackToolView>().Single()
                .GetVisualDescendants().OfType<ListBox>().Single();
            var copies = 0;
            var copy = new KeyBinding { Gesture = gesture, Command = new DelegateCommand(() => copies++) };
            list.KeyBindings.Add(copy);
            try
            {
                list.GetVisualDescendants().OfType<ListBoxItem>().Single().Focus().Should().BeTrue();
                Press(target, Key.C, PhysicalKey.C, CommandKey);
                copies.Should().Be(1);
                shellCalls.Should().Be(0);
            }
            finally { list.KeyBindings.Remove(copy); }
        }

        Check(window);
        Check(await Float(setup.Root, setup.Root.CallStack));
    });

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Tool_input_then_addin_then_shell_have_the_same_priority(bool floating) => WithWorkspace(async (setup, window) =>
    {
        var target = floating ? await Float(setup.Root, setup.Root.Immediate) : window;
        var editor = FocusImmediate(target);
        var toolKeyCalls = 0;
        var shellKeyCalls = 0;
        using var enter = setup.HexIdeHost.RegisterCommand("enter", "Enter", () => toolKeyCalls++, "Enter");
        using var letter = setup.HexIdeHost.RegisterCommand("letter", "Letter", () => toolKeyCalls++, "A");
        using var shell = setup.HexIdeHost.RegisterCommand("shell", "Shell", () => shellKeyCalls++, "F2");

        Press(target, Key.A, PhysicalKey.A, symbol: "a");
        target.KeyTextInput("a");
        Press(target, Key.Enter, PhysicalKey.Enter);
        Press(target, Key.F2, PhysicalKey.F2);

        using var assertions = new AwesomeAssertions.Execution.AssertionScope();
        editor.Text.ReplaceLineEndings("\n").Should().Be($"a\n{setup.Root.Immediate.BreakModeOnlyNote}\n");
        toolKeyCalls.Should().Be(0);
        shellKeyCalls.Should().Be(1);
        setup.DocumentDockService.ActiveTab.Should().NotBeSameAs(setup.Root.ObjectBrowser);
    });

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Changed_keymap_and_addin_reach_existing_and_new_hosts(bool floatFirst) => WithWorkspace(async (setup, window) =>
    {
        var host = floatFirst ? await Float(setup.Root, setup.Root.Immediate) : null;
        var original = CommandKeyMapping.Table.Values.ToDictionary(command => command, command => command.Gestures.ToArray());
        try
        {
            File.WriteAllText(Path.Combine(layouts.Folder.FullName, "Custom.json"),
                """{"name":"Custom","bindings":{"OpenObjectBrowserCommand":"F24"}}""");
            new KeymapService(layouts.Folder.FullName).Apply("Custom");
            var calls = 0;
            using var registration = setup.HexIdeHost.RegisterCommand("test", "Test", () => calls++, "F23");
            host ??= await Float(setup.Root, setup.Root.Immediate);
            FocusImmediate(host);
            using var assertions = new AwesomeAssertions.Execution.AssertionScope();
            Press(host, Key.F23, PhysicalKey.F23);
            calls.Should().Be(1);
            registration.Dispose();
            Press(host, Key.F23, PhysicalKey.F23);
            calls.Should().Be(1);
            Press(host, Key.F2, PhysicalKey.F2);
            setup.DocumentDockService.ActiveTab.Should().NotBeSameAs(setup.Root.ObjectBrowser);
            Press(host, Key.F24, PhysicalKey.F24);
            setup.DocumentDockService.ActiveTab.Should().BeSameAs(setup.Root.ObjectBrowser);
        }
        finally
        {
            foreach (var (command, gestures) in original) command.Gestures = gestures.ToList();
        }
    });

    [AvaloniaFact]
    public Task Dock_and_refloat_keep_a_single_shortcut_route_and_dialogs_have_none() => WithWorkspace(async (setup, window) =>
    {
        var calls = 0;
        using var registration = setup.HexIdeHost.RegisterCommand("test", "Test", () => calls++, "F23");
        var old = await Float(setup.Root, setup.Root.Immediate);
        FocusImmediate(old);
        Press(old, Key.F23, PhysicalKey.F23);
        old.Close();
        await Settle(window);
        CommandManager.GetCommandBindings(old).Should().BeEmpty();
        FocusImmediate(window);
        Press(window, Key.F23, PhysicalKey.F23);
        var current = await Float(setup.Root, setup.Root.Immediate);
        FocusImmediate(current);
        Press(current, Key.F23, PhysicalKey.F23);
        calls.Should().Be(3);

        var input = new TextBox();
        var dialog = new Window { Content = input };
        try
        {
            _ = dialog.ShowDialog(window);
            input.Focus().Should().BeTrue();
            Press(dialog, Key.F23, PhysicalKey.F23);
            Press(dialog, Key.F2, PhysicalKey.F2);
            calls.Should().Be(3);
            setup.DocumentDockService.ActiveTab.Should().NotBeSameAs(setup.Root.ObjectBrowser);
        }
        finally { dialog.Close(); }
    });

    [AvaloniaFact]
    public Task Alt_and_the_File_mnemonic_open_the_workspaces_menu() => WithWorkspace(async (setup, window) =>
    {
        var menu = window.GetVisualDescendants().OfType<Menu>().Single();
        var file = menu.Items.OfType<MenuItem>().First();
        var mnemonic = file.GetVisualDescendants().OfType<AccessText>().Single().AccessKey;
        mnemonic.Should().BeEquivalentTo("F");
        var host = await Float(setup.Root, setup.Root.Immediate);
        FocusImmediate(host);
        Deactivate(window);
        host.KeyPress(Key.LeftAlt, RawInputModifiers.Alt, PhysicalKey.AltLeft, null);
        Press(host, Key.F, PhysicalKey.F, RawInputModifiers.Alt, mnemonic);
        window.KeyRelease(Key.LeftAlt, RawInputModifiers.None, PhysicalKey.AltLeft, null);
        await Settle(window);

        file.IsSubMenuOpen.Should().BeTrue();
        window.IsActive.Should().BeTrue();
        menu.Close();
    });

    private async Task WithWorkspace(Func<DISetup, Window, Task> check)
    {
        await using var owned = new RealComposition();
        var app = Application.Current!;
        var locator = new ViewLocator();
        var dictionaries = app.Resources.MergedDictionaries;
        var savedDictionaries = dictionaries.ToArray();
        owned.Composition.LocalizationService.Apply("en");
        var vm = layouts.Root(owned);
        vm.ResetWindowLayout();
        vm.SetToolWindowVisible("Toolbox", false).Error.Should().BeNull();
        var window = new MainWindow { DataContext = vm, Width = 1200, Height = 800 };
        var previous = Static.StartupProjectHook;
        var main = Static.MainView;
        Static.StartupProjectHook = (_, _) => Task.CompletedTask;
        Static.MainView = window.MainView;
        app.DataTemplates.Add(locator);
        try
        {
            window.Show();
            vm.OpenImmediateTool();
            await Settle(window);
            window.Placed.IsCompletedSuccessfully.Should().BeTrue();
            await check(owned.Composition, window);
        }
        finally
        {
            Static.StartupProjectHook = previous;
            owned.Composition.ProjectRunnerService.EndProject();
            owned.Composition.ProjectManager.UnloadAllProjects();
            foreach (var host in window.OwnedWindows.ToArray()) host.Close();
            window.Close();
            window.DataContext = null;
            Static.MainView = main;
            app.DataTemplates.Remove(locator);
            dictionaries.Clear();
            foreach (var dictionary in savedDictionaries) dictionaries.Add(dictionary);
        }
    }

    private static async Task<Window> Float(MainViewViewModel vm, IDockable tool)
    {
        vm.Layout.Factory!.FloatDockable(tool);
        var host = (Window)vm.Layout.Windows!.Single().Host!;
        await Settle(host);
        return host;
    }

    private static TextEditor FocusImmediate(Window window)
    {
        var editor = window.GetVisualDescendants().OfType<ImmediateToolView>().Single()
            .GetVisualDescendants().OfType<TextEditor>().Single();
        editor.TextArea.Focus().Should().BeTrue();
        return editor;
    }

    private static void Deactivate(Window window) =>
        // Headless activation leaves peer windows active (see ToolFloatingTests).
        typeof(WindowBase).GetMethod("HandleDeactivated", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(window, null);

    private static void Press(Window window, Key key, PhysicalKey physical, RawInputModifiers modifiers = RawInputModifiers.None, string? symbol = null)
    {
        window.KeyPress(key, modifiers, physical, symbol);
        window.KeyRelease(key, modifiers, physical, symbol);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task Settle(Window window)
    {
        for (var i = 0; i < 4; i++)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
