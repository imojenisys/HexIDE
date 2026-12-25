using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Integration.Tests.Automation;
using HexIDE.Runtime.ProjectElements;
using HexIDE.VisualDesigner;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace HexIDE.Integration.Tests.Steps;

/// <summary>
/// Long runs of random, ordinary steps through the real main window, checked against what must always hold.
/// STEPS_SECONDS, STEPS_SEED, STEPS_LENGTH, STEPS_LOG and STEPS_ONLY (a comma list of operations) come from the environment;
/// STEPS_REPLAY names a file of steps to run instead.
/// </summary>
public class RandomStepsTests
{
    private static readonly string LogPath = Environment.GetEnvironmentVariable("STEPS_LOG") is { Length: > 0 } path
        ? path : Path.Combine(Path.GetTempPath(), "random-steps.txt");

    [AvaloniaFact]
    public async Task Random_ordinary_steps_lose_nothing()
    {
        var seconds = int.Parse(Environment.GetEnvironmentVariable("STEPS_SECONDS") ?? "10");
        var seed = int.Parse(Environment.GetEnvironmentVariable("STEPS_SEED") ?? "1");
        var length = int.Parse(Environment.GetEnvironmentVariable("STEPS_LENGTH") ?? "30");
        var clock = Stopwatch.StartNew();
        var found = new Dictionary<string, int>();
        File.WriteAllText(LogPath, "");

        if (Environment.GetEnvironmentVariable("STEPS_REPLAY") is { Length: > 0 } replay)
        {
            var steps = File.ReadAllLines(replay).Where(l => l.Trim().Length > 0).Select(Step.Parse).ToList();
            var failure = await Session.Run(steps, Note);
            Note($"REPLAY {(failure is null ? "passed" : failure.ToString())}");
            failure.Should().BeNull();
            return;
        }

        int runs = 0, total = 0;
        for (; clock.Elapsed.TotalSeconds < seconds; seed++, runs++)
        {
            var steps = Step.Generate(seed, length);
            total += steps.Count;
            var failure = await Session.Run(steps);
            if (failure is null) continue;
            found[failure.Kind] = found.GetValueOrDefault(failure.Kind) + 1;
            if (found[failure.Kind] > 2) continue;
            var shortest = await Shorten(steps, failure, clock, seconds + 30);
            Note($"SEED {seed}: {shortest.Failure}\n  {string.Join("\n  ", shortest.Steps)}\n");
        }
        await Session.Done();
        Note($"{runs} runs, {total} steps, {clock.Elapsed.TotalSeconds:0} s, last seed {seed - 1}. " +
             (found.Count == 0 ? "Nothing failed." : string.Join("; ", found.Select(f => $"{f.Key}: {f.Value}"))));
        Note("Times: " + string.Join(", ", Session.Times.OrderByDescending(t => t.Value.Ms).Take(14)
            .Select(t => $"{t.Key} {t.Value.Ms / t.Value.Count:0} ms x{t.Value.Count}")));
        found.Should().BeEmpty();
    }

    // Leaves out steps while the same kind of failure stays: halves first, then single steps.
    private static async Task<(List<Step> Steps, Failure Failure)> Shorten(List<Step> steps, Failure failure, Stopwatch clock, int until)
    {
        steps = steps.Take(failure.At + 1).ToList();
        for (var size = Math.Max(1, steps.Count / 2); size >= 1;)
        {
            var shorter = false;
            for (var at = steps.Count - size; at > -size && clock.Elapsed.TotalSeconds < until; at -= size)
            {
                var from = Math.Max(0, at);
                var fewer = steps.Take(from).Concat(steps.Skip(from + size)).ToList();
                if (fewer.Count == steps.Count) continue;
                if (await Session.Run(fewer) is not { } still || still.Kind != failure.Kind) continue;
                (steps, failure, shorter) = (fewer.Take(still.At + 1).ToList(), still, true);
                at = Math.Min(at, steps.Count);
            }
            if (size == 1 && !shorter) break;
            if (!shorter || size > 1) size = Math.Max(1, size / 2);
            if (clock.Elapsed.TotalSeconds >= until) break;
        }
        return (steps, failure);
    }

    private static void Note(string text) => File.AppendAllText(LogPath, text + "\n");
}

internal sealed record Failure(string Kind, string Detail, int At)
{
    public override string ToString() => $"{Kind} at step {At}: {Detail}";
}

