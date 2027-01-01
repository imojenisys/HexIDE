using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using HexIDE.Bookmarks;
using HexIDE.Debugging;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Keymaps;
using HexIDE.Localization;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;
using HexIDE.Runtime.ProjectElements;
using LspRange = HexIDE.Lsp.Messages.Range;

namespace HexIDE.Integration.Tests.Views;

public sealed class RelatedDocumentQuickFixTests : IDisposable
{
    private const string Before = "#Bad heading";
    private const string After = "# Bad heading";
    private static readonly Diagnostic Problem = new(new(new(0, 1), new(0, 4)), "No space after # in heading");
    private static readonly LspRange Caret = new(new(0, 0), new(0, 0));
    private static readonly TextEdit InsertSpace = new(new(new(0, 1), new(0, 1)), " ");
    private static readonly TextEdit Capitalize = new(new(new(0, 5), new(0, 6)), "H");

    private readonly ILspClient client = Substitute.For<ILspClient>();
    private readonly ISettingsService settings = Substitute.For<ISettingsService>();
    private readonly IWindowManager dialogs = Substitute.For<IWindowManager>();
    private readonly LocalizationService localization = new();
    private readonly List<BaseEditorWindowViewModel> documents = [];
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("hexide-carried-fix-");
    private readonly ProjectDefinition project = new(VBProjectType.EXE, "P");
    private readonly IProjectService projects = Substitute.For<IProjectService>();
    private readonly Window window = new() { Width = 800, Height = 600 };
    private readonly EditorService editors;
    private RelatedDocumentEditorView view = null!;
    private RelatedDocumentEditorViewModel model = null!;
    private TextEditor editor = null!;
    private string uri = null!;
    private int asked;

    public RelatedDocumentQuickFixTests()
    {
        localization.Apply("en");
        settings.TabWidth.Returns(4);
        client.IsRunning.Returns(true);
        client.SupportsCapability(Arg.Any<string>(), "codeActionProvider").Returns(true);
        client.HasQuickFixAsync(Arg.Any<string>(), Arg.Any<LspRange>(), Arg.Any<Diagnostic[]>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var dock = Substitute.For<IDocumentDockService>();
        dock.OpenDocuments.Returns(documents);
        dock.When(d => d.OpenDocument(Arg.Any<BaseEditorWindowViewModel>(), Arg.Any<bool>()))
            .Do(call => documents.Add(call.Arg<BaseEditorWindowViewModel>()));
        var manager = Substitute.For<IProjectManager>();
        manager.LoadedProjects.Returns([project]);
        editors = new EditorService(dialogs, new RunScope(), dock, NewCodeEditor,
            () => throw new InvalidOperationException(), () => throw new InvalidOperationException(),
            () => throw new InvalidOperationException(), () => manager, localization, projects: () => projects);
    }

    private CodeEditorViewModel NewCodeEditor() => new(dialogs, editors, projects, Substitute.For<IEventBus>(), client, settings,
        Substitute.For<IStatusBarService>(), new BookmarkService(), new BreakpointService(),
        Substitute.For<HexIDE.Runtime.Debugging.IDebugController>(), new RunScope(), localization);

    public void Dispose()
    {
        window.Close();
        foreach (var document in documents) document.Dispose();
        Dispatcher.UIThread.RunJobs();
        directory.Delete(true);
    }

    private RelatedDocumentEditorViewModel Open(string name, bool exists = true)
    {
        var path = Path.Combine(directory.FullName, name);
        if (exists) File.WriteAllText(path, Before);
        var definition = new RelatedDocumentDefinition(project, name, path);
        project.AddRelatedDocument(definition);
        var vm = new RelatedDocumentEditorViewModel(client, dialogs, localization, settings, () => editors).Initialize(definition);
        documents.Add(vm);
        return vm;
    }

    private void Show(bool exists = true, Control? menu = null, double scaling = 1)
    {
        model = Open("README.md", exists);
        uri = LspDocumentUri.ForFile(model.RelatedDocument!.AbsolutePath!);
        view = new RelatedDocumentEditorView { DataContext = model };
        if (menu is null) window.Content = view;
        else
        {
            DockPanel.SetDock(menu, Avalonia.Controls.Dock.Top);
            window.Content = new DockPanel { Children = { menu, view } };
        }
        window.Show();
        window.SetRenderScaling(scaling);
        Dispatcher.UIThread.RunJobs();
        editor = view.FindControl<TextEditor>("TextEditor")!;
        editor.TextArea.Focus().Should().BeTrue();
        Publish(exists ? [Problem] : []);
    }

    private Button? Bulb => view.GetVisualDescendants().OfType<Button>()
        .SingleOrDefault(button => Avalonia.Automation.AutomationProperties.GetAutomationId(button) == "QuickFixBulb");

    private MenuFlyout? List => view.FindControl<Border>("QuickFixAnchor") is { } anchor
        && FlyoutBase.GetAttachedFlyout(anchor) is MenuFlyout { IsOpen: true } open ? open : null;

    private void Publish(params Diagnostic[] problems)
    {
        client.DiagnosticsPublished += Raise.Event<EventHandler<PublishDiagnosticsParams>>(client, new PublishDiagnosticsParams(uri, problems));
        Dispatcher.UIThread.RunJobs();
    }

    private void Answers(Func<Task<OfferedCodeAction[]>> answer) =>
        client.RequestCodeActionsAsync(uri, Arg.Any<LspRange>(), Arg.Any<Diagnostic[]>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                asked++;
                return answer();
            });

