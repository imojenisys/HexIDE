using HexIDE.Runtime.Serialization;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using HexIDE.Forms.Views;
using HexIDE.Bookmarks;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Lsp;
using HexIDE.Projects;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Keymaps;
using HexIDE.Tools;

namespace HexIDE.Integration.Tests.Views;

public class CodeEditorKeymapTests
{
    // These four had only hard-coded handling once, so a stock install has to bind them (#3432's live check).
    [AvaloniaTheory]
    [InlineData("FindReferencesCommand", Key.F12, KeyModifiers.Shift)]
    [InlineData("GoToDefinitionCommand", Key.F12, KeyModifiers.None)]
    [InlineData("GoToDefinitionCommand", Key.F2, KeyModifiers.Shift)]
    [InlineData("FormatDocumentCommand", Key.F, KeyModifiers.Shift | KeyModifiers.Alt)]
    public void StockGesturesStayBound(string command, Key key, KeyModifiers modifiers) =>
        CommandKeyMapping.Table[command].Gestures.Should().Contain(new KeyGesture(key, modifiers));

    [AvaloniaFact]
    public void GoToDeclarationIsBoundOnThePlatformCommandKey() =>
        CommandKeyMapping.Table["GoToDeclarationCommand"].Gestures.Should().Contain(
            new KeyGesture(Key.F12, ApplicationCommands.CopyCommand.Gestures[0].KeyModifiers));

    [AvaloniaTheory]
    [InlineData("FindReferencesCommand", "Shift+F12", "")]
    [InlineData("GoToDefinitionCommand", "F12", "")]
    [InlineData("GoToDeclarationCommand", "command+F12", "")]
    [InlineData("FormatDocumentCommand", "Shift+Alt+F", "")]
    [InlineData("FindReferencesCommand", "Shift+F12", "F10")]
    [InlineData("GoToDefinitionCommand", "F12", "F10")]
    [InlineData("GoToDeclarationCommand", "command+F12", "F10")]
    [InlineData("FormatDocumentCommand", "Shift+Alt+F", "F10")]
    public void CodeWindowHonoursBindings(string command, string oldGesture, string binding)
    {
        if (oldGesture == "command+F12")
            oldGesture = new KeyGesture(Key.F12, ApplicationCommands.CopyCommand.Gestures[0].KeyModifiers).ToString();
        var routed = CommandKeyMapping.Table[command];
        var original = routed.Gestures.ToArray();
        var selectAll = ApplicationCommands.SelectAllCommand;
        var originalSelectAll = selectAll.Gestures.ToArray();
        using var vm = MakeViewModel();
        vm.Initialize(new ModuleDefinition(new ProjectDefinition(VBProjectType.EXE, "P"), "Module1", ModuleKind.StandardModule));
        var view = new CodeEditorView { DataContext = vm };
        var editor = view.FindControl<TextEditor>("TextEditor")!;
        var window = new Window { Content = view, Width = 800, Height = 600 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            editor.Text = "some code";
            editor.TextArea.Focus();
            routed.Gestures.Clear();
            if (binding.Length > 0) routed.Gestures.Add(KeyGesture.Parse(binding));

            var key = Press(editor, oldGesture);
            key.Handled.Should().BeFalse("the binding removed the old gesture from the code window");
            if (binding == "F10")
                Press(editor, binding).Handled.Should().BeTrue("the moved gesture reaches the routed editor command");

            selectAll.Gestures.Clear();
            selectAll.Gestures.Add(KeyGesture.Parse(oldGesture));
            Press(editor, oldGesture);
            editor.SelectedText.Should().Be("some code", "the old gesture now belongs to Select All");
        }
        finally
        {
            window.Close();
            routed.Gestures.Clear();
            foreach (var gesture in original) routed.Gestures.Add(gesture);
            selectAll.Gestures.Clear();
            foreach (var gesture in originalSelectAll) selectAll.Gestures.Add(gesture);
        }
    }

