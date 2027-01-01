using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Simple;
using Avalonia.Threading;
using AvaloniaEdit;
using HexIDE.Conversations;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;
using HexIDE.Runtime.ProjectElements;
using Microsoft.Extensions.Logging;

namespace HexIDE.Tests.LspClient;

public sealed class RelatedDocumentQuickFixForeignTests
{
    [ForeignServerFact("markdown")]
    public Task RumdlFixesMd018InACarriedReadme() =>
        HeadlessDispatch.RunAsync(FixReadmeAsync, TestContext.Current.CancellationToken);

    private static async Task FixReadmeAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var directory = Directory.CreateTempSubdirectory("hexide-carried-rumdl-");
        try
        {
            using var logging = LoggerFactory.Create(_ => { });
            var server = ForeignServer.Markdown;
            await using var capture = new ConversationLog();
            var transport = new StdioProcessLspTransport(new LspServerInfo(server.Find()!, server.LaunchArguments, directory.FullName),
                logging.CreateLogger<StdioProcessLspTransport>());
            await using var client = new VBLspClient(transport, logging.CreateLogger<VBLspClient>(), server.LanguageId,
                capture: capture, connectionId: "markdown");
            await client.StartAsync(token);
            await capture.DrainAsync();
            client.IsRunning.Should().BeTrue(string.Join(" | ", capture.Snapshot("markdown").Select(e => e.Detail)));

            var path = Path.Combine(directory.FullName, "README.md");
            File.WriteAllText(path, "#Bad heading\n");
            var settings = Substitute.For<ISettingsService>();
            settings.TabWidth.Returns(4);
            var localization = new LocalizationService();
            localization.Apply("en");
            using var model = new RelatedDocumentEditorViewModel(client, Substitute.For<IWindowManager>(), localization,
                settings, editors: null);
            var parsed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            client.DiagnosticsPublished += (_, problems) =>
            {
                if (LspDocumentUri.AreSame(problems.Uri, LspDocumentUri.ForFile(path))
                    && problems.Diagnostics.Any(problem => problem.CodeText == "MD018")) parsed.TrySetResult(true);
            };
            model.Initialize(new RelatedDocumentDefinition(new ProjectDefinition(VBProjectType.EXE, "P"), "README.md", path));
            await ForeignServerWait.ForDiagnostics(parsed.Task, capture, "markdown", TimeSpan.FromSeconds(30));

            var theme = new SimpleTheme();
            var editorTheme = new StyleInclude(new Uri("avares://AvaloniaEdit/"))
            {
                Source = new Uri("avares://AvaloniaEdit/Themes/Simple/AvaloniaEdit.xaml")
            };
            var styles = Application.Current!.Styles;
            styles.Add(theme);
            styles.Add(editorTheme);
            var view = new RelatedDocumentEditorView { DataContext = model };
            var window = new Window { Content = view, Width = 800, Height = 600 };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                var editor = view.FindControl<TextEditor>("TextEditor")!;
                editor.ApplyTemplate();
                editor.TextArea.ApplyTemplate();
                window.UpdateLayout();
                TopLevel.GetTopLevel(editor.TextArea).Should().BeSameAs(window);
                var command = ApplicationCommands.QuickFixCommand;
                command.CanExecute(null, editor.TextArea).Should().BeTrue();
                editor.TextArea.Focus();
                editor.TextArea.IsKeyboardFocusWithin.Should().BeTrue();
                command.Execute(null, editor.TextArea);
                var anchor = view.FindControl<Border>("QuickFixAnchor")!;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                MenuFlyout? List() => FlyoutBase.GetAttachedFlyout(anchor) is MenuFlyout { IsOpen: true } open ? open : null;
                while (List() is null && clock.Elapsed < TimeSpan.FromSeconds(10))
                    await Task.Delay(10, token);

                List().Should().NotBeNull();
                window.FocusManager!.GetFocusedElement().Should().BeOfType<MenuItem>().Which.IsEnabled.Should().BeTrue();
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                clock.Restart();
                while (model.Document.Text.StartsWith("#Bad", StringComparison.Ordinal) && clock.Elapsed < TimeSpan.FromSeconds(10))
                    await Task.Delay(10, token);
                model.Document.Text.ReplaceLineEndings("\n").Should().Be("# Bad heading\n");
            }
            finally
            {
                window.Close();
                styles.Remove(editorTheme);
                styles.Remove(theme);
            }
        }
        finally { directory.Delete(true); }
    }
}
