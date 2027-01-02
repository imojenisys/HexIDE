// SPDX-License-Identifier: MIT
// Copyright (C) 2027 The HexIDE Authors
// This file is part of HexIDE.

using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Folding;
using AvaloniaEdit.Rendering;
using HexIDE.Bookmarks;
using HexIDE.Integration.Tests.Automation;
using HexIDE.Debugging;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Language;
using HexIDE.Localization;
using HexIDE.Lsp;
using HexIDE.Projects;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Tools.Diagnostics;
using HexIDE.Lsp.Messages;
using LspLocation = HexIDE.Lsp.Messages.Location;

namespace HexIDE.Integration.Tests.Views;

public class CodeEditorLineCommitTests
{
    public static TheoryData<string, string, string> SpacingRows
    {
        get
        {
            var rows = new TheoryData<string, string, string>();
            foreach (var route in new[] { "enter", "down", "click", "page" })
            {
                rows.Add(route, "dim n as long,s as string", "Dim n As Long, s As String");
                rows.Add(route, "n=n*3-4/2", "n = n * 3 - 4 / 2");
                rows.Add(route, "s=\"a\"&\"b\"", "s = \"a\" & \"b\"");
                rows.Add(route, "if n>1 then n=2", "If n > 1 Then n = 2");
                rows.Add(route, "n=-n", "n = -n");
                rows.Add(route, "call foo(n,s)", "Call foo(n, s)");
                rows.Add(route, "for n=1 to 3:next n", "For n = 1 To 3: Next n");
                rows.Add(route, "print #1,n;s", "Print #1, n; s");
                rows.Add(route, "x.y=a.b+1", "x.y = a.b + 1");
                rows.Add(route, "n = 1   +   2", "n = 1 + 2");
                rows.Add(route, "if n<>1 and not(n>=2) then", "If n <> 1 And Not (n >= 2) Then");
            }
            return rows;
        }
    }

    // The spacing rows are from #8329. Identifier casing is still the provider's separate correction.
    [AvaloniaTheory]
    [MemberData(nameof(SpacingRows))]
    public void LeavingSpacesTheTypedLine(string route, string typed, string expected)
    {
        using var scene = new EditorScene();
        scene.Type(typed);
        scene.Leave(route);

        scene.LineText(scene.TypedLine).Should().Be(expected);
        scene.Editor.TextArea.Caret.Line.Should().NotBe(scene.TypedLine);
        if (route == "click") scene.Editor.TextArea.Caret.Column.Should().Be(5);
    }

    [AvaloniaTheory]
    [InlineData("enter")]
    [InlineData("down")]
    public void WalkingPastOldSpacingKeepsIt(string route)
    {
        using var scene = new EditorScene(code: "Private Sub Go()\n    n=1  +  2\n    Debug.Print 1\nEnd Sub\n");
        scene.Editor.CaretOffset = scene.Vm.Document.GetLineByNumber(scene.TypedLine).EndOffset;
        scene.Leave(route);

        scene.LineText(scene.TypedLine).Should().Be("    n=1  +  2");
    }

    [AvaloniaTheory]
    [InlineData("enter")]
    [InlineData("down")]
    public void UndoAndRedoKeepSpacingWithTheCommit(string route)
    {
        using var scene = new EditorScene();
        var before = scene.Vm.Document.Text;
        scene.Type("n=1+2");
        var typed = scene.Vm.Document.Text;
        scene.Leave(route);
        scene.LineText(scene.TypedLine).Should().Be("n = 1 + 2");
        var committed = scene.Vm.Document.Text;

        scene.Undo();
        scene.Vm.Document.Text.Should().Be(route == "enter" ? typed : before);
        var redo = ApplicationCommands.RedoCommand.Gestures[0];
        scene.Press(redo.Key, (RawInputModifiers)redo.KeyModifiers);
        scene.Vm.Document.Text.Should().Be(committed);
    }

    [AvaloniaFact]
    public void SpacingWhilePausedDoesNotAskToReset()
    {
        using var scene = new EditorScene();
        scene.Type("n=1+2");
        scene.Debugger.State.Returns(DebugState.Paused);
        scene.Debugger.IsSessionActive.Returns(true);
        scene.Leave("down");

        scene.LineText(scene.TypedLine).Should().Be("n = 1 + 2");
        scene.WindowManager.DidNotReceiveWithAnyArgs().TaskModalMessageBox(default!, default, default, default, default);
    }