    // The two selection-and-paste rows measured in VB6 SP6 in hexide-io/HexIDE#9078.
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ClassicClipboardKeysMoveOrCopyTheSelectedLine(bool cut) =>
        WithClipboardEditor("code", async (window, editor) =>
        {
            Press(window, PhysicalKey.Home);
            Press(window, PhysicalKey.End, RawInputModifiers.Shift);
            editor.SelectedText.Should().Be("'abcdef");
            Press(window, cut ? PhysicalKey.Delete : PhysicalKey.Insert,
                cut ? RawInputModifiers.Shift : ClipboardCommandModifier);
            (await window.Clipboard!.TryGetTextAsync()).Should().Be("'abcdef");
            editor.Text.ReplaceLineEndings("\n").Should().Be(cut ? "\n'second line here" : ClipboardText);

            Press(window, PhysicalKey.ArrowDown);
            Press(window, PhysicalKey.Home);
            Press(window, PhysicalKey.Insert, RawInputModifiers.Shift);
            await UntilTextIs(editor, (cut ? "" : "'abcdef") + "\n'abcdef'second line here");
        });

    // The third measured row in #9078, with HexIDE's whole-line Cut option enabled.
    [AvaloniaFact]
    public Task ShiftDeleteWithoutASelectionKeepsTheTextAndClipboard() =>
        WithClipboardEditor("code", async (window, editor) =>
        {
            editor.Options.CutCopyWholeLine = true;
            editor.CaretOffset = 3;
            Press(window, PhysicalKey.Delete, RawInputModifiers.Shift);
            editor.Text.ReplaceLineEndings("\n").Should().Be(ClipboardText);
            editor.CaretOffset.Should().Be(3);
            (await window.Clipboard!.TryGetTextAsync()).Should().Be("old clipboard");

            Press(window, PhysicalKey.X, ClipboardCommandModifier);
            editor.Text.Should().Be("'second line here");
            (await window.Clipboard!.TryGetTextAsync())!.ReplaceLineEndings("\n").Should().Be("'abcdef\n");
        });

    [AvaloniaFact]
    public Task ClassicClipboardKeysRespectProtectedCode() =>
        WithClipboardEditor("protected", async (window, editor) =>
        {
            const string header = "Attribute VB_Name = \"Module1\"";
            var text = editor.Text;
            editor.Select(text.IndexOf(header, StringComparison.Ordinal), header.Length);
            editor.TextArea.ReadOnlySectionProvider.CanInsert(editor.SelectionStart + 1).Should().BeFalse();

            Press(window, PhysicalKey.Delete, RawInputModifiers.Shift);
            editor.Text.Should().Be(text);
            (await window.Clipboard!.TryGetTextAsync()).Should().Be("old clipboard");
            Press(window, PhysicalKey.Insert, ClipboardCommandModifier);
            (await window.Clipboard!.TryGetTextAsync()).Should().Be(header);
            await window.Clipboard!.SetTextAsync("paste over protected text");
            Press(window, PhysicalKey.Insert, RawInputModifiers.Shift);
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            editor.Text.Should().Be(text);
        });

    [AvaloniaTheory]
    [InlineData("immediate")]
    [InlineData("carried")]
    [InlineData("project")]
    public Task ClassicClipboardKeysTakeTheSelectionInOtherEditors(string kind) =>
        WithClipboardEditor(kind, async (window, editor) =>
        {
            editor.Select(1, 3);
            Press(window, PhysicalKey.Insert, ClipboardCommandModifier);
            (await window.Clipboard!.TryGetTextAsync()).Should().Be("abc");
            editor.Text.ReplaceLineEndings("\n").Should().Be(ClipboardText);
            Press(window, PhysicalKey.Delete, RawInputModifiers.Shift);
            editor.Text.ReplaceLineEndings("\n").Should().Be("'def\n'second line here");
            editor.CaretOffset = 0;
            Press(window, PhysicalKey.Insert, RawInputModifiers.Shift);
            await UntilTextIs(editor, "abc'def\n'second line here");
        });

