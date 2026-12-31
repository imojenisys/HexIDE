using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Controls;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.Integration.Tests.Automation;
using HexIDE.Runtime;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Tools;
using HexIDE.Tools.ObjectBrowser;
using HexIDE.VisualDesigner;
using HexIDE.VisualDesigner.Views;

namespace HexIDE.Integration.Tests.Views;

public class CloseDocumentShortcutTests
{
    // VB6 SP6, #9278: docs/vb6-fidelity-oracle/what-ctrlf4-and-a-windows-x-close-in-the-ide.md.
    [AvaloniaTheory]
    [InlineData("code")]
    [InlineData("designer")]
    [InlineData("immediate")]
    [InlineData("project")]
    [InlineData("properties")]
    [InlineData("close box")]
    [InlineData("file removal")]
    public async Task Closing_the_front_document_sends_typing_to_the_next_code_window(string source)
    {
        await using var owned = new RealComposition();
        var composition = owned.Composition;
        var root = composition.Root;
        composition.KeymapService.Apply("Default");
        var window = ToolbarAutomationNameTests.ShowMainView();
        var view = (MainView)window.Content!;
        view.DataTemplates.Add(new ViewLocator());
        view.DataContext = root;
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDefinition(project, FormComponentClass.Instance, "Form1");
        var first = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        var second = new ModuleDefinition(project, "Module2", ModuleKind.StandardModule);
        project.AddForm(form);
        project.AddModule(first);
        project.AddModule(second);
        composition.ProjectManager.AddProject(project);
        var dock = composition.DocumentDockService;
        try
        {
            composition.EditorService.EditCode(first);
            await Settle();
            var firstTab = (CodeEditorViewModel)dock.ActiveDocument!;
            composition.EditorService.EditCode(second);
            await Settle();
            var secondTab = (CodeEditorViewModel)dock.ActiveDocument!;
            if (source == "designer") composition.EditorService.EditForm(form);
            await Settle();
            var closing = dock.ActiveTab!;
            Control? tool = null;
            switch (source)
            {
                case "immediate":
                    root.OpenImmediateTool();
                    await Settle();
                    tool = Visible<ImmediateToolView>(view);
                    break;
                case "project":
                    root.OpenProjectExplorerTool();
                    await Settle();
                    tool = Visible<ProjectToolView>(view);
                    break;
                case "properties":
                    root.OpenPropertiesTool();
                    await Settle();
                    tool = Visible<PropertiesToolView>(view);
                    tool.FindControl<TextBox>("PropertyFilter")!.Focus().Should().BeTrue();
                    break;
                case "code":
                    window.KeyTextInput("x");
                    secondTab.IsModified.Should().BeTrue();
                    break;
            }
            if (tool is not null)
                ((Visual)window.FocusManager!.GetFocusedElement()!).GetVisualAncestors().Should().Contain(tool);
            else if (source == "designer")
                window.FocusManager!.GetFocusedElement().Should().BeSameAs(
                    Visible<FormEditView>(view).FindControl<Control>("FormContainer"));
            dock.ActiveTab.Should().BeSameAs(closing);

            if (source == "close box")
            {
                var tab = view.GetVisualDescendants().OfType<Dock.Avalonia.Controls.DocumentTabStripItem>()
                    .Single(item => ReferenceEquals(item.DataContext, closing));
                var tabCenter = tab.TranslatePoint(new Point(tab.Bounds.Width / 2, tab.Bounds.Height / 2), window)!.Value;
                window.MouseMove(tabCenter, RawInputModifiers.None);
                await Settle();
                var close = tab.GetVisualDescendants().OfType<Button>()
                    .Where(button => ReferenceEquals(button.CommandParameter, closing) && button.IsEffectivelyVisible)
                    .Should().ContainSingle("the tab shows its close button").Which;
                var center = close.TranslatePoint(new Point(close.Bounds.Width / 2, close.Bounds.Height / 2), window)!.Value;
                window.MouseDown(center, Avalonia.Input.MouseButton.Left);
                window.MouseUp(center, Avalonia.Input.MouseButton.Left);
            }
            else if (source == "file removal")
                composition.ProjectService.TakeOut(secondTab.Identity);
            else
                PressClose(window);
            await Settle();

            var next = source == "designer" ? secondTab : firstTab;
            dock.AllTabs.Should().NotContain(closing);
            ReferenceEquals(dock.ActiveTab, next).Should().BeTrue("expected {0} in front, with {1} in front", next.Title, dock.ActiveTab?.Title);
            var code = Visible<CodeEditorView>(view);
            window.FocusManager!.GetFocusedElement().Should().BeSameAs(code.ActiveTextArea);
            var before = next.Document.Text;
            window.KeyTextInput("q");
            next.Document.Text.Should().NotBe(before).And.Contain("q");
            if (tool is not null) tool.IsEffectivelyVisible.Should().BeTrue();
            if (source == "code") second.Code.Should().Contain("x", "closing the dirty code window retains its edits");
        }
        finally { composition.ProjectManager.UnloadAllProjects(); window.Close(); }
    }