/// <summary>One step. A and B are read modulo what there is when the step runs, so a step stays usable when others are left out.</summary>
internal sealed record Step(string Op, int A, int B)
{
    public static readonly (string Op, int Weight)[] Kinds =
    [
        ("code", 6), ("designer", 2), ("tab", 4), ("close", 2),
        ("caret", 10), ("type", 16), ("enter", 8), ("backspace", 6), ("delete", 4), ("tabkey", 2), ("outdent", 1),
        ("select", 6), ("selectall", 1), ("copy", 3), ("cut", 3), ("paste", 5), ("deleteline", 2),
        ("undo", 12), ("redo", 6), ("split", 1), ("save", 4), ("saveall", 1), ("backup", 2), ("property", 2),
        ("add", 2), ("remove", 1), ("rename", 3), ("saveas", 1), ("reopen", 1), ("tag", 0),
    ];

    public static readonly string[] Texts =
    [
        "x = 1", "Dim a As Long", "Private Sub Foo()", "End Sub", "' note", "\"text\"", "If a Then", "End If", "Command1.Caption = \"OK\"",
        "a", " ", ".", "(", "Function F(ByVal b As String) As Long", "End Function", "#If Win64 Then", "#End If", "Attribute x", "_", "For i = 1 To 3",
    ];

    public static List<Step> Generate(int seed, int length)
    {
        var only = Environment.GetEnvironmentVariable("STEPS_ONLY")?.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var kinds = Kinds.Where(k => only is null ? k.Weight > 0 : only.Contains(k.Op)).Select(k => (k.Op, Weight: Math.Max(1, k.Weight))).ToArray();
        var random = new Random(seed);
        var steps = new List<Step> { new("code", random.Next(1000), 0) };
        while (steps.Count < length)
        {
            var pick = random.Next(kinds.Sum(k => k.Weight));
            var op = kinds.First(k => (pick -= k.Weight) < 0).Op;
            steps.Add(new Step(op, random.Next(1000), random.Next(1000)));
        }
        return steps;
    }

    public static Step Parse(string line)
    {
        var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return new Step(parts[0], int.Parse(parts[1]), int.Parse(parts[2]));
    }

    public override string ToString() => $"{Op} {A} {B}" + (Op == "type" ? $"   ({Texts[A % Texts.Length]})" : "");
}

/// <summary>The real composition over a project in a folder of its own, driven through the main window's keyboard and commands.</summary>
internal sealed class Session : IAsyncDisposable
{
    private static readonly Encoding Ansi = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private const string Frm =
        "VERSION 5.00\r\nBegin VB.Form Form1 \r\n   Caption         =   \"Form1\"\r\n   ClientHeight    =   3195\r\n   ClientLeft      =   60\r\n" +
        "   ClientTop       =   345\r\n   ClientWidth     =   4680\r\n   LinkTopic       =   \"Form1\"\r\n   ScaleHeight     =   3195\r\n" +
        "   ScaleWidth      =   4680\r\n   StartUpPosition =   3  'Windows Default\r\n   Begin VB.CommandButton Command1 \r\n" +
        "      Caption         =   \"Command1\"\r\n      Height          =   495\r\n      Left            =   1200\r\n      TabIndex        =   0\r\n" +
        "      Top             =   960\r\n      Width           =   1215\r\n   End\r\nEnd\r\nAttribute VB_Name = \"Form1\"\r\n" +
        "Attribute VB_GlobalNameSpace = False\r\nAttribute VB_Creatable = False\r\nAttribute VB_PredeclaredId = True\r\nAttribute VB_Exposed = False\r\n" +
        "Option Explicit\r\n\r\nPrivate Sub Command1_Click()\r\n    Dim n As Long\r\n    n = 1\r\nEnd Sub\r\n";

    private const string Bas =
        "Attribute VB_Name = \"Module1\"\r\nOption Explicit\r\n\r\nPublic Total As Long\r\n\r\nPublic Sub Add(ByVal n As Long)\r\n    Total = Total + n\r\nEnd Sub\r\n";

    private const string Cls =
        "VERSION 1.0 CLASS\r\nBEGIN\r\n  MultiUse = -1  'True\r\n  Persistable = 0  'NotPersistable\r\n  DataBindingBehavior = 0  'vbNone\r\n" +
        "  DataSourceBehavior  = 0  'vbNone\r\n  MTSTransactionMode  = 0  'NotAnMTSObject\r\nEND\r\nAttribute VB_Name = \"Class1\"\r\n" +
        "Attribute VB_GlobalNameSpace = False\r\nAttribute VB_Creatable = True\r\nAttribute VB_PredeclaredId = False\r\nAttribute VB_Exposed = False\r\n" +
        "Option Explicit\r\n\r\nPrivate mName As String\r\n\r\nPublic Property Get Name() As String\r\nAttribute Name.VB_Description = \"The name\"\r\nAttribute Name.VB_UserMemId = 0\r\n    Name = mName\r\nEnd Property\r\n\r\nPublic Sub Clear()\r\nAttribute Clear.VB_Description = \"Empties it\"\r\n    mName = \"\"\r\nEnd Sub\r\n";