    [AvaloniaFact]
    public Task ShiftDeleteFollowsTheCommandThatClaimsIt() =>
        WithClipboardEditor("code", async (window, editor) =>
        {
            editor.Select(1, 3);
            Press(window, PhysicalKey.Delete, RawInputModifiers.Shift);
            editor.SelectedText.ReplaceLineEndings("\n").Should().Be(ClipboardText);
            editor.Text.ReplaceLineEndings("\n").Should().Be(ClipboardText);
            (await window.Clipboard!.TryGetTextAsync()).Should().Be("old clipboard");
        }, new Dictionary<string, string> { ["SelectAllCommand"] = "Shift+Delete" });

    [AvaloniaFact]
    public Task MovingCutToAnotherKeyKeepsShiftDelete() =>
        WithClipboardEditor("code", async (window, editor) =>
        {
            editor.Select(1, 1);
            Press(window, PhysicalKey.F10);
            (await window.Clipboard!.TryGetTextAsync()).Should().Be("a");
            editor.Select(1, 1);
            Press(window, PhysicalKey.Delete, RawInputModifiers.Shift);
            (await window.Clipboard!.TryGetTextAsync()).Should().Be("b");
            editor.Text.ReplaceLineEndings("\n").Should().Be("'cdef\n'second line here");
        }, new Dictionary<string, string> { ["CutCommand"] = "F10" });

    [AvaloniaFact]
    public Task ADialogTextBoxUsesItsOwnClipboardKeysOnce() =>
        WithClipboardEditor("code", async (owner, editor) =>
        {
            var input = new TextBox { Text = "abcdef" };
            var clipboardActions = new List<string>();
            input.CopyingToClipboard += (_, _) => clipboardActions.Add("copy");
            input.CuttingToClipboard += (_, _) => clipboardActions.Add("cut");
            input.PastingFromClipboard += (_, _) => clipboardActions.Add("paste");
            var dialog = new Window { Content = input, Width = 300, Height = 150 };
            var dismissed = dialog.ShowDialog(owner);
            try
            {
                input.Focus().Should().BeTrue();
                input.SelectionStart = 1;
                input.SelectionEnd = 4;
                Press(dialog, PhysicalKey.Insert, ClipboardCommandModifier);
                (await dialog.Clipboard!.TryGetTextAsync()).Should().Be("bcd");
                input.Text.Should().Be("abcdef");
                // Not a Mac's key. Avalonia deletes there, as it did everywhere.
                if (!OperatingSystem.IsMacOS())
                {
                    input.SelectionStart = 0;
                    input.SelectionEnd = 2;
                    Press(dialog, PhysicalKey.Delete, RawInputModifiers.Shift);
                    input.Text.Should().Be("cdef");
                    (await dialog.Clipboard!.TryGetTextAsync()).Should().Be("ab");
                    Press(dialog, PhysicalKey.Insert, RawInputModifiers.Shift);
                    input.Text.Should().Be("abcdef");
                    clipboardActions.Should().Equal("copy", "cut", "paste");

                    input.PasswordChar = '*';
                    input.SelectAll();
                    Press(dialog, PhysicalKey.Delete, RawInputModifiers.Shift);
                    input.Text.Should().Be("abcdef");
                    (await dialog.Clipboard!.TryGetTextAsync()).Should().Be("ab");
                }
                editor.Text.ReplaceLineEndings("\n").Should().Be(ClipboardText);
            }
            finally { dialog.Close(); }
            await dismissed;
        });

    private const string ClipboardText = "'abcdef\n'second line here";

    // The platform command modifier on both hosts that get the alternate gestures.
    private static RawInputModifiers ClipboardCommandModifier =>
        ApplicationCommands.CutCommand.Gestures[0].KeyModifiers == KeyModifiers.Meta
            ? RawInputModifiers.Meta : RawInputModifiers.Control;

