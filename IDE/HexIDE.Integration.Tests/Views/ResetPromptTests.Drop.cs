using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;
using HexIDE.Bookmarks;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;
using HexIDE.Runtime;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Integration.Tests.Views;

public partial class ResetPromptTests
{
    public static IEnumerable<TheoryDataRow<string, bool, MessageBoxResult>> DropAnswers()
    {
        foreach (var from in new[] { "same pane", "split pane", "another window", "external", "copy" })
        foreach (var paused in new[] { false, true })
        foreach (var answer in new[] { MessageBoxResult.Ok, MessageBoxResult.Cancel })
            yield return new(from, paused, answer);
    }

    [AvaloniaTheory]
    [MemberData(nameof(DropAnswers))]
    public void A_text_drop_waits_for_the_drag_to_end_then_asks_once(string from, bool paused, MessageBoxResult choice)
    {
        var sourceVm = OpenForm();
        var source = Show(sourceVm);
        var targetVm = from == "another window" ? OpenForm() : sourceVm;
        var target = from switch
        {
            "split pane" => Split(),
            "another window" => Show(targetVm),
            _ => source,
        };
        if (paused) StopAtBreakpoint(targetVm);
        else debugController.State.Returns(DebugState.Running);

        var sourceBefore = source.Document.Text;
        var endRequests = 0;
        using var end = eventBus.Subscribe<EndProjectRequestedEvent>(_ => endRequests++);
        const string text = "Unload Me";
        var start = InCode(sourceVm);
        var insert = AfterSourceLine(target, InCode(targetVm));
        var targetBefore = target.Document.Text;
        var external = from == "external";
        var move = !external && from != "copy";
        var expectedTarget = targetBefore.Insert(insert, text);
        if (move && sourceVm == targetVm)
            expectedTarget = expectedTarget.Remove(start, text.Length);
        var expectedSource = sourceBefore.Remove(start, text.Length);

        if (external)
            DropText(target, insert, text);
        else
        {
            using var drag = StartSelectionDrag(source, start, text.Length);
            drag.DropOn(target, insert, copy: !move);
            Prompts().Should().Be(0, "the platform drag is still outstanding");
            target.Document.Text.Should().Be(targetBefore.Insert(insert, text));
            if (sourceVm != targetVm) source.Document.Text.Should().Be(sourceBefore);
            drag.Finish();
        }

        Prompts().Should().Be(1);
        target.Document.Text.Should().Be(expectedTarget);
        if (sourceVm != targetVm) source.Document.Text.Should().Be(expectedSource);
        endRequests.Should().Be(0);
        if (choice == MessageBoxResult.Cancel && sourceVm != targetVm)
        {
            source.Document.Insert(source.Document.TextLength, "' source edit while answering");
            target.Document.Insert(target.Document.TextLength, "' destination edit while answering");
        }

        Answer(choice);

        endRequests.Should().Be(choice == MessageBoxResult.Ok ? 1 : 0);
        target.Document.Text.Should().Be(choice == MessageBoxResult.Ok ? expectedTarget : targetBefore);
        if (sourceVm != targetVm)
            source.Document.Text.Should().Be(choice == MessageBoxResult.Ok ? expectedSource : sourceBefore);
    }

    [AvaloniaFact]
    public void Cancel_restores_a_move_and_later_edits_and_undo_goes_back_to_the_previous_edit()
    {
        debugController.IsSessionActive.Returns(false);
        var vm = OpenForm();
        var editor = Show(vm);
        var original = vm.Document.Text;
        editor.CaretOffset = InCode(vm);
        Type(editor, "    ");
        var beforeDrop = vm.Document.Text;
        debugController.IsSessionActive.Returns(true);
        StopAtBreakpoint(vm);

        var start = InCode(vm);
        using var drag = StartSelectionDrag(editor, start, "Unload Me".Length);
        drag.DropOn(editor, AfterSourceLine(editor, start));
        drag.Finish();
        Prompts().Should().Be(1);
        vm.Document.Insert(vm.Document.TextLength, "' a second change");

        Answer(MessageBoxResult.Cancel);

        vm.Document.Text.Should().Be(beforeDrop);
        ((CodeEditorView)windows[^1].Content!).Undo.Execute(null);
        vm.Document.Text.Should().Be(original);
    }