    private const string Vbp =
        "Type=Exe\r\nForm=Form1.frm\r\nModule=Module1; Module1.bas\r\nClass=Class1; Class1.cls\r\nStartup=\"Form1\"\r\nName=\"Project1\"\r\n";

    private readonly RealComposition owned = new();
    private string folder = Directory.CreateTempSubdirectory("hexide-steps-").FullName;
    private readonly LogCatcher log = new();
    private readonly LayoutSaveRedirect layout = new();
    private readonly List<Window> open = [];
    private readonly IDisposable opening, closing;
    private readonly FieldInfo lifetimeField;
    private readonly object? lifetimeBefore;
    private readonly MainView mainBefore = Static.MainView;
    private readonly Window window;
    private readonly MainView main;
    private readonly Input input;
    private readonly List<string> boxes = [];
    // What each code window held when it was opened, which undoing everything must give back.
    private readonly Dictionary<CodeEditorViewModel, string> atOpen = [];
    private int answer;
    // A rename, a designer change or a save has written into the code windows itself, after which redo is known to be cut short.
    private bool ownWrites;

    /// <summary>Faults already reported, which a run steps around: STEPS_KNOWN, a comma list.</summary>
    private static readonly string[] Known = (Environment.GetEnvironmentVariable("STEPS_KNOWN") ?? "").Split(',');

    private DISetup Ide => owned.Composition;
    private ProjectDefinition? Project => Ide.ProjectManager.LoadedProjects.FirstOrDefault();