    [AvaloniaFact]
    public void SpacingKeepsMarksAndAnchorsAboveAFold()
    {
        using var scene = new EditorScene();
        scene.Type("n=1+2");
        scene.Vm.ToggleBreakpoint(scene.TypedLine).Should().BeTrue();
        scene.Vm.ToggleBookmark(scene.TypedLine).Should().BeTrue();
        var word = scene.Vm.Document.CreateAnchor(scene.TypedOffset + 4);
        word.MovementType = AnchorMovementType.AfterInsertion;
        var next = scene.Vm.Document.GetLineByNumber(scene.TypedLine + 1);
        var folds = (FoldingManager)scene.Editor.TextArea.TextView.GetService(typeof(FoldingManager))!;
        var fold = folds.CreateFolding(next.Offset + 4, next.EndOffset);
        fold.IsFolded = true;
        scene.Leave("down");

        scene.LineText(scene.TypedLine).Should().Be("n = 1 + 2");
        scene.Vm.HasBreakpoint(scene.TypedLine).Should().BeTrue();
        scene.Vm.BookmarkService.IsBookmarked(scene.Vm.Identity, scene.TypedLine - 1).Should().BeTrue();
        word.Offset.Should().Be(scene.TypedOffset + 8);
        scene.Vm.Document.GetCharAt(word.Offset).Should().Be('2');
        fold.IsFolded.Should().BeTrue();
        fold.StartOffset.Should().Be(next.Offset + 4);
    }

    [AvaloniaFact]
    public void CompletingAContinuedStatementSpacesItsTypedLinesWithEnter()
    {
        using var scene = new EditorScene();
        scene.Type("n=1+ _");
        scene.Leave("enter");
        scene.LineText(scene.TypedLine).Should().Be("n=1+ _");
        scene.Type("2*3");
        scene.Leave("enter");

        scene.LineText(scene.TypedLine).Should().Be("n = 1 + _");
        scene.LineText(scene.TypedLine + 1).Should().Be("2 * 3");
        scene.Undo();
        scene.LineText(scene.TypedLine).Should().Be("n=1+ _");
        scene.LineText(scene.TypedLine + 1).Should().Be("2*3");
    }

    [AvaloniaFact]
    public void DownCommitsTheLastPhysicalLineOfAContinuedStatement()
    {
        using var scene = new EditorScene();
        scene.Type("n=1+ _");
        scene.Leave("enter");
        scene.Type("2*3");
        scene.Leave("down");

        scene.LineText(scene.TypedLine).Should().Be("n=1+ _");
        scene.LineText(scene.TypedLine + 1).Should().Be("2 * 3");
    }

    [AvaloniaFact]
    public void EnterUndoesSpacingWithItsBlockCloser()
    {
        using var scene = new EditorScene();
        scene.Type("if n<>1 and not(n>=2) then");
        var typed = scene.Vm.Document.Text;
        scene.Leave("enter");

        scene.LineText(scene.TypedLine).Should().Be("If n <> 1 And Not (n >= 2) Then");
        scene.LineText(scene.TypedLine + 2).Should().Be("End If");
        scene.Undo();
        scene.Vm.Document.Text.Should().Be(typed);
    }

    [AvaloniaFact]
    public void EnterInsideATypedLineJustSplitsIt()
    {
        using var scene = new EditorScene();
        scene.Type("n=1+2");
        scene.Editor.CaretOffset -= 2;
        scene.Leave("enter");

        scene.LineText(scene.TypedLine).Should().Be("n=1");
        scene.LineText(scene.TypedLine + 1).Should().Be("+2");
    }

    [AvaloniaFact]
    public void SpacingOffStillCorrectsCaseAndQuotes()
    {
        using var scene = new EditorScene(space: false);
        scene.Type("if n>1 then s=\"abc");
        scene.Leave("down");
        scene.LineText(scene.TypedLine).Should().Be("If n>1 Then s=\"abc\"");
    }

    [AvaloniaFact]
    public void TypingBackToTheOriginalLineKeepsItsOldSpacing()
    {
        using var scene = new EditorScene(code: "Private Sub Go()\n    n=1  +  2\n    Debug.Print 1\nEnd Sub\n");
        scene.Editor.CaretOffset = scene.Vm.Document.GetLineByNumber(scene.TypedLine).EndOffset;
        scene.Type("0");
        scene.Press(Key.Back);
        scene.Leave("down");
        scene.LineText(scene.TypedLine).Should().Be("    n=1  +  2");
    }

