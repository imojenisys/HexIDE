using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;
using HexIDE.Bookmarks;
using HexIDE.Debugging;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;
using HexIDE.Projects;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Integration.Tests.Views;

public sealed class CodeEditorTypingUndoTests
{
    // #8549 measured these runs with real keys in the VB6 SP6 code window.
    [AvaloniaTheory]
    [InlineData("' note")]
    [InlineData("' one two three")]
    public void OneUndoAndRedoForTheWholeLine(string typed)
    {
        using var f = new Fixture();
        var start = f.Editor.CaretOffset;
        f.Type(typed);

        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
        f.Editor.CaretOffset.Should().Be(start);

        f.Redo();
        f.Body.Should().Be(Fixture.Opening + typed);
    }

    [AvaloniaFact]
    public async Task ALongPauseDoesNotEndTheRun()
    {
        using var f = new Fixture();
        f.Type("' one");
        await Task.Delay(TimeSpan.FromSeconds(2.5), TestContext.Current.CancellationToken);
        f.Type(" two");

        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
    }

    [AvaloniaFact]
    public void EnterSeparatesTwoTypingRuns()
    {
        using var f = new Fixture();
        f.Type("' one");
        f.Press(Key.Enter);
        f.Type("' two");

        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one\n");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
    }

    [AvaloniaFact]
    public void EnterKeepsItsIndentAndCloserTogether()
    {
        using var f = new Fixture("Private Sub Test()\n    ");
        f.Type("if True then");
        var typed = f.Body;
        f.Press(Key.Enter);
        var entered = f.Body;
        entered.Should().Contain("    If True Then\n        \n    End If");
        f.Type("' body");

        f.Undo();
        f.Body.Should().Be(entered);
        f.Undo();
        f.Body.Should().Be(typed);
        f.Undo();
        f.Body.Should().Be("Private Sub Test()\n    ");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovingTheCaretAwayAndBackEndsTheRun(bool pointer)
    {
        using var f = new Fixture();
        f.Type("' one");
        var end = f.Editor.CaretOffset;
        if (pointer)
        {
            Click(end - 2);
            f.Editor.CaretOffset.Should().Be(end - 2);
            Click(end);
        }
        else
        {
            f.Press(Key.Left);
            f.Editor.CaretOffset.Should().Be(end - 1);
            f.Press(Key.Right);
        }
        f.Editor.CaretOffset.Should().Be(end);
        f.Type(" two");

        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);

        void Click(int offset)
        {
            var area = f.Editor.TextArea;
            var view = area.TextView;
            var position = new TextViewPosition(f.Editor.Document.GetLocation(offset));
            var point = view.GetVisualPosition(position, VisualYPosition.LineMiddle) - view.ScrollOffset;
            var inWindow = view.TranslatePoint(point, f.Window)!.Value;
            f.Window.MouseDown(inWindow, MouseButton.Left);
            f.Window.MouseUp(inWindow, MouseButton.Left);
        }
    }

    [AvaloniaFact]
    public void TypingOverASelectionIsItsOwnStep()
    {
        using var f = new Fixture();
        f.Type("' one");
        f.Press(Key.Left, KeyModifiers.Shift);
        f.Type("Xyz");

        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' onX");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
    }

    [AvaloniaFact]
    public void TabIsItsOwnStep()
    {
        using var f = new Fixture();
        f.Type("' one");
        f.Press(Key.Tab);
        var indented = f.Body;
        indented.Should().StartWith(Fixture.Opening + "' one").And.NotBe(Fixture.Opening + "' one");
        f.Type("two");

        f.Undo();
        f.Body.Should().Be(indented);
        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
    }

    [AvaloniaTheory]
    [InlineData(Key.Back)]
    [InlineData(Key.Delete)]
    public void ConsecutiveDeletesInTheSameDirectionAreTheirOwnStep(Key key)
    {
        using var f = new Fixture("' abcdef");
        if (key == Key.Delete)
            f.Editor.CaretOffset -= 2;
        f.Press(key);
        f.Press(key);
        f.Body.Should().Be("' abcd");

        f.Undo();
        f.Body.Should().Be("' abcdef");
        f.Redo();
        f.Body.Should().Be("' abcd");
    }