    [AvaloniaFact]
    public async Task Repeated_shortcut_closes_document_tools_and_is_idle_with_no_tabs()
    {
        await using var owned = new RealComposition();
        var composition = owned.Composition;
        var root = composition.Root;
        composition.KeymapService.Apply("Default");
        var window = ToolbarAutomationNameTests.ShowMainView();
        var view = (MainView)window.Content!;
        view.DataTemplates.Add(new ViewLocator());
        view.DataContext = root;
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDefinition(project, FormComponentClass.Instance, "Form1");
        project.AddForm(form);
        composition.ProjectManager.AddProject(project);
        var dock = composition.DocumentDockService;
        try
        {
            root.OpenObjectBrowserTool();
            await Settle();
            var browser = dock.ActiveTab;
            composition.EditorService.EditForm(form);
            await Settle();
            var designer = dock.ActiveTab;
            root.OpenPropertiesTool();
            await Settle();
            root.Properties.SelectedProperty = root.Properties.Properties.Single(row => row.ModelledProperty == VBProperties.NameProperty);
            await Settle();
            composition.EditorService.EditCode(form);
            await Settle();

            PressClose(window);
            await Settle();
            dock.ActiveTab.Should().BeSameAs(designer);
            (root.Properties.SelectedProperty?.ModelledProperty).Should().BeSameAs(VBProperties.NameProperty);
            var properties = Visible<PropertiesToolView>(view);
            var rows = properties.FindControl<ListBox>("AlphabeticProperties")!;
            var row = rows.ContainerFromIndex(rows.SelectedIndex);
            row.Should().NotBeNull();
            var box = row!.GetVisualDescendants().OfType<PropertyBox>().Single();
            // PropertyBox.axaml is internal to HexIDE. Reproduce its text editor as in PropertiesSelectedRowTests.
            box.GenericTemplate = new FuncDataTemplate<object?>((_, _) =>
            {
                var editor = new TextBox();
                editor.Bind(TextBox.TextProperty, new Binding(nameof(PropertyBox.Object))
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor) { AncestorType = typeof(PropertyBox) },
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.LostFocus,
                });
                return editor;
            });
            box.Template = new FuncControlTemplate<PropertyBox>((_, scope) =>
                new Panel { Name = "PART_Panel" }.RegisterInNameScope(scope));
            await Settle();
            window.KeyTextInput("q");
            var property = window.FocusManager!.GetFocusedElement().Should().BeAssignableTo<TextBox>().Which;
            property.GetVisualAncestors().Should().Contain(properties);
            property.Text.Should().Be("q");

            PressClose(window);
            await Settle();
            dock.ActiveTab.Should().BeSameAs(browser);
            ((Visual)window.FocusManager!.GetFocusedElement()!).GetVisualAncestors()
                .Should().Contain(Visible<ObjectBrowserToolView>(view));

            PressClose(window);
            await Settle();
            dock.AllTabs.Should().BeEmpty();
            PressClose(window);
            await Settle();
            dock.AllTabs.Should().BeEmpty();
            dock.RecentlyClosed.Entries.Should().HaveCount(3);
        }
        finally { composition.ProjectManager.UnloadAllProjects(); window.Close(); }
    }

    private static T Visible<T>(MainView view) where T : Control =>
        view.GetVisualDescendants().OfType<T>().Single(control => control.IsEffectivelyVisible);

    private static void PressClose(Window window)
    {
        var modifier = (RawInputModifiers)ApplicationCommands.OpenProjectCommand.Gestures.Single().KeyModifiers;
        window.KeyPress(Key.F4, modifier, PhysicalKey.F4, null);
        window.KeyRelease(Key.F4, modifier, PhysicalKey.F4, null);
    }

    private static async Task Settle()
    {
        for (var i = 0; i < 3; i++)
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }
}