    [AvaloniaTheory]
    [InlineData("", true)]
    [InlineData(" ", false)]
    [InlineData("x", false)]
    [InlineData("\n", false)]
    public void ProviderSpacingIsAppliedOnlyIfEveryEditTouchesOnlyBlanks(string invalid, bool accepted)
    {
        var format = Substitute.For<IProjectFileFormat, ILineSpacingFormatter>();
        ((ILineSpacingFormatter)format).SpaceLine(Arg.Any<IReadOnlyList<string>>(), 0, false, Arg.Any<ProjectDefinition>())
            .Returns(accepted
                ? [new TextChange(1, 0, " "), new TextChange(2, 0, " ")]
                : [new TextChange(1, 0, " "), new TextChange(2, invalid == " " ? 1 : 0, invalid)]);
        using var scene = new EditorScene(format: format);
        scene.Type("n=1");
        scene.Leave("down");

        scene.LineText(scene.TypedLine).Should().Be(accepted ? "n = 1" : "n=1");
        ((ILineSpacingFormatter)format).Received(1)
            .SpaceLine(Arg.Is<IReadOnlyList<string>>(lines => lines.SequenceEqual(new[] { "n=1" })),
                0, false, scene.Module.Owner);
    }

    // VB6 SP6 measurements for the text and the keyboard/pointer routes are in #9420 and its last comment.
    [AvaloniaTheory]
    [InlineData("down")]
    [InlineData("up")]
    [InlineData("page")]
    [InlineData("click")]
    [InlineData("home")]
    [InlineData("end")]
    [InlineData("left")]
    [InlineData("right")]
    public void LeavingRecasesOnlyTheTypedLineAndUndoesWithTyping(string route)
    {
        using var scene = new EditorScene();
        var before = scene.Vm.Document.Text;
        var (typed, corrected) = route is "up" or "page" or "click"
            ? ("msgbox \"abc", "MsgBox \"abc\"") : ("exit sub", "Exit Sub");
        scene.Type(typed);
        scene.Leave(route);

        scene.Vm.Document.Text.Should().Be(before.Insert(scene.TypedOffset, corrected));
        scene.Editor.TextArea.Caret.Line.Should().NotBe(scene.TypedLine);
        scene.Undo();
        scene.Vm.Document.Text.Should().Be(before);
    }