    [AvaloniaFact]
    public void Cancel_restores_the_code_under_the_header_the_designer_wrote_while_asking()
    {
        var vm = OpenForm();
        var editor = Show(vm);
        var body = vm.BufferBody;
        DropText(editor, InCode(vm), "drop");
        Prompts().Should().Be(1);
        var header = vm.Document.Text[..vm.BufferPrefixLength].Replace("\"Orders\"", "\"Orders and more\"");
        vm.RefreshPrefix(header);

        Answer(MessageBoxResult.Cancel);

        vm.Document.Text.Should().Be(header + body);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_drop_in_the_header_is_refused_without_a_question(bool paused, bool external)
    {
        var vm = OpenForm();
        var editor = Show(vm);
        if (paused) StopAtBreakpoint(vm);
        var before = vm.Document.Text;
        // The header starts at the first visible (folded) line.
        if (external)
            DropText(editor, 0, "drop");
        else
        {
            using var drag = StartSelectionDrag(editor, InCode(vm), "Unload Me".Length);
            drag.DropOn(editor, 0);
            drag.Finish();
        }
        vm.Document.Text.Should().Be(before);
        Prompts().Should().Be(0);
    }

    [AvaloniaFact]
    public void A_split_pane_refuses_a_move_onto_the_original_selection()
    {
        var vm = OpenForm();
        var first = Show(vm);
        var second = Split();
        var before = vm.Document.Text;
        var at = InCode(vm);

        using var drag = StartSelectionDrag(first, at, "Unload Me".Length);
        drag.DropOn(second, at + 2);
        drag.Finish();

        vm.Document.Text.Should().Be(before);
        Prompts().Should().Be(0);
    }

    [AvaloniaTheory]
    [InlineData(DragDropEffects.Move, false)]
    [InlineData(DragDropEffects.Copy | DragDropEffects.Move, true)]
    public void A_drop_from_another_program_can_only_accept_its_copy_offer(DragDropEffects offer, bool accepts)
    {
        var vm = OpenForm();
        var editor = Show(vm);
        var before = vm.Document.Text;
        var at = InCode(vm);
        var effect = DropText(editor, at, "drop", offer);

        vm.Document.Text.Should().Be(accepts ? before.Insert(at, "drop") : before);
        Prompts().Should().Be(accepts ? 1 : 0);
        effect.Should().Be(accepts ? DragDropEffects.Copy : DragDropEffects.None);
        if (accepts)
        {
            Answer(MessageBoxResult.Cancel);
            vm.Document.Text.Should().Be(before);
        }
    }

    [AvaloniaFact]
    public void A_drop_in_the_editable_body_at_a_deferred_halt_lands_without_a_question()
    {
        var vm = OpenForm();
        var editor = Show(vm);
        Halt(vm, mayChange: false);
        var before = vm.Document.Text;
        var at = InCode(vm);
        DropText(editor, at, "' ");
        vm.Document.Text.Should().Be(before.Insert(at, "' "));
        Prompts().Should().Be(0);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Both_ends_of_a_move_must_fit_the_editable_body_at_a_deferred_halt(bool withinBody)
    {
        var vm = OpenForm();
        var editor = Show(vm);
        Halt(vm, mayChange: false);
        var before = vm.Document.Text;
        var body = InCode(vm);
        var source = withinBody ? body : before.IndexOf("Private Sub", StringComparison.Ordinal);
        var target = vm.Document.GetLineByOffset(body).EndOffset;
        var text = before.Substring(source, 6);

        using var drag = StartSelectionDrag(editor, source, text.Length);
        drag.DropOn(editor, target);
        drag.Finish();

        vm.Document.Text.Should().Be(before.Insert(target, text).Remove(source, text.Length));
        Prompts().Should().Be(withinBody ? 0 : 1);
        if (!withinBody)
        {
            Answer(MessageBoxResult.Cancel);
            vm.Document.Text.Should().Be(before);
        }
    }

    [AvaloniaTheory]
    [InlineData(MessageBoxResult.Cancel, "1")]
    [InlineData(MessageBoxResult.Ok, "10")]
    public async Task The_code_shown_after_the_drop_answer_is_the_code_that_runs(MessageBoxResult choice, string value)
    {
        var debugger = new DebugController();
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode("Sub Main()\n    Debug.Print 1\nEnd Sub\n".ReplaceLineEndings("\r\n"));
        project.AddModule(module);
        var settings = Substitute.For<ISettingsService>();
        settings.TabWidth.Returns(4);
        var vm = new CodeEditorViewModel(windowManager, Substitute.For<IEditorService>(), Substitute.For<IProjectService>(),
            eventBus, lsp, settings, Substitute.For<IStatusBarService>(), new BookmarkService(),
            breakpoints, debugger, runScope, Substitute.For<ILocalizationService>()).Initialize(module);
        made.Add(vm);
        var editor = Show(vm);
        var at = editor.Document.Text.IndexOf("Print 1", StringComparison.Ordinal) + "Print 1".Length;
        var line = editor.Document.GetLineByOffset(at).LineNumber;
        breakpoints.Toggle(DocumentIdentity.For(module), line);
        await StartInterpreterAtBreakpoint(project, debugger);
        var printed = new TaskCompletionSource<string>();
        void OnOutput(string text) => printed.TrySetResult(text.Trim());
        VBDebugConsole.Written += OnOutput;
        try
        {
            DropText(editor, at, "0");
            Prompts().Should().Be(1);
            Answer(choice);
            AssertRunAfterAnswer(debugger, reset: choice == MessageBoxResult.Ok);
            editor.Document.GetLineByNumber(line).Length.Should().Be("    Debug.Print ".Length + value.Length);
            editor.Document.GetText(editor.Document.GetLineByNumber(line)).Trim().Should().Be("Debug.Print " + value);
            if (choice == MessageBoxResult.Ok)
            {
                breakpoints.Toggle(DocumentIdentity.For(module), line);
                runner!.RunProject(project);
            }
            else
                debugger.Continue();
            (await printed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Should().Be(value);
        }
        finally { VBDebugConsole.Written -= OnOutput; }
    }

    private static DragDropEffects DropText(TextEditor editor, int offset, string text, DragDropEffects offer = DragDropEffects.Copy)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateText(text));
        using ((IDisposable)data)
            return DropAt(editor, offset, data, offer, RawInputModifiers.None);
    }

    private static int AfterSourceLine(TextEditor editor, int source) =>
        editor.Document.GetLineByOffset(source).NextLine!.EndOffset;

    private static DragDropEffects DropAt(TextEditor editor, int offset, IDataTransfer data, DragDropEffects effects,
        RawInputModifiers modifiers)
    {
        var (window, point) = PointAt(editor, offset);
        var platform = window.PlatformImpl!;
        var property = platform.GetType().GetProperty("Input")!;
        var input = (Action<RawInputEventArgs>)property.GetValue(platform)!;
        window.DragDrop(point, RawDragEventType.DragEnter, data, effects, modifiers);
        var result = DragDropEffects.None;
        property.SetValue(platform, (Action<RawInputEventArgs>)(e =>
        {
            input(e);
            if (e is RawDragEvent drop)
                result = (DragDropEffects)typeof(RawDragEvent).GetProperty("Effects")!.GetValue(drop)!;
        }));
        try { window.DragDrop(point, RawDragEventType.Drop, data, effects, modifiers); }
        finally { property.SetValue(platform, input); }
        return result;
    }

    private static (Window Window, Point Point) PointAt(TextEditor editor, int offset)
    {
        var window = (Window)TopLevel.GetTopLevel(editor)!;
        window.UpdateLayout();
        var view = editor.TextArea.TextView;
        var at = view.GetVisualPosition(new TextViewPosition(editor.Document.GetLocation(offset)), VisualYPosition.TextMiddle);
        return (window, view.TranslatePoint(at - view.ScrollOffset + new Vector(0.2, 0), window)!.Value);
    }

    private static HeldEditorDrag StartSelectionDrag(TextEditor source, int offset, int length)
    {
        var drag = new HeldEditorDrag();
        source.TextArea.Focus();
        source.Select(offset, length);
        var (window, point) = PointAt(source, offset + 2);
        window.MouseDown(point, MouseButton.Left);
        window.MouseMove(point + new Vector(8, 0), RawInputModifiers.LeftMouseButton);
        return drag;
    }

    // Only the platform boundary is substituted. AvaloniaEdit starts the drag from the mouse,
    // and the drop goes through Avalonia's raw input, hit test and routed event.
    private sealed class HeldEditorDrag : IDisposable
    {
        private readonly IDisposable scope;
        private readonly TaskCompletionSource<DragDropEffects> completion = new();
        private IDataTransfer? data;
        private DragDropEffects effects;
        private DragDropEffects result;

        public HeldEditorDrag()
        {
            // Avalonia omits its platform binding and the drag method from the reference assemblies.
            var locator = typeof(AvaloniaLocator);
            scope = (IDisposable)locator.GetMethod("EnterScope")!.Invoke(null, null)!;
            var platform = Substitute.For<IPlatformDragSource>();
            var start = typeof(IPlatformDragSource).GetMethod("DoDragDropAsync")!;
            var call = (Task<DragDropEffects>)start.Invoke(platform,
                [Arg.Any<PointerPressedEventArgs>(), Arg.Any<IDataTransfer>(), Arg.Any<DragDropEffects>()])!;
            call.Returns(args =>
            {
                data = args.Arg<IDataTransfer>();
                effects = args.Arg<DragDropEffects>();
                return completion.Task;
            });
            var current = locator.GetProperty("CurrentMutable")!.GetValue(null);
            locator.GetMethod("BindToSelf")!.MakeGenericMethod(typeof(IPlatformDragSource)).Invoke(current, [platform]);
        }

        public void DropOn(TextEditor editor, int offset, bool copy = false)
        {
            data.Should().NotBeNull("a mouse drag starting inside the selection should reach the platform");
            result = DropAt(editor, offset, data!, effects, copy ? RawInputModifiers.Control : RawInputModifiers.None);
        }

        public void Finish()
        {
            completion.TrySetResult(result);
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose()
        {
            Finish();
            data?.Dispose();
            scope.Dispose();
        }
    }
}