    private Session()
    {
        opening = Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) => open.Add(w));
        closing = Window.WindowClosedEvent.AddClassHandler<Window>((w, _) => open.Remove(w));
        var root = layout.Root(owned);
        // Small, because every frame it paints costs time and nothing here reads one.
        window = ToolbarAutomationNameTests.ShowMainView(new Window { Width = 900, Height = 420 });
        input = new Input(window);
        main = (MainView)window.Content!;
        main.DataTemplates.Add(new ViewLocator());
        main.DataContext = root;
        Static.MainView = main;
        var lifetime = Substitute.For<IClassicDesktopStyleApplicationLifetime>();
        lifetime.MainWindow.Returns(window);
        lifetime.Windows.Returns(_ => open.ToArray());
        lifetimeField = typeof(Avalonia.Application).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(f => f.FieldType == typeof(IApplicationLifetime));
        lifetimeBefore = lifetimeField.GetValue(Avalonia.Application.Current!);
        lifetimeField.SetValue(Avalonia.Application.Current!, lifetime);
    }

    /// <summary>How long each part has taken, by operation, over the whole test.</summary>
    public static readonly Dictionary<string, (double Ms, int Count)> Times = [];

    private static async Task Timed(string part, Func<Task> work)
    {
        var clock = Stopwatch.StartNew();
        try { await work(); }
        finally
        {
            var (ms, count) = Times.GetValueOrDefault(part);
            Times[part] = (ms + clock.Elapsed.TotalMilliseconds, count + 1);
        }
    }

    public static async Task<Failure?> Run(IReadOnlyList<Step> steps, Action<string>? trace = null)
    {
        // One window serves run after run, since making it takes longer than most runs. A run that failed gets no successor.
        if (kept is null) await Timed("(set up)", () => { kept = new Session(); return Task.CompletedTask; });
        Failure? failure = null;
        try { return failure = await kept!.RunSteps(steps, trace); }
        finally
        {
            if (failure is not null || !await kept!.Reset()) await Done();
        }
    }

    private static Session? kept;

    public static async Task Done()
    {
        if (kept is not { } last) return;
        kept = null;
        await Timed("(take down)", async () => await last.DisposeAsync());
    }

    private async Task<bool> Reset()
    {
        try
        {
            Ide.DocumentDockService.CloseAll();
            Ide.ProjectManager.UnloadAllProjects();
            await Settle();
            if (window.Clipboard is { } clipboard) await clipboard.ClearAsync();
            foreach (var old in open.Where(w => !ReferenceEquals(w, window)).ToArray()) old.Close();
            log.Take();
            boxes.Clear();
            atOpen.Clear();
            ownWrites = false;
            ScriptedFileDialogs.Clear();
            Delete(folder);
            folder = Directory.CreateTempSubdirectory("hexide-steps-").FullName;
            return true;
        }
        catch (Exception) { return false; }
    }

    private static void Delete(string folder)
    {
        try { Directory.Delete(folder, true); } catch (IOException) { }
    }

    private async Task<Failure?> RunSteps(IReadOnlyList<Step> steps, Action<string>? trace)
    {
        var session = this;
        var at = -1;
        try
        {
            await Timed("(open)", session.OpenProject);
            for (at = 0; at < steps.Count; at++)
            {
                trace?.Invoke($"{at}: {steps[at]}");
                session.answer = steps[at].B;
                await Timed(steps[at].Op, async () => { await session.Do(steps[at]); await session.Settle(); });
                ScriptedFileDialogs.Clear();
                trace?.Invoke("     " + session.State());
                if (session.Check() is { } wrong) return new Failure(wrong.Kind, wrong.Detail, at);
            }
            at = steps.Count - 1;
            (string Kind, string Detail)? ended = null;
            await Timed("(at the end)", async () => ended = await session.AtTheEnd());
            return ended is { } last ? new Failure(last.Kind, last.Detail, at) : null;
        }
        catch (Exception e)
        {
            return new Failure("threw " + e.GetType().Name, e.ToString()[..Math.Min(1500, e.ToString().Length)], Math.Max(0, at));
        }
    }

    private async Task OpenProject()
    {
        File.WriteAllText(Path.Combine(folder, "Form1.frm"), Frm, Ansi);
        File.WriteAllText(Path.Combine(folder, "Module1.bas"), Bas, Ansi);
        File.WriteAllText(Path.Combine(folder, "Class1.cls"), Cls, Ansi);
        File.WriteAllText(Path.Combine(folder, "Project1.vbp"), Vbp, Ansi);
        await Finish(Ide.ProjectService.OpenProject(Path.Combine(folder, "Project1.vbp")));
        await Settle();
        if (Project is null) throw new InvalidOperationException("the project did not open: " + string.Join(" | ", boxes) + log.Text);
        foreach (var document in Ide.DocumentDockService.OpenDocuments.ToArray()) Ide.DocumentDockService.CloseDocument(document);
        await Settle();
    }

    // ── What a person does ─────────────────────────────────────────────────────────────────────

    private CodeEditorView? View => Ide.DocumentDockService.ActiveDocument is CodeEditorViewModel vm
        ? main.GetVisualDescendants().OfType<CodeEditorView>().FirstOrDefault(v => ReferenceEquals(v.DataContext, vm) && v.IsEffectivelyVisible)
        : null;

    private void Key(Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        // Straight to the window's input: the headless extension methods paint a frame before and after each key.
        input.KeyPress(key, modifiers);
        RunJobs();
        input.KeyRelease(key, modifiers);
        RunJobs();
    }

    // Ctrl+Z or its redo until the text stands still. Not until the stack is empty: after a rename an undo puts the header back
    // as an entry of its own, so there is always one more. The window is laid out every few presses, as a held key does.
    private void Repeat(CodeEditorViewModel vm, RawInputModifiers modifiers)
    {
        for (int i = 0, still = 0; i < 2000 && still < 3; i++)
        {
            var before = vm.Document.Text;
            input.KeyPress(Avalonia.Input.Key.Z, modifiers);
            still = vm.Document.Text == before ? still + 1 : 0;
            if (i % 10 == 9) RunJobs();
        }
        input.KeyRelease(Avalonia.Input.Key.Z, modifiers);
        RunJobs();
    }

    private async Task Do(Step step)
    {
        var project = Project!;
        switch (step.Op)
        {
            case "code":
                object[] members = [.. project.Forms, .. project.Modules];
                if (members[step.A % members.Length] is FormDefinition form) Ide.EditorService.EditCode(form);
                else Ide.EditorService.EditCode((ModuleDefinition)members[step.A % members.Length]);
                await Settle();
                View?.ActiveTextArea.Focus();
                return;
            case "designer":
                Ide.EditorService.EditForm(project.Forms[step.A % project.Forms.Count]);
                return;
            case "tab" when Ide.DocumentDockService.AllTabs is { Count: > 0 } tabs:
                var tab = tabs[step.A % tabs.Count];
                Ide.DocumentDockService.TryActivateAny(t => ReferenceEquals(t, tab));
                await Settle();
                View?.ActiveTextArea.Focus();
                return;
            case "close" when Ide.DocumentDockService.ActiveDocument is { } document:
                if (document is CodeEditorViewModel closed) atOpen.Remove(closed);
                Ide.DocumentDockService.CloseDocument(document);
                return;
            case "saveall":
                AnswerNewFiles();
                ownWrites = true;
                await Finish(Ide.ProjectService.SaveAllProjects(false));
                return;
            case "backup":
                Ide.ProjectService.CaptureUnsavedWork();
                return;
            case "add":
                if (step.A % 3 == 0) await Finish(Ide.ProjectService.AddNewForm(project, Ide.ProjectService.NextFreeFormName(project)));
                else
                {
                    var kind = step.A % 3 == 1 ? ModuleKind.StandardModule : ModuleKind.ClassModule;
                    await Finish(Ide.ProjectService.AddNewModule(project, Ide.ProjectService.NextFreeModuleName(project, kind), kind));
                }
                return;
            case "remove":
                if (project.Forms.Count + project.Modules.Count < 2) return;
                AnswerNewFiles();
                object[] removable = [.. project.Forms, .. project.Modules];
                var gone = removable[step.A % removable.Length];
                try { await Finish(Ide.ProjectService.RemoveDocument(gone is FormDefinition f ? DocumentIdentity.For(f) : DocumentIdentity.For((ModuleDefinition)gone))); }
                catch (OperationCanceledException) { }
                return;
            case "rename":
                await Rename(step);
                return;
            case "saveas":
                object[] all = [.. project.Forms, .. project.Modules];
                var member = all[step.A % all.Length];
                ScriptedFileDialogs.Clear();
                ScriptedFileDialogs.AnswerNextWith(Path.Combine(folder, "Copy" + step.B % 5 + Path.GetExtension(member is FormDefinition ? "a.frm" : ((ModuleDefinition)member).Kind == ModuleKind.ClassModule ? "a.cls" : "a.bas")));
                if (member is FormDefinition formAs) await Finish(Ide.ProjectService.SaveForm(formAs, true));
                else await Finish(Ide.ProjectService.SaveModule((ModuleDefinition)member, true));
                return;
            case "reopen":
                var file = project.AbsolutePath!;
                AnswerNewFiles();
                try { await Finish(Ide.ProjectService.UnloadAllProjects()); }
                catch (OperationCanceledException) { return; }
                await Settle();
                await Finish(Ide.ProjectService.OpenProject(file));
                return;
            case "property" or "tag" when Ide.DocumentDockService.ActiveDocument is FormEditViewModel designer:
                designer.SelectedComponent = designer.AllComponents[step.A % designer.AllComponents.Count];
                await Settle();
                var row = Row(step.Op == "tag" ? HexIDE.Runtime.Components.VBProperties.TagProperty : HexIDE.Runtime.Components.VBProperties.CaptionProperty);
                if (row is not null) row.Value = "Caption " + step.B % 7;
                ownWrites = true;
                return;
            case "undo" or "redo" when Ide.DocumentDockService.ActiveDocument is FormEditViewModel shown:
                main.GetVisualDescendants().OfType<FormEditView>().FirstOrDefault(v => ReferenceEquals(v.DataContext, shown))?.FindControl<Control>("FormContainer")?.Focus();
                Key(Avalonia.Input.Key.Z, step.Op == "undo" ? RawInputModifiers.Control : RawInputModifiers.Control | RawInputModifiers.Shift);
                ownWrites = true;
                return;
        }

        if (step.Op == "save")
        {
            ownWrites = true;
            if (Ide.DocumentDockService.ActiveDocument?.OpenDocument is { } saved && !IsOnDisk(saved.Form, saved.Module))
                ScriptedFileDialogs.AnswerNextWith(NewPath(saved.Form, saved.Module));
            Key(Avalonia.Input.Key.S, RawInputModifiers.Control);
            return;
        }
        if (View is not { } view) return;
        var area = view.ActiveTextArea;
        if (!area.IsFocused) area.Focus();
        var vm = (CodeEditorViewModel)view.DataContext!;
        switch (step.Op)
        {
            case "caret":
                // Anywhere in the code, as a click puts it.
                var first = vm.BufferPrefixLength;
                area.ClearSelection();
                area.Caret.Offset = first + (vm.Document.TextLength - first) * (step.A % 1000) / 999;
                if (step.B % 3 == 0) Key(step.B % 2 == 0 ? Avalonia.Input.Key.End : Avalonia.Input.Key.Home);
                break;
            case "type":
                foreach (var c in Step.Texts[step.A % Step.Texts.Length]) { input.TextInput(c.ToString()); RunJobs(); }
                break;
            case "enter": Key(Avalonia.Input.Key.Enter); break;
            case "backspace": for (var i = 0; i <= step.A % 4; i++) Key(Avalonia.Input.Key.Back); break;
            case "delete": for (var i = 0; i <= step.A % 4; i++) Key(Avalonia.Input.Key.Delete); break;
            case "tabkey": Key(Avalonia.Input.Key.Tab); break;
            case "outdent": Key(Avalonia.Input.Key.Tab, RawInputModifiers.Shift); break;
            case "select":
                var toKey = new[] { Avalonia.Input.Key.Down, Avalonia.Input.Key.Up, Avalonia.Input.Key.Right, Avalonia.Input.Key.Left, Avalonia.Input.Key.End }[step.B % 5];
                for (var i = 0; i <= step.A % 5; i++) Key(toKey, RawInputModifiers.Shift);
                break;
            case "selectall": Key(Avalonia.Input.Key.A, RawInputModifiers.Control); break;
            case "copy": Key(Avalonia.Input.Key.C, RawInputModifiers.Control); break;
            case "cut": Key(Avalonia.Input.Key.X, RawInputModifiers.Control); break;
            case "paste": Key(Avalonia.Input.Key.V, RawInputModifiers.Control); break;
            case "deleteline": Key(Avalonia.Input.Key.Y, RawInputModifiers.Control); break;
            case "undo": for (var i = 0; i <= step.A % 3; i++) Key(Avalonia.Input.Key.Z, RawInputModifiers.Control); break;
            case "redo": for (var i = 0; i <= step.A % 3; i++) Key(Avalonia.Input.Key.Z, RawInputModifiers.Control | RawInputModifiers.Shift); break;
            case "split": view.ToggleSplit(); break;
        }
    }

    private static bool IsOnDisk(FormDefinition? form, ModuleDefinition? module) => (module?.AbsolutePath ?? form?.AbsolutePath) is not null;

    private string NewPath(FormDefinition? form, ModuleDefinition? module) => Path.Combine(folder,
        (module?.Name ?? form!.Name) + (module is null ? ".frm" : module.Kind == ModuleKind.ClassModule ? ".cls" : ".bas"));

    // A file never saved asks for its place: the name it offers, in the project's folder, forms first as a save asks.
    private void AnswerNewFiles()
    {
        ScriptedFileDialogs.Clear();
        foreach (var form in Project!.Forms.Where(f => f.AbsolutePath is null)) ScriptedFileDialogs.AnswerNextWith(NewPath(form, null));
        foreach (var module in Project!.Modules.Where(m => m.AbsolutePath is null)) ScriptedFileDialogs.AnswerNextWith(NewPath(null, module));
    }

    // In the Properties window, as a person does: the (Name) row of what the active tab shows.
    private async Task Rename(Step step)
    {
        ownWrites = true;
        if (Ide.DocumentDockService.ActiveDocument is FormEditViewModel designer) designer.SelectedComponent = designer.AllComponents[0];
        await Settle();
        if (Row(HexIDE.Runtime.Components.VBProperties.NameProperty) is { } row) row.Value = "Name" + step.B % 6;
    }

    private PropertyViewModel? Row(object property) => Ide.Root.Properties.Properties.OfType<PropertyViewModel>()
        .FirstOrDefault(p => ReferenceEquals(p.PropertyClass, property));

    // ── What must always hold ──────────────────────────────────────────────────────────────────

    private IEnumerable<CodeEditorViewModel> Codes => Ide.DocumentDockService.OpenDocuments.OfType<CodeEditorViewModel>();

    private static string? PathOf(CodeEditorViewModel vm) => vm.ModuleDefinition?.AbsolutePath ?? vm.FormDefinition?.AbsolutePath;

    private (string Kind, string Detail)? Check()
    {
        if (log.Take() is { } logged) return ("logged", logged);
        foreach (var vm in Codes)
        {
            if (!atOpen.ContainsKey(vm)) atOpen[vm] = vm.BufferBody;
            if (PathOf(vm) is not { } path) continue;
            var file = File.ReadAllText(path, Ansi);
            var same = vm.Document.Text == file;
            // Only the lines above the code: a rename or a designer change, which the window shows but nobody typed there.
            if (!vm.IsModified && !same && file.EndsWith(vm.BufferBody, StringComparison.Ordinal))
            {
                if (!Known.Contains("header")) return ("not marked, and only the header differs from its file", $"{vm.Title}: {Difference(vm.Document.Text, file)}");
                continue;
            }
            // The backup's tick, every five seconds, is what takes a mark off again once the text is back.
            if (vm.IsModified && same) Ide.ProjectService.CaptureUnsavedWork();
            if (vm.IsModified == same)
                return (same ? "marked but the same as its file" : "not marked but different from its file",
                    $"{vm.Title}: {Difference(vm.Document.Text, file)}");
        }
        return null;
    }

    private async Task<(string Kind, string Detail)?> AtTheEnd()
    {
        // The crash backup holds what isn't saved.
        var backup = Ide.ProjectService.CaptureUnsavedWork().SelectMany(p => p.Documents).ToList();
        foreach (var vm in Codes.Where(v => v.IsModified))
        {
            var name = vm.ModuleDefinition?.Name ?? vm.FormDefinition!.Name;
            var kept = backup.FirstOrDefault(d => d.Name == name)?.Content?.Text;
            if (kept != vm.Document.Text) return ("the backup differs from the window", $"{vm.Title}: {Difference(kept ?? "(nothing)", vm.Document.Text)}");
        }

        // Undoing everything gives the code from when the window opened, and redoing it all gives the end back.
        foreach (var vm in Codes.ToArray())
        {
            Ide.DocumentDockService.TryActivateAny(t => ReferenceEquals(t, vm));
            await Settle();
            if (View is not { } view) continue;
            view.ActiveTextArea.Focus();
            var (before, body) = (vm.Document.Text, vm.BufferBody);
            Repeat(vm, RawInputModifiers.Control);
            await Settle();
            if (vm.BufferBody != atOpen[vm]) return ("undoing everything differs from the start", $"{vm.Title}: {Difference(vm.BufferBody, atOpen[vm])}");
            var redone = vm.Document.UndoStack.CanRedo;
            Repeat(vm, RawInputModifiers.Control | RawInputModifiers.Shift);
            await Settle();
            if (redone && !ownWrites && vm.BufferBody != body) return ("redoing everything differs from the end", $"{vm.Title}: {Difference(vm.BufferBody, body)}");
            if (redone && Check() is { } wrong) return (wrong.Kind + ", after undoing and redoing everything", wrong.Detail);
            if (redone && !vm.Document.Text.StartsWith(before[..Math.Min(vm.BufferPrefixLength, before.Length)], StringComparison.Ordinal))
                return ("the header changed after undo and redo", vm.Title);
        }

        // What's saved and opened again is what was on the screen.
        AnswerNewFiles();
        await Finish(Ide.ProjectService.SaveAllProjects(false));
        await Settle();
        if (Check() is { } unsaved) return (unsaved.Kind + ", after saving everything", unsaved.Detail);
        var shown = Codes.ToDictionary(v => PathOf(v)!, v => v.Document.Text);
        foreach (var (path, text) in shown)
            if (File.ReadAllText(path, Ansi) != text) return ("the saved file differs from the window", Path.GetFileName(path) + ": " + Difference(File.ReadAllText(path, Ansi), text));
        string Members() => string.Join(", ", Project!.Forms.Select(f => $"{f.Name}={Path.GetFileName(f.AbsolutePath)}")
            .Concat(Project!.Modules.Select(m => $"{m.Name}={Path.GetFileName(m.AbsolutePath)}")).Order());
        var members = Members();
        var projectFile = Project!.AbsolutePath!;
        await Finish(Ide.ProjectService.UnloadAllProjects());
        await Settle();
        await Finish(Ide.ProjectService.OpenProject(projectFile));
        await Settle();
        if (Project is null) return ("the project did not open again", string.Join(" | ", boxes));
        if (Members() != members) return ("opened again its files differ", $"[{Members()}] where [{members}] was expected; boxes: {string.Join(" | ", boxes)}");
        foreach (var form in Project!.Forms) Ide.EditorService.EditCode(form);
        foreach (var module in Project!.Modules) Ide.EditorService.EditCode(module);
        await Settle();
        foreach (var vm in Codes)
            if (shown.TryGetValue(PathOf(vm)!, out var text) && vm.Document.Text != text)
                return ("opened again it differs from what was on the screen", $"{vm.Title}: {Difference(vm.Document.Text, text)}");
        return Check();
    }

    // For a replay: the tab in front, each tab's mark, and what has been asked so far.
    private string State() => $"front {Ide.DocumentDockService.ActiveDocument?.Title}; tabs " + string.Join(", ", Ide.DocumentDockService.OpenDocuments
        .Select(d => d.Title + (d.IsModified ? "*" : ""))) + $"; Caption/Tag rows {Row(HexIDE.Runtime.Components.VBProperties.CaptionProperty)?.Value}/"
        + $"{Row(HexIDE.Runtime.Components.VBProperties.TagProperty)?.Value}; focus {window.FocusManager?.GetFocusedElement()?.GetType().Name}; asked {boxes.Count} {boxes.LastOrDefault()}";

    private static string Difference(string now, string expected)
    {
        var at = 0;
        while (at < now.Length && at < expected.Length && now[at] == expected[at]) at++;
        string Around(string s) => (at > 20 ? "..." : "") + s[Math.Max(0, Math.Min(s.Length, at) - 20)..Math.Min(s.Length, at + 60)].Replace("\r", "\\r").Replace("\n", "\\n");
        return $"at {at} (lengths {now.Length} and {expected.Length}): [{Around(now)}] where [{Around(expected)}] was expected";
    }

    // ── Waiting, and answering what asks ───────────────────────────────────────────────────────

    private async Task Finish(Task task)
    {
        var clock = Stopwatch.StartNew();
        while (!task.IsCompleted)
        {
            await Settle();
            if (task.IsCompleted) break;
            await Task.Delay(1);
            if (clock.Elapsed.TotalSeconds > 15) throw new TimeoutException("still waiting; open windows: " + Windows());
        }
        await task;
    }

    private string Windows() => string.Join(" | ", open.Where(w => !ReferenceEquals(w, window)).Select(w => $"{w.Title}: {w.Content}"));

    /// <summary>The headless window's own input, whose interface is private: its extension methods paint a frame around every key.</summary>
    private sealed class Input(Window window)
    {
        private readonly Action<Key, RawInputModifiers, PhysicalKey, string?> press = Of<Action<Key, RawInputModifiers, PhysicalKey, string?>>(window, "KeyPress");
        private readonly Action<Key, RawInputModifiers, PhysicalKey, string?> release = Of<Action<Key, RawInputModifiers, PhysicalKey, string?>>(window, "KeyRelease");
        private readonly Action<string> text = Of<Action<string>>(window, "TextInput");

        private static T Of<T>(Window window, string name) where T : Delegate
        {
            var type = typeof(HeadlessWindowExtensions).Assembly.GetTypes().Single(t => t.Name == "IHeadlessWindow");
            return type.GetMethod(name)!.CreateDelegate<T>(window.PlatformImpl);
        }

        public void KeyPress(Key key, RawInputModifiers modifiers) => press(key, modifiers, PhysicalKey.None, null);
        public void KeyRelease(Key key, RawInputModifiers modifiers) => release(key, modifiers, PhysicalKey.None, null);
        public void TextInput(string typed) => text(typed);
    }

    private static void RunJobs()
    {
        var context = ExecutionContext.Capture();
        try { Dispatcher.UIThread.RunJobs(); }
        finally { if (context is not null) ExecutionContext.Restore(context); }
    }

    private async Task Settle()
    {
        for (var i = 0; i < 3; i++)
        {
            RunJobs();
            await Task.Yield();
            foreach (var box in open.Where(w => !ReferenceEquals(w, window) && w.IsVisible).ToArray())
            {
                i = 0;
                if ((box.DataContext ?? box.Content) is SaveChangesViewModel save)
                {
                    boxes.Add("save changes?");
                    if (answer % 3 == 0) save.No(); else save.Yes();
                }
                else if (box.Content is HexIDE.Dialogs.MessageBox message)
                {
                    boxes.Add(message.Text);
                    box.KeyPress(Avalonia.Input.Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                    box.KeyRelease(Avalonia.Input.Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                    if (boxes.Count > 200) throw new InvalidOperationException("a box keeps coming back: " + message.Text);
                }
                else if (box is not DialogWindow) break;
                else throw new InvalidOperationException("unexpected window: " + Windows());
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            Static.ForceCloseWithoutPrompt = true;
            Ide.DocumentDockService.CloseAll();
            Ide.ProjectManager.UnloadAllProjects();
            foreach (var w in open.AsEnumerable().Reverse().ToArray()) w.Close();
            Dispatcher.UIThread.RunJobs();
        }
        finally
        {
            Static.ForceCloseWithoutPrompt = false;
            opening.Dispose();
            closing.Dispose();
            lifetimeField.SetValue(Avalonia.Application.Current!, lifetimeBefore);
            Static.MainView = mainBefore;
            log.Dispose();
            await owned.DisposeAsync();
            layout.Dispose();
            Delete(folder);
        }
    }

    // EventBus logs what a handler throws and carries on, so "nothing threw" is read from the log.
    private sealed class LogCatcher : ILogEventSink, IDisposable
    {
        private readonly ILogger before = Log.Logger;
        private readonly List<string> caught = [];

        public LogCatcher() => Log.Logger = new LoggerConfiguration().MinimumLevel.Warning().WriteTo.Sink(this).CreateLogger();

        public void Emit(LogEvent logEvent)
        {
            var text = $"[{logEvent.Level}] {logEvent.RenderMessage()} {logEvent.Exception}";
            lock (caught) caught.Add(text[..Math.Min(1500, text.Length)]);
        }

        public string Text { get { lock (caught) return string.Join("\n", caught); } }

        public string? Take()
        {
            lock (caught)
            {
                if (caught.Count == 0) return null;
                var text = string.Join("\n", caught);
                caught.Clear();
                return text;
            }
        }

        public void Dispose() => Log.Logger = before;
    }
}