    [AvaloniaFact]
    public void BackspaceAndDeleteAreSeparateFromTypingAndEachOther()
    {
        using var f = new Fixture("' abc");
        f.Editor.CaretOffset--;
        f.Type("XY");
        f.Press(Key.Back);
        f.Press(Key.Delete);
        f.Body.Should().Be("' abX");

        f.Undo();
        f.Body.Should().Be("' abXc");
        f.Undo();
        f.Body.Should().Be("' abXYc");
        f.Undo();
        f.Body.Should().Be("' abc");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClipboardEditsAreTheirOwnStep(bool cut)
    {
        using var f = new Fixture();
        f.Type("' one");
        if (cut)
        {
            f.Press(Key.Left, KeyModifiers.Shift);
            f.Press(ApplicationCommands.CutCommand.Gestures[0]);
        }
        else
        {
            await f.Window.Clipboard!.SetTextAsync(" pasted");
            f.Press(ApplicationCommands.PasteCommand.Gestures[0]);
        }
        var clipboardEdit = cut ? "' on" : "' one pasted";
        f.Body.Should().Be(Fixture.Opening + clipboardEdit);
        f.Type(" new");

        f.Undo();
        f.Body.Should().Be(Fixture.Opening + clipboardEdit);
        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
    }

    [AvaloniaFact]
    public void TypingAfterUndoOrRedoStartsANewRun()
    {
        using var f = new Fixture();
        f.Type("' one");
        f.Press(Key.Left);
        f.Press(Key.Right);
        f.Type(" two");
        f.Undo();
        f.Type(" three");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        f.Redo();
        f.Body.Should().Be(Fixture.Opening + "' one three");
        var redone = f.Body;
        f.Type(" more");
        f.Undo();
        f.Body.Should().Be(redone);
        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
    }

    [AvaloniaFact]
    public async Task UndoAfterASaveStopsAtTheSavedTextAndClearsTheModifiedMark()
    {
        using var f = new Fixture();
        f.Type("' saved");
        f.Vm.IsModified.Should().BeTrue();
        f.Vm.SaveModule();
        await f.Vm.LatestSave!;
        f.Vm.IsModified.Should().BeFalse();
        f.Type(" more");
        f.Vm.IsModified.Should().BeTrue();

        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' saved");
        f.Vm.IsModified.Should().BeFalse();
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
        f.Vm.IsModified.Should().BeTrue();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOutsideEditEndsTheRunEvenAtAnUnchangedCaret(bool formatting)
    {
        using var f = new Fixture(Fixture.Opening.ReplaceLineEndings("\r\n"));
        f.Type("' one");
        var offset = f.Editor.CaretOffset;
        var line = f.Editor.Document.GetLineByOffset(offset).PreviousLine;
        if (formatting)
            f.Vm.ApplyFormatting([new TextEdit(new(new(line.LineNumber - 1, 2), new(line.LineNumber - 1, 3)), "A")]);
        else
            f.Editor.Document.Replace(line.Offset + 2, 1, "A");
        f.Editor.CaretOffset.Should().Be(offset);
        f.Type(" two");

        f.Undo();
        f.Body.Should().Be("' Anchor\n' one");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
    }

    [AvaloniaFact]
    public void SplitPanesHaveIndependentRunsInTheSharedHistory()
    {
        using var f = new Fixture();
        f.View.ToggleSplit();
        Dispatcher.UIThread.RunJobs();
        var second = f.View.GetVisualDescendants().OfType<TextEditor>().Single(editor => editor != f.Editor);
        f.Type("' one");

        second.TextArea.Focus().Should().BeTrue();
        var start = second.CaretOffset = f.Editor.CaretOffset;
        var passive = f.Editor.CaretOffset = f.Editor.Document.GetLineByOffset(start).PreviousLine.Offset;
        f.Type(" two");
        f.Undo();
        f.Body.Should().Be(Fixture.Opening + "' one");
        second.CaretOffset.Should().Be(start);
        f.Editor.CaretOffset.Should().Be(passive);
        f.Undo();
        f.Body.Should().Be(Fixture.Opening);
    }

    private sealed class Fixture : IDisposable
    {
        public const string Opening = "' anchor\n";
        public CodeEditorViewModel Vm { get; }
        public CodeEditorView View { get; }
        public Window Window { get; }
        public TextEditor Editor { get; }
        public string Body => Vm.BufferBody.ReplaceLineEndings("\n");

        public Fixture(string body = Opening)
        {
            var bus = new EventBus();
            var projectService = Substitute.For<IProjectService>();
            var settings = Substitute.For<ISettingsService>();
            settings.TabWidth.Returns(4);
            var module = new ModuleDefinition(new ProjectDefinition(VBProjectType.EXE, "P"), "Module1", ModuleKind.StandardModule);
            module.UpdateCode(body);
            Vm = new CodeEditorViewModel(Substitute.For<IWindowManager>(), Substitute.For<IEditorService>(),
                projectService, bus, Substitute.For<ILspClient>(), settings, Substitute.For<IStatusBarService>(),
                new BookmarkService(), new BreakpointService(), Substitute.For<IDebugController>(), new RunScope(),
                Substitute.For<ILocalizationService>()).Initialize(module);
            projectService.SaveModule(module, false).Returns(_ =>
            {
                bus.Publish(new ApplyAllUnsavedChangesEvent());
                bus.Publish(new DocumentSavedEvent(null, module));
                return Task.FromResult(true);
            });

            View = new CodeEditorView { DataContext = Vm };
            Window = new Window { Content = View, Width = 900, Height = 600 };
            Window.Show();
            Dispatcher.UIThread.RunJobs();
            Editor = View.FindControl<TextEditor>("TextEditor")!;
            Editor.CaretOffset = Editor.Document.TextLength;
            Editor.TextArea.Focus().Should().BeTrue();
        }

        public void Type(string text)
        {
            foreach (var character in text)
                Window.KeyTextInput(character.ToString());
            Dispatcher.UIThread.RunJobs();
        }

        public void Press(KeyGesture gesture) => Press(gesture.Key, gesture.KeyModifiers);

        public void Press(Key key, KeyModifiers modifiers = KeyModifiers.None)
        {
            var raw = (RawInputModifiers)modifiers;
            Window.KeyPress(key, raw, PhysicalKey.None, null);
            Window.KeyRelease(key, raw, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
        }

        public void Undo() => Press(ApplicationCommands.UndoCommand.Gestures[0]);
        public void Redo() => Press(ApplicationCommands.RedoCommand.Gestures[0]);

        public void Dispose()
        {
            Window.Close();
            Vm.Dispose();
        }
    }
}
