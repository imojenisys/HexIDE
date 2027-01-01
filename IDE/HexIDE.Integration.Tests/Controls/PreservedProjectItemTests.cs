using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Tools;

namespace HexIDE.Integration.Tests.Controls;

public class PreservedProjectItemTests
{
    [AvaloniaTheory]
    [InlineData("rebuild")]
    [InlineData("watcher")]
    [InlineData("activation")]
    public async Task Related_document_shows_when_its_file_disappears_and_returns(string refresh)
    {
        var directory = Directory.CreateTempSubdirectory("hexide-related-tree-");
        var outside = Directory.CreateTempSubdirectory("hexide-related-outside-");
        using var cleanup = new HexIDE.Utils.ActionDisposable(() =>
        {
            directory.Delete(recursive: true);
            outside.Delete(recursive: true);
        });
        await using var owned = new RealComposition();
        var setup = owned.Composition;
        setup.SettingsService.ReloadFilesChangedOutsideIde = refresh != "rebuild";
        using var watcher = setup.FileWatcherService;
        var folder = refresh switch
        {
            "activation" => outside.FullName,
            "watcher" => directory.CreateSubdirectory("docs").FullName,
            _ => directory.FullName,
        };
        var path = System.IO.Path.Combine(folder, "notes.txt");
        var project = new ProjectDefinition(VBProjectType.EXE, "P")
        {
            AbsolutePath = System.IO.Path.Combine(directory.FullName, "P.vbp"),
        };
        project.AddRelatedDocument(new RelatedDocumentDefinition(project, "notes.txt", path));
        setup.ProjectManager.AddProject(project);
        var tool = setup.Root.ProjectExplorer;
        var window = new MainWindow { ShowActivated = false };
        var view = new ProjectToolView { DataContext = tool };
        view.Resources["Str.Tool.Project.MissingFile"] = "Missing file";
        ((MainView)window.Content!).Content = view;
        window.Show();
        window.DataContext = setup.Root;
        var other = new Window();
        try
        {
            ((FileWatcherService)watcher).WatchedDirectories.Should().NotContain(outside.FullName);
            if (refresh == "watcher")
            {
                ((FileWatcherService)watcher).WatchedDirectories.Should().Contain(folder);
                view.GetVisualDescendants().OfType<TreeViewItem>().Single(item => item.DataContext is DirectoryViewModel)
                    .IsExpanded = true;
            }

            bool MarkedMissing() => view.GetVisualDescendants().OfType<TextBlock>()
                .Any(label => label.IsEffectivelyVisible && label.Text == "Missing file");

            async Task Expect(bool missing)
            {
                if (refresh == "rebuild")
                    project.AddRelatedDocument(new RelatedDocumentDefinition(project, "another.txt"));
                else if (refresh == "activation")
                {
                    if (!other.IsVisible) other.Show();
                    other.Activate();
                    window.Activate();
                }
                var until = DateTime.UtcNow.AddSeconds(4);
                while (MarkedMissing() != missing && DateTime.UtcNow < until)
                    await Task.Delay(20, TestContext.Current.CancellationToken);
                MarkedMissing().Should().Be(missing, "after {0}", refresh);
            }

            await Expect(true);
            File.WriteAllText(path, "hello");
            await Expect(false);
            File.Delete(path);
            await Expect(true);
        }
        finally
        {
            other.Close();
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Preserved_items_render_distinct_status_labels_and_overlays(bool unsupported, bool exists)
    {
        var anchor = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hexide-tree-" + Guid.NewGuid());
        Directory.CreateDirectory(anchor);
        try
        {
            var definition = new ProjectDefinition(VBProjectType.EXE, "P")
            {
                AbsolutePath = System.IO.Path.Combine(anchor, "P.vbp"),
            };
            var line = unsupported ? "UserDocument=Doc; Doc.dob" : "Form=Lost.frm";
            if (exists) File.WriteAllText(System.IO.Path.Combine(anchor, "Doc.dob"), "");
            var tool = new ProjectToolViewModel(new HexIDE.Debugging.RunScope(), Substitute.For<IProjectManager>(), Substitute.For<IEventBus>(),
                Substitute.For<IProjectService>(), Substitute.For<IEditorService>(), Substitute.For<ILocalizationService>());
            using var project = new ProjectViewModel(tool, definition);
            var node = new PreservedItemViewModel(project, line);
            var view = new ProjectToolView();
            view.Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://HexIDE/"))
            {
                Source = new Uri("avares://HexIDE/Themes/IconGeometry.axaml"),
            });
            view.Resources["Str.Tool.Project.MissingFile"] = "missing";
            view.Resources["Str.Tool.Project.Unsupported"] = "unsupported";
            var tree = view.GetLogicalDescendants().OfType<TreeView>().Single();
            var template = tree.DataTemplates.SingleOrDefault(t => t.Match(node));
            template.Should().NotBeNull("preserved project items need their own visible tree template");
            tool.SelectedItem = node;
            tool.ViewCodeCommand.CanExecute(null).Should().BeFalse();
            tool.ViewObjectCommand.CanExecute(null).Should().BeFalse();
            var content = template!.Build(node)!;
            content.DataContext = node;
            tree.ItemsSource = new[] { node };
            var window = new Window { Content = view, Width = 600, Height = 200 };
            window.Show();
            try
            {
                // Build under the view so StaticResource and DynamicResource use the same scope as the tree.
                view.Content = content;
                Dispatcher.UIThread.RunJobs();
                var labels = content.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text).ToArray();
                labels.Should().Contain(line);
                labels.Contains("missing").Should().Be(!exists);
                labels.Contains("unsupported").Should().Be(unsupported);
                content.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Count(p => p.IsVisible)
                    .Should().Be(1 + (exists ? 0 : 1) + (unsupported ? 1 : 0));
            }
            finally { window.Close(); }
        }
        finally { Directory.Delete(anchor, true); }
    }
}