    private static async Task WithClipboardEditor(string kind, Func<Window, TextEditor, Task> test,
        Dictionary<string, string>? overrides = null)
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
            throw Xunit.Sdk.SkipException.ForSkip("The IDE's alternate clipboard gestures are for Windows and Linux.");
        var original = CommandKeyMapping.Table.ToDictionary(pair => pair.Key, pair => pair.Value.Gestures.ToArray());
        var directory = Directory.CreateTempSubdirectory("hexide-clipboard-keys-");
        using var vm = MakeViewModel();
        var window = new Window { Width = 800, Height = 600 };
        try
        {
            var keymap = new KeymapService(directory.FullName);
            if (overrides is not null) keymap.SaveOverrides(overrides);
            keymap.Apply("Default");
            var project = new ProjectDefinition(VBProjectType.EXE, "P");
            vm.Initialize(new ModuleDefinition(project, "Module1", ModuleKind.StandardModule));
            window.Content = kind switch
            {
                "immediate" => new ImmediateToolView
                {
                    DataContext = new ImmediateToolViewModel(Substitute.For<ILocalizationService>(),
                        Substitute.For<HexIDE.Runtime.Debugging.IDebugController>())
                },
                "carried" => new RelatedDocumentEditorView(),
                "project" => new ProjectFileDocumentView(),
                _ => new CodeEditorView { DataContext = vm },
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var editor = window.GetVisualDescendants().OfType<TextEditor>().Single();
            if (kind == "protected") editor.Text = "Attribute VB_Name = \"Module1\"\n" + ClipboardText;
            else if (kind == "code") editor.Text = ClipboardText;
            else editor.Document = new TextDocument(ClipboardText);
            editor.CaretOffset = 0;
            editor.TextArea.Focus().Should().BeTrue();
            await window.Clipboard!.SetTextAsync("old clipboard");
            await test(window, editor);
        }
        finally
        {
            window.Close();
            foreach (var (name, command) in CommandKeyMapping.Table)
            {
                command.Gestures.Clear();
                foreach (var gesture in original[name]) command.Gestures.Add(gesture);
            }
            directory.Delete(recursive: true);
        }
    }

    private static void Press(Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task UntilTextIs(TextEditor editor, string expected)
    {
        for (var i = 0; i < 50 && editor.Text.ReplaceLineEndings("\n") != expected; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }
        editor.Text.ReplaceLineEndings("\n").Should().Be(expected);
    }

    private static CodeEditorViewModel MakeViewModel()
    {
        var eventBus = Substitute.For<IEventBus>();
        eventBus.Subscribe<CreateOrNavigateToSubEvent>(
            Arg.Any<Action<CreateOrNavigateToSubEvent>>()).Returns(Substitute.For<IDisposable>());
        eventBus.Subscribe<ApplyAllUnsavedChangesEvent>(
            Arg.Any<Action<ApplyAllUnsavedChangesEvent>>()).Returns(Substitute.For<IDisposable>());
        eventBus.Subscribe<FormUnloadedEvent>(
            Arg.Any<Action<FormUnloadedEvent>>()).Returns(Substitute.For<IDisposable>());
        eventBus.Subscribe<DocumentSavedEvent>(
            Arg.Any<Action<DocumentSavedEvent>>()).Returns(Substitute.For<IDisposable>());

        var localization = Substitute.For<ILocalizationService>();
        localization.GetString("Str.Document.CodeSuffix").Returns("Code");

        // A real value: the view pushes it into AvaloniaEdit, which rejects a non-positive indentation
        // size, so a substitute's default of 0 throws out of the attach handler.
        var settings = Substitute.For<ISettingsService>();
        settings.TabWidth.Returns(4);

        return new CodeEditorViewModel(
            Substitute.For<IWindowManager>(),
            Substitute.For<IEditorService>(),
            Substitute.For<IProjectService>(),
            eventBus,
            Substitute.For<ILspClient>(),
            settings,
            Substitute.For<IStatusBarService>(),
            Substitute.For<IBookmarkService>(),
            Substitute.For<HexIDE.Debugging.IBreakpointService>(),
            Substitute.For<HexIDE.Runtime.Debugging.IDebugController>(),
            Substitute.For<HexIDE.Debugging.IRunScope>(),
            localization);
    }

    private static KeyEventArgs Press(TextEditor editor, string gesture)
    {
        var parsed = KeyGesture.Parse(gesture);
        var key = new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = parsed.Key, KeyModifiers = parsed.KeyModifiers
        };
        editor.TextArea.RaiseEvent(key);
        return key;
    }
}