    private void Offers(params OfferedCodeAction[] fixes) => Answers(() => Task.FromResult(fixes));

    private static OfferedCodeAction Fix(string title, WorkspaceEdit? edit = null, bool preferred = false) =>
        new("server", title, null, edit, null, IsPreferred: preferred);

    private void PressFix()
    {
        var gesture = ApplicationCommands.QuickFixCommand.Gestures[0];
        Press(gesture.Key, gesture.Key == Key.OemPeriod ? PhysicalKey.Period : PhysicalKey.F8, gesture.KeyModifiers);
    }

    private void Press(Key key, PhysicalKey physicalKey, KeyModifiers modifiers = KeyModifiers.None)
    {
        var raw = RawInputModifiers.None;
        if (modifiers.HasFlag(KeyModifiers.Control)) raw |= RawInputModifiers.Control;
        if (modifiers.HasFlag(KeyModifiers.Meta)) raw |= RawInputModifiers.Meta;
        if (modifiers.HasFlag(KeyModifiers.Shift)) raw |= RawInputModifiers.Shift;
        if (modifiers.HasFlag(KeyModifiers.Alt)) raw |= RawInputModifiers.Alt;
        window.KeyPress(key, raw, physicalKey, null);
        window.KeyRelease(key, raw, physicalKey, null);
        Dispatcher.UIThread.RunJobs();
    }