    public static TheoryData<string, string, string> QuoteRows
    {
        get
        {
            var rows = new TheoryData<string, string, string>();
            foreach (var route in new[] { "enter", "down" })
            {
                rows.Add(route, "msgbox \"abc", "MsgBox \"abc\"");
                rows.Add(route, "msgbox \"abc ", "MsgBox \"abc \"");
                rows.Add(route, "msgbox \"abc   ", "MsgBox \"abc   \"");
                rows.Add(route, "x = \"abc' note", "x = \"abc' note\"");
                rows.Add(route, "x = \"a\" & \"b", "x = \"a\" & \"b\"");
                rows.Add(route, "x = \"a\"\"b", "x = \"a\"\"b\"");
                rows.Add(route, "debug.print \"a\"; \"", "Debug.Print \"a\"; \"\"");
                rows.Add(route, "msgbox \"abc _", "MsgBox \"abc\" _");
                rows.Add(route, "' say \"no", "' say \"no");
                rows.Add(route, "Rem \"x", "Rem \"x");
                rows.Add(route, "Print \"a\"; \"", "Print \"a\"; \"\"");
                rows.Add(route, "exit sub", "Exit Sub");
                rows.Add(route, "doevents", "DoEvents");
                rows.Add(route, "x = now", "x = Now");
            }
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(QuoteRows))]
    public void QuoteAndCaseCorrectionOnEnterOrDeparture(string route, string typed, string corrected)
    {
        using var scene = new EditorScene();
        scene.Type(typed);
        scene.Leave(route);

        scene.LineText(scene.TypedLine).Should().Be(corrected);
        if (route == "enter")
            scene.Editor.TextArea.Caret.Line.Should().Be(scene.TypedLine + 1);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectionEndpointsFollowTheInsertedQuote(bool mouse)
    {
        using var scene = new EditorScene();
        scene.Type("msgbox \"abc");
        var lower = scene.Vm.Document.GetLineByNumber(scene.TypedLine + 1);
        var start = scene.Editor.CaretOffset;
        var scroll = scene.Editor.TextArea.TextView.ScrollOffset;
        if (mouse)
            scene.Drag(scene.TypedLine, start - scene.TypedOffset + 1, lower.LineNumber, 5);
        else
            scene.Press(Key.Down, RawInputModifiers.Shift);

        scene.LineText(scene.TypedLine).Should().Be("MsgBox \"abc\"");
        scene.Editor.TextArea.Caret.Line.Should().Be(lower.LineNumber);
        if (mouse) scene.Editor.TextArea.Caret.Column.Should().Be(5);
        scene.Editor.SelectionStart.Should().Be(start + 1);
        scene.Editor.SelectionStart.Should().BeLessThan(scene.Editor.CaretOffset);
        (scene.Editor.SelectionStart + scene.Editor.SelectionLength).Should().Be(scene.Editor.CaretOffset);
        scene.Editor.TextArea.TextView.ScrollOffset.Should().Be(scroll);
    }

    [AvaloniaTheory]
    [InlineData("find")]
    [InlineData("definition")]
    [InlineData("diagnostic")]
    public async Task NavigationCommandsCommitTheTypedLine(string route)
    {
        using var scene = new EditorScene(languageServer: true);
        scene.Type("msgbox \"abc");
        var target = scene.TypedLine + 1;
        var uri = scene.Vm.GetDocumentUriPublic();
        var from = new Position(target - 1, 4);
        var to = new Position(target - 1, 9);

        switch (route)
        {
            case "find":
                var dock = Substitute.For<IDocumentDockService>();
                dock.ActiveDocument.Returns(scene.Vm);
                var find = new FindReplaceViewModel(scene.WindowManager, dock, new LocalizationService())
                {
                    Scope = FindScope.CurrentModule,
                    SearchText = "Debug",
                };
                await find.FindNextAsync();
                break;
            case "definition":
                scene.Server.RequestDefinitionAsync(uri, Arg.Any<Position>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromResult<LspLocation[]?>([new(uri, new(from, to))]));
                var gesture = ApplicationCommands.GoToDefinitionCommand.Gestures[0];
                scene.Press(gesture.Key, (RawInputModifiers)gesture.KeyModifiers);
                break;
            case "diagnostic":
                var diagnostics = new DiagnosticsToolViewModel(Substitute.For<ILanguageConnectionRegistry>(),
                    scene.Server, Substitute.For<IDocumentDockService>(), scene.Editors, new LocalizationService());
                diagnostics.SelectedRow = new DiagnosticRow(uri, "test", new Diagnostic(new(from, to), "test"), "Error");
                diagnostics.NavigateSelected().Should().BeTrue();
                break;
        }
        Dispatcher.UIThread.RunJobs();

        scene.LineText(scene.TypedLine).Should().Be("MsgBox \"abc\"");
        scene.Editor.TextArea.Caret.Line.Should().Be(target);
        if (route == "find") scene.Editor.SelectedText.Should().Be("Debug");
        else scene.Editor.TextArea.Caret.Column.Should().Be(5);
    }

    [AvaloniaFact]
    public void EnterSplittingALiteralDoesNotAddAQuote()
    {
        using var scene = new EditorScene();
        scene.Type("msgbox \"abc");
        scene.Editor.CaretOffset--;
        scene.Leave("enter");

        scene.LineText(scene.TypedLine).Should().Be("msgbox \"ab");
        scene.LineText(scene.TypedLine + 1).Should().Be("c");
    }

    [AvaloniaFact]
    public void AProtectedLineAndAWholeReadOnlyFileAreLeftAlone()
    {
        using var scene = new EditorScene(code: "Private Sub Go()\n\n    Debug.Print 1\nEnd Sub\n");
        scene.Type("attribute Go.VB_Description = \"as");
        scene.Leave("down");
        scene.LineText(scene.TypedLine).Should().Be("attribute Go.VB_Description = \"as");

        scene.Editor.CaretOffset = scene.Vm.Document.GetLineByNumber(scene.TypedLine + 1).EndOffset;
        scene.Type(" : msgbox \"abc");
        scene.Module.MarkUnfaithfulToSave(UnfaithfulSaveCause.RefusedByFormat, "test");
        scene.Vm.IsReadOnly.Should().BeTrue();
        scene.Leave("down");
        scene.LineText(scene.TypedLine + 1).Should().EndWith(" : msgbox \"abc");
    }

    [AvaloniaFact]
    public void CorrectionWhilePausedDoesNotAskToReset()
    {
        using var scene = new EditorScene();
        scene.Type("msgbox \"abc");
        scene.Debugger.State.Returns(DebugState.Paused);
        scene.Debugger.IsSessionActive.Returns(true);
        scene.Leave("down");

        scene.LineText(scene.TypedLine).Should().Be("MsgBox \"abc\"");
        scene.WindowManager.DidNotReceiveWithAnyArgs().TaskModalMessageBox(default!, default, default, default, default);
    }

    [AvaloniaFact]
    public void AnotherEditGetsItsOwnUndoStep()
    {
        using var scene = new EditorScene();
        scene.Type("exit sub");
        scene.Vm.Document.Insert(scene.Vm.Document.TextLength, "' unrelated");
        var typed = scene.Vm.Document.Text;
        scene.Leave("down");
        scene.LineText(scene.TypedLine).Should().Be("Exit Sub");

        scene.Undo();
        scene.Vm.Document.Text.Should().Be(typed);
        scene.Undo();
        scene.Vm.Document.Text.Should().NotContain("' unrelated").And.Contain("exit sub");
    }

    [AvaloniaFact]
    public void UndoAndRedoNeverTurnTheReplayedLineIntoTyping()
    {
        using var scene = new EditorScene();
        var before = scene.Vm.Document.Text;
        scene.Type("exit sub");
        scene.Undo();
        scene.Vm.Document.Text.Should().Be(before);
        scene.Leave("down");
        scene.Vm.Document.UndoStack.CanRedo.Should().BeTrue();

        scene.Vm.Document.UndoStack.Redo();
        scene.Leave("down");
        scene.LineText(scene.TypedLine).Should().Be("exit sub");
    }

    [AvaloniaFact]
    public void LeavingWithAnUnrelatedEditOnTheRedoStackKeepsIt()
    {
        using var scene = new EditorScene();
        scene.Type("msgbox \"abc");
        scene.Vm.Document.Insert(scene.Vm.Document.TextLength, "' unrelated");
        scene.Vm.Document.UndoStack.Undo();
        scene.Editor.TextArea.Caret.Line.Should().Be(scene.TypedLine);

        scene.Leave("down");

        scene.LineText(scene.TypedLine).Should().Be("msgbox \"abc");
        scene.Vm.Document.UndoStack.CanRedo.Should().BeTrue();
        scene.Vm.Document.UndoStack.Redo();
        scene.Vm.Document.Text.Should().EndWith("' unrelated");
    }

    [AvaloniaFact]
    public async Task OpeningWalkingAndClosingAFileKeepsItsBytesAndDoesNotAskToSave()
    {
        await using var owned = new RealComposition();
        var setup = owned.Composition;
        var directory = Directory.CreateTempSubdirectory("hexide-line-commit-");
        var window = ToolbarAutomationNameTests.ShowMainView();
        try
        {
            var projectPath = Path.Join(directory.FullName, "P.vbp");
            var codePath = Path.Join(directory.FullName, "Module1.bas");
            File.WriteAllText(projectPath, "Type=Exe\r\nName=\"P\"\r\nModule=Module1; Module1.bas\r\n");
            File.WriteAllText(codePath, "Attribute VB_Name = \"Module1\"\r\nPrivate Sub Go()\r\n    exit sub\r\nEnd Sub\r\n");
            var bytes = File.ReadAllBytes(codePath);

            var main = (MainView)window.Content!;
            main.DataTemplates.Add(new ViewLocator());
            main.DataContext = setup.Root;
            await setup.ProjectService.OpenProject(projectPath);
            var module = setup.ProjectManager.LoadedProjects.Single().Modules.Single();
            setup.EditorService.EditCode(module);
            Dispatcher.UIThread.RunJobs();
            var vm = setup.DocumentDockService.OpenDocuments.OfType<CodeEditorViewModel>().Single();
            var view = main.GetVisualDescendants().OfType<CodeEditorView>().Single();
            var editor = view.FindControl<TextEditor>("TextEditor")!;
            editor.TextArea.Focus().Should().BeTrue();
            editor.CaretOffset = vm.BufferPrefixLength;
            var before = vm.Document.Text;

            PressKey(window, Key.Down);
            editor.TextArea.Caret.Line.Should().Be(vm.Document.GetLineByOffset(vm.BufferPrefixLength).LineNumber + 1);
            PressKey(window, Key.Down);
            PressKey(window, Key.Up);
            PressKey(window, Key.PageDown);
            vm.IsModified.Should().BeFalse();
            vm.Document.Text.Should().Be(before);
            vm.Document.UndoStack.CanUndo.Should().BeFalse();
            setup.DocumentDockService.TryCloseAny(tab => ReferenceEquals(tab, vm)).Should().BeTrue();
            Dispatcher.UIThread.RunJobs();
            setup.DocumentDockService.OpenDocuments.Should().NotContain(vm);
            window.OwnedWindows.Should().BeEmpty();
            File.ReadAllBytes(codePath).Should().Equal(bytes);
        }
        finally
        {
            setup.ProjectManager.UnloadAllProjects();
            window.Close();
            // Windows can hold a watched folder a moment longer than its watcher, and the test is over by then.
            try { directory.Delete(recursive: true); } catch (IOException) { }
        }
    }

    [AvaloniaFact]
    public void NewlineFormattingServerOwnsCorrectionEvenOnDeparture()
    {
        using var scene = new EditorScene(newlineFormatter: true);
        scene.Vm.SupportsOnTypeFormatting("\n").Should().BeTrue();
        scene.Type("msgbox \"abc");
        scene.Leave("down");
        scene.LineText(scene.TypedLine).Should().Be("msgbox \"abc");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OtherPaneAndOtherControlDoNotCommitTheTypingPanesLine(bool lowerPane)
    {
        using var scene = new EditorScene();
        scene.View.ToggleSplit();
        Dispatcher.UIThread.RunJobs();
        var panes = scene.View.GetVisualDescendants().OfType<TextEditor>().ToArray();
        var typed = panes[lowerPane ? 1 : 0];
        var other = panes[lowerPane ? 0 : 1];
        typed.TextArea.Focus().Should().BeTrue();
        typed.CaretOffset = scene.TypedOffset;
        scene.Type("exit sub");

        scene.ClickOutsideEditor();
        scene.LineText(scene.TypedLine).Should().Be("exit sub");

        other.TextArea.Focus().Should().BeTrue();
        scene.Leave("end");
        scene.LineText(scene.TypedLine).Should().Be("exit sub");

        typed.TextArea.Focus().Should().BeTrue();
        scene.Leave("down");
        scene.LineText(scene.TypedLine).Should().Be("Exit Sub");
    }

    [AvaloniaFact]
    public void OneHundredTypedAndCommittedLinesUndoToTheirOriginalText()
    {
        using var scene = new EditorScene();
        var random = new Random(9420);
        var before = scene.Vm.Document.Text;
        for (var i = 0; i < 100; i++)
        {
            scene.Editor.CaretOffset = scene.TypedOffset;
            var literal = new string((char)('a' + random.Next(26)), random.Next(1, 15));
            scene.Type($"msgbox \"{literal}");
            scene.Leave("down");
            scene.LineText(scene.TypedLine).Should().Be($"MsgBox \"{literal}\"");
            scene.Undo();
            scene.Vm.Document.Text.Should().Be(before);
        }
    }

    private static void PressKey(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private sealed class EditorScene : IDisposable
    {
        private const string Code = "Private Sub Go()\n    exit sub\n\n    Debug.Print 1234567890\nEnd Sub\n";
        private readonly Window window;
        public CodeEditorViewModel Vm { get; }
        public CodeEditorView View { get; }
        public TextEditor Editor { get; }
        private readonly TextBox otherControl = new();
        public ModuleDefinition Module { get; }
        public ILspClient Server { get; } = Substitute.For<ILspClient>();
        public IEditorService Editors { get; } = Substitute.For<IEditorService>();
        public IWindowManager WindowManager { get; } = Substitute.For<IWindowManager>();
        public IDebugController Debugger { get; } = Substitute.For<IDebugController>();
        public int TypedLine { get; }
        public int TypedOffset => Vm.Document.GetLineByNumber(TypedLine).Offset;

        public EditorScene(bool newlineFormatter = false, bool languageServer = false, string code = Code,
            bool space = true, IProjectFileFormat? format = null)
        {
            var settings = Substitute.For<ISettingsService>();
            settings.TabWidth.Returns(4);
            settings.SpaceCommittedLine.Returns(space);
            Server.IsRunning.Returns(languageServer || newlineFormatter);
            Server.SupportsOnTypeFormatting(Arg.Any<string>(), "\n").Returns(newlineFormatter);
            var project = new ProjectDefinition(VBProjectType.EXE, "P") { Format = format };
            Module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
            Module.UpdateCode(code);
            Vm = new CodeEditorViewModel(WindowManager, Editors,
                Substitute.For<IProjectService>(), Substitute.For<IEventBus>(), Server, settings,
                Substitute.For<IStatusBarService>(), new BookmarkService(), new BreakpointService(),
                Debugger, new RunScope(), new LocalizationService()).Initialize(Module);
            Editors.NavigateTo(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>()).Returns(call =>
            {
                var line = Vm.Document.GetLineByNumber(call.ArgAt<int>(1));
                Vm.NavigateToOffset(line.Offset + call.ArgAt<int>(2) - 1);
                return true;
            });
            View = new CodeEditorView { DataContext = Vm };
            var panel = new DockPanel();
            DockPanel.SetDock(otherControl, Avalonia.Controls.Dock.Top);
            panel.Children.Add(otherControl);
            panel.Children.Add(View);
            window = new Window { Width = 900, Height = 450, Content = panel };
            window.Show();
            window.SetRenderScaling(1.5);
            Dispatcher.UIThread.RunJobs();
            Editor = View.FindControl<TextEditor>("TextEditor")!;
            Editor.TextArea.Focus().Should().BeTrue();
            TypedLine = Vm.Document.GetLineByOffset(Vm.Document.Text.IndexOf("    Debug.Print", StringComparison.Ordinal)).LineNumber - 1;
            Editor.CaretOffset = TypedOffset;
            Dispatcher.UIThread.RunJobs();
            Vm.Document.UndoStack.ClearAll();
        }

        public string LineText(int number)
        {
            var line = Vm.Document.GetLineByNumber(number);
            return Vm.Document.GetText(line.Offset, line.Length);
        }

        public void Type(string text)
        {
            window.KeyTextInput(text);
            Dispatcher.UIThread.RunJobs();
        }

        public void Leave(string route)
        {
            switch (route)
            {
                case "enter": Press(Key.Enter); break;
                case "down": Press(Key.Down); break;
                case "up": Press(Key.Up); break;
                case "page": Press(Key.PageDown); break;
                // The editor has these two from the platform, and a headless one on a Mac has Windows' (seen on macOS 15).
                case "home": Press(Application.Current!.PlatformSettings!.HotkeyConfiguration.MoveCursorToTheStartOfDocument); break;
                case "end": Press(Application.Current!.PlatformSettings!.HotkeyConfiguration.MoveCursorToTheEndOfDocument); break;
                case "left":
                    Press(Key.Home);
                    Press(Key.Left);
                    break;
                case "right":
                    Press(Key.End);
                    Press(Key.Right);
                    break;
                case "click": Drag(TypedLine + 1, 5, TypedLine + 1, 5); break;
                default: throw new ArgumentOutOfRangeException(nameof(route));
            }
        }

        private void Press(List<KeyGesture> gestures) => Press(gestures[0].Key, (RawInputModifiers)gestures[0].KeyModifiers);

        public void Undo()
        {
            var gesture = ApplicationCommands.UndoCommand.Gestures[0];
            Press(gesture.Key, (RawInputModifiers)gesture.KeyModifiers);
        }

        public void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None) => PressKey(window, key, modifiers);

        public void Drag(int startLine, int startColumn, int endLine, int endColumn)
        {
            window.UpdateLayout();
            var start = Position(startLine, startColumn);
            var end = Position(endLine, endColumn);
            window.MouseDown(start, MouseButton.Left);
            if (start != end) window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }

        public void ClickOutsideEditor()
        {
            var point = otherControl.TranslatePoint(new Point(otherControl.Bounds.Width / 2, otherControl.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            otherControl.IsKeyboardFocusWithin.Should().BeTrue();
        }

        private Point Position(int line, int column)
        {
            var text = Editor.TextArea.TextView;
            var point = text.GetVisualPosition(new TextViewPosition(line, column), VisualYPosition.TextMiddle) - text.ScrollOffset;
            return text.TranslatePoint(point, window)!.Value;
        }

        public void Dispose()
        {
            window.Close();
            Vm.Dispose();
        }
    }
}