    private void Click(Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task<bool> Within(Func<bool> done)
    {
        for (var clock = Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(3) && !done();)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
        return done();
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public async Task BulbAppearsAfterTheLineAndItsClickOpensTheList(double scaling)
    {
        settings.ShowQuickFixBulb.Returns(true);
        Show(scaling: scaling);
        Offers(Fix("Fix heading"));

        (await Within(() => Bulb is { IsVisible: true })).Should().BeTrue();
        window.UpdateLayout();
        var bulb = Bulb!;
        var text = editor.TextArea.TextView;
        var end = text.GetVisualPosition(new TextViewPosition(1, Before.Length + 1), VisualYPosition.TextMiddle) - text.ScrollOffset;
        var center = bulb.TranslatePoint(new Point(0, bulb.Bounds.Height / 2), text)!.Value;
        center.X.Should().BeInRange(end.X + 1, end.X + 20);
        center.Y.Should().BeApproximately(end.Y, 1.5);

        Click(bulb);
        List!.Items.Cast<MenuItem>().Select(item => item.Header).Should().Equal("Fix heading");
        Press(Key.Escape, PhysicalKey.Escape);
        Publish();
        (await Within(() => !bulb.IsVisible)).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task KeyOpensAtCaretAndEnterAppliesThePreferredFixInOneUndoStep()
    {
        Show();
        Offers(Fix("First", new(new() { [uri] = [Capitalize] })),
            Fix("Preferred", new(new() { [uri] = [InsertSpace, Capitalize] }), preferred: true));

        PressFix();

        List.Should().NotBeNull();
        var anchor = view.FindControl<Border>("QuickFixAnchor")!;
        var caret = editor.TextArea.Caret.CalculateCaretRectangle();
        var text = editor.TextArea.TextView;
        var placed = anchor.TranslatePoint(default, text)!.Value;
        placed.X.Should().BeApproximately(caret.X - text.HorizontalOffset, 1);
        placed.Y.Should().BeApproximately(caret.Y - text.VerticalOffset, 1);
        await client.Received(1).RequestCodeActionsAsync(uri, Caret,
            Arg.Is<Diagnostic[]>(problems => problems.SequenceEqual(new[] { Problem })), Arg.Any<CancellationToken>());
        Press(Key.Enter, PhysicalKey.Enter);

        model.Document.Text.Should().Be("# Bad Heading");
        editor.TextArea.IsKeyboardFocusWithin.Should().BeTrue();
        ApplicationCommands.UndoCommand.Execute(null, editor.TextArea);
        model.Document.Text.Should().Be(Before);
        editor.CanUndo.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task EditMenuAndRemappedKeyUseTheSameCommandWithTheBulbOff()
    {
        var original = CommandKeyMapping.Table.ToDictionary(pair => pair.Key, pair => pair.Value.Gestures.ToArray());
        var fixItem = new MenuItem { Header = "Quick Fixes", Command = ApplicationCommands.QuickFixCommand };
        var editMenu = new MenuItem { Header = "Edit", Items = { fixItem } };
        var menu = new Menu { Items = { editMenu } };
        try
        {
            var keymap = new KeymapService(directory.FullName);
            keymap.SaveOverrides(new Dictionary<string, string>() { ["QuickFixCommand"] = "F8" });
            keymap.Apply("Default");
            Show(menu: menu);
            Offers(Fix("Fix heading"));

            Click(editMenu);
            fixItem.IsEffectivelyEnabled.Should().BeTrue();
            Click(fixItem);
            List.Should().NotBeNull();
            Press(Key.Escape, PhysicalKey.Escape);

            PressFix();
            List.Should().NotBeNull();
            asked.Should().Be(2);
            await client.DidNotReceive().HasQuickFixAsync(uri, Arg.Any<LspRange>(), Arg.Any<Diagnostic[]>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            foreach (var (name, command) in CommandKeyMapping.Table)
                command.Gestures = original[name].ToList();
        }
    }

    [AvaloniaFact]
    public async Task TurningOffTheBulbHidesItAndStopsAutomaticRequests()
    {
        settings.ShowQuickFixBulb.Returns(true);
        Show();
        (await Within(() => Bulb is { IsVisible: true })).Should().BeTrue();

        settings.ShowQuickFixBulb.Returns(false);
        settings.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(
            settings, new PropertyChangedEventArgs(nameof(ISettingsService.ShowQuickFixBulb)));
        Bulb!.IsVisible.Should().BeFalse();
        client.ClearReceivedCalls();
        Publish(Problem);
        await Task.Delay(QuickFixBulb.Rest + TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        await client.DidNotReceive().HasQuickFixAsync(uri, Arg.Any<LspRange>(), Arg.Any<Diagnostic[]>(), Arg.Any<CancellationToken>());
    }

    [AvaloniaFact]
    public async Task AFileThatCouldNotBeReadOffersNothing()
    {
        settings.ShowQuickFixBulb.Returns(true);
        Show(exists: false);
        model.LoadError.Should().NotBeNull();
        ApplicationCommands.QuickFixCommand.CanExecute(null, editor.TextArea).Should().BeFalse();

        PressFix();

        List.Should().BeNull();
        Bulb?.IsVisible.Should().NotBe(true);
        await client.DidNotReceive().RequestCodeActionsAsync(Arg.Any<string>(), Arg.Any<LspRange>(), Arg.Any<Diagnostic[]>(), Arg.Any<CancellationToken>());
        await client.DidNotReceive().HasQuickFixAsync(Arg.Any<string>(), Arg.Any<LspRange>(), Arg.Any<Diagnostic[]>(), Arg.Any<CancellationToken>());
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ThereIsNoRequestWithoutCapabilityOrCurrentDiagnostics(bool awaitingDiagnostics)
    {
        Show();
        if (awaitingDiagnostics)
        {
            window.KeyTextInput("x");
            Dispatcher.UIThread.RunJobs();
            model.AwaitingDiagnostics.Should().BeTrue();
        }
        else client.SupportsCapability(uri, "codeActionProvider").Returns(false);
        Offers(Fix("Fix heading"));

        PressFix();

        asked.Should().Be(0);
        List.Should().NotBeNull();
        List!.Items.Cast<MenuItem>().Should().ContainSingle().Which.IsEnabled.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task AnAnswerThatArrivesAfterTypingIsDroppedEvenAtTheSameCaret()
    {
        Show();
        var answer = new TaskCompletionSource<OfferedCodeAction[]>();
        Answers(() => answer.Task);
        PressFix();
        asked.Should().Be(1);

        window.KeyTextInput("x");
        Press(Key.Left, PhysicalKey.ArrowLeft);
        editor.CaretOffset.Should().Be(0);
        model.Document.Text.Should().Be("x" + Before);
        answer.SetResult([Fix("Old fix", new(new() { [uri] = [InsertSpace] }))]);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

        List.Should().BeNull();
    }

    [AvaloniaFact]
    public async Task ARequestFlushesTheCurrentTextBeforeAskingForActions()
    {
        Show();
        var order = new List<string>();
        client.ChangeDocumentAsync(uri, Arg.Any<int>(), "x" + Before, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            order.Add("change");
            return Task.CompletedTask;
        });
        Answers(() =>
        {
            order.Add("request");
            return Task.FromResult<OfferedCodeAction[]>([Fix("Fix heading")]);
        });
        window.KeyTextInput("x");
        Publish(Problem);

        PressFix();

        (await Within(() => List is not null)).Should().BeTrue();
        order.Should().Equal("change", "request");
    }

    [AvaloniaTheory]
    [InlineData("valid")]
    [InlineData("version")]
    [InlineData("range")]
    [InlineData("unloaded")]
    public async Task EveryDocumentIsCheckedBeforeAnyEditOrCommand(string secondTarget)
    {
        Show();
        var other = Open("notes.md");
        var otherUri = secondTarget == "unloaded" ? LspDocumentUri.ForFile(Path.Combine(directory.FullName, "outside.md"))
            : other.DocumentUri!;
        var otherEdit = secondTarget == "range" ? new TextEdit(new(new(0, 0), new(0, 100)), After) : InsertSpace;
        var edit = new WorkspaceEdit(DocumentChanges:
        [
            new(new(uri, 1), [InsertSpace, Capitalize]),
            new(new(otherUri, secondTarget == "version" ? 2 : 1), [otherEdit]),
        ]);
        var ordered = new List<string>();
        client.ChangeDocumentAsync(uri, Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            ordered.Add("README");
            return Task.CompletedTask;
        });
        client.ChangeDocumentAsync(otherUri, Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            ordered.Add("notes");
            return Task.CompletedTask;
        });
        var move = new Command("After edit", "server.afterEdit");
        Offers(Fix("Fix two documents", edit) with
        {
            Command = move,
            DocumentFor = path => path == otherUri || path == uri ? new RenameDocumentSnapshot(1, Before) : null,
            CanExecute = command => command == move,
            Execute = (_, _) => { ordered.Add("command"); return Task.CompletedTask; }
        });

        PressFix();
        List.Should().NotBeNull();
        Press(Key.Enter, PhysicalKey.Enter);

        if (secondTarget == "valid")
        {
            (await Within(() => ordered.Contains("command"))).Should().BeTrue();
            ordered.Should().Equal("README", "notes", "command");
            model.Document.Text.Should().Be("# Bad Heading");
            other.Document.Text.Should().Be(After);
            model.Document.UndoStack.Undo();
            other.Document.UndoStack.Undo();
        }
        else
        {
            var key = secondTarget == "version" ? "Str.CodeEditor.QuickFix.ChangedTarget" : "Str.CodeEditor.QuickFix.Refused";
            var expected = string.Format(localization.GetString(key), secondTarget == "unloaded" ? otherUri : "notes.md");
            await dialogs.Received(1).MessageBox(expected, icon: MessageBoxIcon.Information);
            ordered.Should().BeEmpty();
        }
        model.Document.Text.Should().Be(Before);
        other.Document.Text.Should().Be(Before);
        model.Document.UndoStack.CanUndo.Should().BeFalse();
        other.Document.UndoStack.CanUndo.Should().BeFalse();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ACarriedFixCanEditAClosedCodeMemberAfterCheckingIt(bool readOnly)
    {
        Show();
        var path = Path.Combine(directory.FullName, "Module1.bas");
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule) { AbsolutePath = path };
        module.UpdateCode("Public Sub Greet()\r\nEnd Sub\r\n");
        project.AddModule(module);
        if (readOnly) module.MarkUnfaithfulToSave(UnfaithfulSaveCause.RefusedByFormat, "Read-only test module");
        var codeText = ProjectFormats.Of(project, module).CodePrefix(module) + module.Code;
        File.WriteAllText(path, codeText);
        var location = new TextDocument(codeText).GetLocation(codeText.IndexOf("Greet", StringComparison.Ordinal));
        var codeUri = LspDocumentUri.ForFile(path);
        var codeEdit = new TextEdit(new(new(location.Line - 1, location.Column - 1),
            new(location.Line - 1, location.Column + 4)), "Welcome");
        Offers(Fix("Fix both", new(new() { [uri] = [InsertSpace], [codeUri] = [codeEdit] })) with
        {
            DocumentFor = target => target == uri ? new RenameDocumentSnapshot(1, Before) : null
        });

        PressFix();
        List.Should().NotBeNull();
        Press(Key.Enter, PhysicalKey.Enter);

        if (readOnly)
        {
            documents.OfType<CodeEditorViewModel>().Should().BeEmpty();
            model.Document.Text.Should().Be(Before);
            await dialogs.Received(1).MessageBox(string.Format(localization.GetString("Str.CodeEditor.QuickFix.Refused"),
                module.Name), icon: MessageBoxIcon.Information);
        }
        else
        {
            var code = documents.OfType<CodeEditorViewModel>().Should().ContainSingle().Which;
            code.Document.Text.Should().Be(codeText.Replace("Greet", "Welcome", StringComparison.Ordinal));
            model.Document.Text.Should().Be(After);
            editor.TextArea.IsKeyboardFocusWithin.Should().BeTrue();
            code.Document.UndoStack.Undo();
            code.Document.Text.Should().Be(codeText);
        }
        File.ReadAllText(path).Should().Be(codeText);
    }
}
