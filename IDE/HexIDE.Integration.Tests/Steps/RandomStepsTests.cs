using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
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
using HexIDE.Recovery;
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
    internal static readonly string LogPath = Environment.GetEnvironmentVariable("STEPS_LOG") is { Length: > 0 } path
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
            // Cases are parted by a line of dashes, and each is told step by step.
            var failures = new List<string>();
            foreach (var part in File.ReadAllText(replay).Replace("\r", "").Split("---\n"))
            {
                var steps = part.Split('\n').Where(l => l.Trim().Length > 0).Select(Step.Parse).ToList();
                Note("CASE " + string.Join("; ", steps));
                var failure = await Session.Run(steps, Note);
                Note($"  => {(failure is null ? "passed" : failure.ToString())}\n");
                if (failure is not null) failures.Add(failure.Kind);
            }
            await Session.Done();
            failures.Should().BeEmpty();
            return;
        }

        // STEPS_SEEDOF names a step, as "property 640 464": which seed from here on has it.
        if (Environment.GetEnvironmentVariable("STEPS_SEEDOF") is { Length: > 0 } wanted)
        {
            // Or, as "all", the steps of the seed itself, ready for a replay.
            if (wanted == "all") { Note(string.Join(Environment.NewLine, Step.Generate(seed, length).Select(x => $"{x.Op} {x.A} {x.B}"))); return; }
            Note("seeds with it: " + string.Join(", ", Enumerable.Range(seed, 3000).Where(n => Step.Generate(n, length).Any(x => $"{x.Op} {x.A} {x.B}" == wanted))));
            return;
        }

        int runs = 0, total = 0;
        for (; clock.Elapsed.TotalSeconds < seconds; seed++, runs++)
        {
            var steps = Step.Generate(seed, length);
            total += steps.Count;
            var failure = await Session.Run(steps);
            if (runs % 5 == 4) File.WriteAllText(LogPath + ".progress", $"{runs + 1} runs, {total} steps, {clock.Elapsed.TotalSeconds:0} s");
            if (failure is null) continue;
            found[failure.Kind] = found.GetValueOrDefault(failure.Kind) + 1;
            if (found[failure.Kind] > 2) continue;
            Note($"FOUND, not cut yet, SEED {seed}: {failure}");
            var shortest = await Shorten(steps, failure, clock, seconds + 30);
            Note($"SEED {seed}: {shortest.Failure}\n  {string.Join("\n  ", shortest.Steps)}\n");
        }
        await Session.Done();
        Note($"{runs} runs, {total} steps, {clock.Elapsed.TotalSeconds:0} s, last seed {seed - 1}. " +
             (found.Count == 0 ? "Nothing failed." : string.Join("; ", found.Select(f => $"{f.Key}: {f.Value}"))));
        Note("Times: " + string.Join(", ", Session.Times.OrderByDescending(t => t.Value.Ms).Take(14)
            .Select(t => $"{t.Key} {t.Value.Ms / t.Value.Count:0} ms x{t.Value.Count}")));
        Note("Checks that had something to look at: " + string.Join(", ", Session.Seen.Select(c => $"{c.Key} {c.Value}")));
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
        ("add", 2), ("remove", 1), ("rename", 3), ("saveas", 1), ("reopen", 1), ("run", 1), ("runedit", 2), ("menu", 3), ("carried", 3), ("crash", 0), ("addfile", 0), ("race", 0), ("late", 0), ("shrink", 0), ("together", 0), ("endings", 0), ("make", 0), ("runmade", 0), ("outname", 0), ("names", 0), ("print", 0), ("hard", 0), ("strip", 0), ("pane", 3), ("replace", 3), ("procname", 4), ("replaceall", 2), ("both", 2), ("saveover", 0), ("stub", 3), ("describe", 3), ("boxselect", 3), ("pastecomment", 2), ("fold", 2), ("format", 1), ("wait", 0), ("at", 0), ("bulk", 0), ("box", 0), ("show", 0), ("outside", 0), ("tag", 0),
    ];

    /// <summary>Added to the mix with STEPS_ROOMS=1: what rebuilds the windows around the work, as areas, layout, theme and language do.</summary>
    public static readonly (string Op, int Weight)[] RoomKinds =
    [
        ("area", 8), ("moveto", 8), ("reorder", 3), ("layout", 3), ("tool", 8), ("theme", 4), ("language", 4), ("switch", 7), ("tab", 6), ("split", 3), ("pane", 3), ("code", 4), ("designer", 3),
    ];

    /// <summary>Added to the mix with STEPS_SCREEN=1: what changes which lines are on the screen, and the mouse in the code.</summary>
    public static readonly (string Op, int Weight)[] ScreenKinds =
    [
        ("wheel", 9), ("scrollto", 7), ("size", 5), ("font", 3), ("page", 6), ("codeclick", 6), ("drag", 6), ("boxdrag", 5), ("foldclick", 6), ("split", 4), ("pane", 4), ("boxselect", 6), ("fold", 3),
    ];

    /// <summary>The mix with STEPS_DEBUG=1: a program stopped, stepped and looked into, with a little editing and saving between.</summary>
    public static readonly (string Op, int Weight)[] DebugKinds =
    [
        ("go", 9), ("stepin", 10), ("stepover", 7), ("stepout", 3), ("end", 2), ("pause", 1), ("click", 3), ("mark", 9), ("cursor", 2), ("nextst", 1),
        ("imm", 12), ("watch", 9), ("unwatch", 1), ("expand", 3),
        ("code", 5), ("caret", 3), ("type", 2), ("enter", 1), ("undo", 3), ("redo", 1), ("save", 2), ("saveall", 1), ("close", 1), ("tab", 2), ("reopen", 1), ("designer", 1),
    ];

    /// <summary>What a person can do while a program runs. The mix ends the program before anything else, as HexIDE's menus would have it.</summary>
    public static readonly HashSet<string> WhileRunning = [.. DebugKinds.Select(k => k.Op).Except(["reopen", "designer", "saveall"]), .. ScreenKinds.Select(k => k.Op), .. RoomKinds.Select(k => k.Op)];

    public static readonly string[] Texts =
    [
        "x = 1", "Dim a As Long", "Private Sub Foo()", "End Sub", "' note", "\"text\"", "If a Then", "End If", "Command1.Caption = \"OK\"",
        "a", " ", ".", "(", "Function F(ByVal b As String) As Long", "End Function", "#If Win64 Then", "#End If", "Attribute x", "_", "For i = 1 To 3", "' café £5 – “quoted”",
    ];

    public static List<Step> Generate(int seed, int length)
    {
        var only = Environment.GetEnvironmentVariable("STEPS_ONLY")?.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var skip = Environment.GetEnvironmentVariable("STEPS_SKIP")?.Split(',') ?? [];
        // Changes from outside only with the watcher running, which is what hears of them.
        var all = Environment.GetEnvironmentVariable("STEPS_WATCH") == "1" ? [.. Kinds, ("outside", 3)] : Kinds;
        if (Environment.GetEnvironmentVariable("STEPS_DEBUG") == "1") all = DebugKinds;
        if (Environment.GetEnvironmentVariable("STEPS_SCREEN") == "1") all = [.. all, .. ScreenKinds];
        if (Environment.GetEnvironmentVariable("STEPS_ROOMS") == "1") all = [.. all, .. RoomKinds];
        // Everything at once, with STEPS_DEBUG=1 for its program: each area in turn, and a crash with a restore now and then.
        if (Environment.GetEnvironmentVariable("STEPS_MIX") == "1") all = [.. Kinds, .. DebugKinds, .. ScreenKinds, ("designer", 6), ("property", 6), ("both", 4), ("outside", 4), ("crash", 4), ("addfile", 3), ("race", 3), ("late", 4), ("shrink", 3), ("together", 3), ("endings", 2), ("make", 4), ("print", 3), ("strip", 2), ("reopen", 2), ("saveall", 3)];
        var kinds = all.Where(k => !skip.Contains(k.Op)).Where(k => only is null ? k.Weight > 0 : only.Contains(k.Op)).Select(k => (k.Op, Weight: Math.Max(1, k.Weight))).ToArray();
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

    public override string ToString() => $"{Op} {A} {B}" + (Op == "type" && A >= 0 ? $"   ({Texts[A % Texts.Length]})" : "");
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

    private const string Ctl =
        "VERSION 5.00\r\nBegin VB.UserControl UserControl1 \r\n   ClientHeight    =   3600\r\n   ClientLeft      =   0\r\n   ClientTop       =   0\r\n   ClientWidth     =   4800\r\n   ScaleHeight     =   3600\r\n   ScaleWidth      =   4800\r\n   Begin VB.CommandButton Command1 \r\n      Caption         =   \"Command1\"\r\n      Height          =   495\r\n      Left            =   1200\r\n      TabIndex        =   0\r\n      Top             =   960\r\n      Width           =   1215\r\n   End\r\nEnd\r\nAttribute VB_Name = \"UserControl1\"\r\nAttribute VB_GlobalNameSpace = False\r\nAttribute VB_Creatable = True\r\nAttribute VB_PredeclaredId = False\r\nAttribute VB_Exposed = False\r\nOption Explicit\r\n\r\nPrivate Sub Command1_Click()\r\n    Command1.Caption = \"x\"\r\nEnd Sub\r\n";

    /// <summary>With STEPS_LONG=1, more members than a window shows, every other one of a class with attribute lines.</summary>
    private static string Longer(bool attributes) => Environment.GetEnvironmentVariable("STEPS_LONG") != "1" ? "" : string.Concat(Enumerable.Range(1, 30).Select(i =>
        $"\r\nPublic Sub Member{i}(ByVal n As Long)\r\n" + (attributes && i % 2 == 0 ? $"Attribute Member{i}.VB_Description = \"Number {i}\"\r\n" : "") + $"    If n > {i} Then\r\n        n = n - 1\r\n    End If\r\nEnd Sub\r\n"));

    /// <summary>STEPS_DEBUG=1 uses a program worth stopping: loops, calls, recursion, and a variable of most kinds.</summary>
    private static readonly bool Debug = Environment.GetEnvironmentVariable("STEPS_DEBUG") == "1";

    private static readonly string DebugFrm = Frm[..Frm.IndexOf("Option Explicit", StringComparison.Ordinal)] +
        "Option Explicit\r\n\r\nPrivate mCount As Integer\r\n\r\nPrivate Sub Form_Load()\r\n    Dim i As Long, sum As Double\r\n    For i = 1 To 3\r\n" +
        "        sum = sum + Work(i, \"n\" & i)\r\n        Debug.Print \"P:\"; i; sum\r\n    Next i\r\n    mCount = mCount + 1\r\n    Debug.Print \"P:done\"; Total; mCount\r\nEnd Sub\r\n\r\n" +
        "Private Sub Command1_Click()\r\n    Dim n As Long\r\n    n = Work(2, \"click\")\r\n    mCount = mCount + 1\r\n    Debug.Print \"P:click\"; n; mCount\r\nEnd Sub\r\n";

    private const string DebugBas =
        "Attribute VB_Name = \"Module1\"\r\nOption Explicit\r\n\r\nPublic Total As Long\r\n\r\nPublic Type Pair\r\n    A As Integer\r\n    B As String\r\nEnd Type\r\n\r\n" +
        "Public Function Work(ByVal n As Long, ByVal s As String) As Double\r\n    Dim small As Integer, big As Double, flag As Boolean, d As Date, v As Variant, c As Currency\r\n" +
        "    Dim arr(1 To 3) As Long, p As Pair, col As New Collection, obj As Class1, sng As Single, by As Byte, e As Variant\r\n" +
        "    small = n * 2\r\n    big = n / 3\r\n    flag = (n > 1)\r\n    d = #1/2/2020#\r\n    v = s\r\n    c = 12.5\r\n    sng = 0.1\r\n    by = 200\r\n    arr(2) = n\r\n" +
        "    p.A = small\r\n    p.B = s & \"-b\"\r\n    col.Add s, \"k\" & n\r\n    Set obj = New Class1\r\n    obj.Clear\r\n    Total = Total + n\r\n    If n = 2 Then small = small + 1\r\n" +
        "    Select Case n\r\n        Case 1: v = 1.5\r\n        Case 2: v = Empty\r\n        Case Else: v = Null\r\n    End Select\r\n" +
        "    On Error Resume Next\r\n    big = big / (n - 1)\r\n    If Err.Number <> 0 Then e = Err.Number: Err.Clear\r\n    On Error GoTo 0\r\n" +
        "    Do While small > 3\r\n        small = small - 1\r\n    Loop\r\n    Work = big + Len(s) + Deep(n) + arr(2)\r\nEnd Function\r\n\r\n" +
        "Private Function Deep(ByVal n As Long) As Long\r\n    If n <= 0 Then Exit Function\r\n    Deep = 1 + Deep(n - 1)\r\nEnd Function\r\n";

    private const string Vbp =
        "Type=Exe\r\nForm=Form1.frm\r\nModule=Module1; Module1.bas\r\nClass=Class1; Class1.cls\r\nUserControl=UserControl1.ctl\r\nStartup=\"Form1\"\r\nName=\"Project1\"\r\n";

    private readonly RealComposition owned = Compose();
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
    private int waited;
    // Each file's code as the step began: one step can open a file and change it, as Replace All does.
    private readonly Dictionary<object, string> codeBefore = [];
    // What a step itself found wrong.
    private (string Kind, string Detail)? wrong;

    /// <summary>Faults already reported, which a run steps around: STEPS_KNOWN, a comma list.</summary>
    private static readonly string[] Known = (Environment.GetEnvironmentVariable("STEPS_KNOWN") ?? "").Split(',');

    private static RealComposition Compose()
    {
        var made = new RealComposition();
        // What makes a program of a project, as the provider registers it.
        var host = new HexIDE.Addins.AddinOwnedHost(made.Composition.HexIdeHost, null!, HexIDE.Desktop.BasicProviderComposition.Origin);
        var maker = new HexIDE.Runtime.Making.Vb6ProjectMaker();
        made.Composition.ContributedProjects.Makers.Register(maker, HexIDE.Runtime.Making.Vb6ProjectMaker.Vb6ProjectTypeId, HexIDE.Desktop.BasicProviderComposition.Origin);
        host.RegisterToolchain(HexIDE.Runtime.Making.Vb6ProjectMaker.Vb6ProjectTypeId, new HexIDE.Runtime.Making.RunnerToolchain(maker));
        return made;
    }

    private DISetup Ide => owned.Composition;
    /// <summary>STEPS_SHARED=1 opens a group of two projects that both hold Module1.bas, so two windows can show one file.</summary>
    /// <summary>STEPS_CASE=1, where the file system tells upper case from lower: a second module in module1.bas beside Module1.bas.</summary>
    private static readonly bool TwoCases = Environment.GetEnvironmentVariable("STEPS_CASE") == "1" && !OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS();
    private static readonly bool Shared = Environment.GetEnvironmentVariable("STEPS_SHARED") == "1";
    // Somebody answered No to bringing the other copy up to date, or chose which copy to keep, after which the copies may differ.
    private bool copiesMayDiffer;
    // Files whose change from outside was declined, as they were then.
    private readonly Dictionary<string, string> declined = [];

    private IReadOnlyList<ProjectDefinition> Projects => Ide.ProjectManager.LoadedProjects;
    private ProjectDefinition? Project => Ide.ProjectManager.LoadedProjects.FirstOrDefault();

    /// <summary>
    /// STEPS_KEEP names a folder that outlives the process: the project in it, and the profile with its crash backups, taken by the
    /// real timer. A process killed over it can be followed by another that opens the project and restores.
    /// </summary>
    private static readonly string? Keep = Environment.GetEnvironmentVariable("STEPS_KEEP") is { Length: > 0 } keep ? keep : null;

    private Session()
    {
        if (Keep is not null)
        {
            folder = Directory.CreateDirectory(Path.Combine(Keep, "project")).FullName;
            Ide.Recovery.Start();
        }
        // The watcher runs in the IDE from the start, so the IDE's own saves pass it here too.
        if (Environment.GetEnvironmentVariable("STEPS_WATCH") == "1" || Environment.GetEnvironmentVariable("STEPS_MIX") == "1") _ = Ide.FileWatcherService;
        // The language server as App starts it: with it come completion lists, formatting and its edits.
        if (Server)
        {
            _ = Ide.LanguageServerMessages;
            _ = Ide.LspWorkspace;
            _ = Ide.LspClient.StartAsync();
        }
        opening = Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) => open.Add(w));
        closing = Window.WindowClosedEvent.AddClassHandler<Window>((w, _) => open.Remove(w));
        var root = layout.Root(owned);
        // Small, because every frame it paints costs time and nothing here reads one.
        window = ToolbarAutomationNameTests.ShowMainView(new Window { Width = 900, Height = int.TryParse(Environment.GetEnvironmentVariable("STEPS_HEIGHT"), out var height) ? height : 420 });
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
            if (Ide.ProjectRunnerService.RunningProject is not null) { Ide.ProjectRunnerService.EndProject(); await Flow(); }
            Ide.Root.Watches.Service.Clear();
            Ide.BreakpointService.ClearAll();
            Ide.Root.Immediate.Document.Text = "";
            Ide.DocumentDockService.CloseAll();
            Ide.ProjectManager.UnloadAllProjects();
            await Settle();
            if (Environment.GetEnvironmentVariable("STEPS_ROOMS") == "1")
            {
                Ide.ThemeService.Apply("Classic");
                Ide.LocalizationService.Apply("en");
                Ide.Root.ResetWindowLayout();
                await Settle();
            }
            if (window.Clipboard is { } clipboard) await clipboard.ClearAsync();
            foreach (var old in open.Where(w => !ReferenceEquals(w, window)).ToArray()) old.Close();
            log.Take();
            boxes.Clear();
            atOpen.Clear();
            ownWrites = copiesMayDiffer = false;
            crashed = null;
            waited = 0;
            wrong = null;
            ScriptedFileDialogs.Clear();
            Delete(folder);
            folder = Directory.CreateTempSubdirectory("hexide-steps-").FullName;
            return true;
        }
        catch (Exception) { return false; }
    }

    private static void Delete(string folder)
    {
        if (Keep is not null) return;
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
                File.WriteAllText(RandomStepsTests.LogPath + ".now", $"step {at} of: {string.Join("; ", steps)}");
                await Timed(steps[at].Op, async () => { await session.Do(steps[at]); await session.Settle(); });
                ScriptedFileDialogs.Clear();
                trace?.Invoke("     " + session.State());
                if (session.Check() is { } found) return new Failure(found.Kind, found.Detail, at);
                if (Debug && await session.DebugCheck() is { } stopped) return new Failure(stopped.Kind, stopped.Detail, at);
            }
            at = steps.Count - 1;
            (string Kind, string Detail)? ended = null;
            if (Environment.GetEnvironmentVariable("STEPS_NOEND") == "1") return null; // Only the steps, for comparing two builds.
            await Timed("(at the end)", async () => ended = await session.AtTheEnd());
            return ended is { } last ? new Failure(last.Kind, last.Detail, at) : null;
        }
        catch (Exception e)
        {
            return new Failure("threw " + e.GetType().Name, e.ToString()[..Math.Min(9000, e.ToString().Length)], Math.Max(0, at));
        }
    }

    private static readonly bool Server = Environment.GetEnvironmentVariable("STEPS_SERVER") == "1";

    /// <summary>STEPS_NEW=1 starts from a new project that has never been saved.</summary>
    private static readonly bool New = Environment.GetEnvironmentVariable("STEPS_NEW") == "1";

    private async Task OpenProject()
    {
        if (New)
        {
            await Finish(Ide.ProjectService.CreateNewProject(Vb6ProjectType.StandardExe));
            await Settle();
            foreach (var shown in Ide.DocumentDockService.OpenDocuments.ToArray()) Ide.DocumentDockService.CloseDocument(shown);
            await Settle();
            return;
        }
        if (Keep is not null && File.Exists(Path.Combine(folder, "Project1.vbp")))
        {
            _ = Ide.RecoveryOffers;
            await Finish(Ide.ProjectService.OpenProject(Path.Combine(folder, "Project1.vbp")));
            for (var i = 0; i < 5; i++) await Settle();
            File.AppendAllText(RandomStepsTests.LogPath, "opened again; asked: " + string.Join(" | ", boxes) + "\n");
            return;
        }
        File.WriteAllText(Path.Combine(folder, "Form1.frm"), Debug ? DebugFrm : Frm + Longer(false), Ansi);
        File.WriteAllText(Path.Combine(folder, "Module1.bas"), Debug ? DebugBas : Bas, Ansi);
        File.WriteAllText(Path.Combine(folder, "Class1.cls"), Cls + Longer(true), Ansi);
        File.WriteAllText(Path.Combine(folder, "UserControl1.ctl"), Ctl, Ansi);
        File.WriteAllText(Path.Combine(folder, "Project1.vbp"), Vbp, Ansi);
        if (TwoCases)
        {
            File.WriteAllText(Path.Combine(folder, "module1.bas"), "Attribute VB_Name = \"Twin\"\r\nOption Explicit\r\n\r\nPublic Sub TwinSub()\r\n    ' the lower-case one\r\nEnd Sub\r\n", Ansi);
            File.WriteAllText(Path.Combine(folder, "Project1.vbp"), Vbp.Replace("Class=Class1", "Module=Twin; module1.bas\r\nClass=Class1"), Ansi);
        }
        if (Shared)
        {
            File.WriteAllText(Path.Combine(folder, "Project2.vbp"), "Type=Exe\r\nModule=Module1; Module1.bas\r\nStartup=\"Sub Main\"\r\nName=\"Project2\"\r\n", Ansi);
            File.WriteAllText(Path.Combine(folder, "Group1.vbg"), "VBGROUP 5.0\r\nStartupProject=Project1.vbp\r\nProject=Project2.vbp\r\n", Ansi);
        }
        await Finish(Ide.ProjectService.OpenProject(Path.Combine(folder, Shared ? "Group1.vbg" : "Project1.vbp")));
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
            RunJobs(); // As with real keys, the window is laid out between two of them (#8684).
        }
        input.KeyRelease(Avalonia.Input.Key.Z, modifiers);
        RunJobs();
    }

    private async Task Do(Step step)
    {
        codeBefore.Clear();
        foreach (var form in Projects.SelectMany(p => p.Forms)) codeBefore[form] = form.Code;
        foreach (var module in Projects.SelectMany(p => p.Modules)) codeBefore[module] = module.Code;
        var project = Projects[step.B / 7 % Projects.Count];
        if (Debug && Ide.ProjectRunnerService.RunningProject is not null && !Step.WhileRunning.Contains(step.Op)) { Ide.ProjectRunnerService.EndProject(); await Flow(); }
        switch (step.Op)
        {
            case "code":
                object[] members = [.. project.Forms, .. project.Modules];
                if (members[step.A % members.Length] is FormDefinition shownForm) Ide.EditorService.EditCode(shownForm);
                else Ide.EditorService.EditCode((ModuleDefinition)members[step.A % members.Length]);
                await Settle();
                View?.ActiveTextArea.Focus();
                return;
            case "designer":
                var designed = project.Forms.Concat(project.Modules.Select(m => m.FormPart).OfType<FormDefinition>()).ToArray();
                if (designed.Length > 0) Ide.EditorService.EditForm(designed[step.A % designed.Length]);
                return;
            case "both":
                var halves = project.Forms.Concat(project.Modules.Select(m => m.FormPart).OfType<FormDefinition>()).ToArray();
                if (halves.Length == 0) return;
                var half = halves[step.A % halves.Length];
                if (project.Modules.FirstOrDefault(m => m.FormPart == half) is { } owner) Ide.EditorService.EditCode(owner); else Ide.EditorService.EditCode(half);
                await Settle();
                View?.ActiveTextArea.Focus();
                input.TextInput("'");
                await Settle();
                Ide.EditorService.EditForm(half);
                await Settle();
                if (Ide.DocumentDockService.ActiveDocument is FormEditViewModel design)
                {
                    design.SelectedComponent = design.AllComponents[step.B % design.AllComponents.Count];
                    await Settle();
                    if (Row(HexIDE.Runtime.Components.VBProperties.CaptionProperty) is { } caption) caption.Value = "Both " + step.B % 7;
                }
                ownWrites = true;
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
            case "area":
                // A tab dropped on an edge: a new area with that tab in it.
                if (Ide.DocumentDockService.AllTabs is not { Count: > 1 } inTabs || Areas.Length > 3) return;
                var mover = inTabs[step.A % inTabs.Count];
                if (mover.Owner is not Dock.Model.Controls.IDocumentDock from || from.VisibleDockables is not { Count: > 1 }) return;
                var made = Factory.CreateDocumentDock();
                made.VisibleDockables = Factory.CreateList<Dock.Model.Core.IDockable>();
                Factory.MoveDockable(from, made, mover, null);
                Factory.SplitToDock(from, made, (new[] { Dock.Model.Core.DockOperation.Left, Dock.Model.Core.DockOperation.Right, Dock.Model.Core.DockOperation.Top, Dock.Model.Core.DockOperation.Bottom })[step.B % 4]);
                Factory.SetActiveDockable(mover);
                Factory.SetFocusedDockable(made, mover);
                Looked("a tab in an area of its own", true);
                return;
            case "moveto":
                // A tab dropped among those of another area.
                if (Areas is not { Length: > 1 } areas || Ide.DocumentDockService.AllTabs is not { Count: > 0 } movable) return;
                var goer = movable[step.A % movable.Count];
                if (goer.Owner is not Dock.Model.Core.IDock leaves) return;
                var into = areas.Where(a => !ReferenceEquals(a, leaves)).ElementAt(step.B % (areas.Length - 1));
                Factory.MoveDockable(leaves, into, goer, step.B % 2 == 0 ? into.VisibleDockables?.LastOrDefault() : null);
                Factory.SetActiveDockable(goer);
                Factory.SetFocusedDockable(into, goer);
                Looked("a tab moved to another area", true);
                return;
            case "reorder":
                if (Areas.FirstOrDefault(a => a.VisibleDockables is { Count: > 1 }) is not { VisibleDockables: { } strip }) return;
                if (strip[step.A % strip.Count] is var one1 && strip[step.B % strip.Count] is var two && !ReferenceEquals(one1, two)) Factory.MoveDockable((Dock.Model.Core.IDock)one1.Owner!, one1, two);
                return;
            case "layout":
                // With more than one area the other areas' tabs vanish (#8704).
                if (!Known.Contains("areas") || Areas.Length < 2) Ide.Root.ResetWindowLayout();
                return;
            case "tool":
                Ide.Root.SetToolWindowVisible((new[] { "Toolbox", "Properties", "ProjectGroup", "FormLayout", "Immediate", "Locals", "Watches", "CallStack" })[step.A % 8], step.B % 2 == 0);
                return;
            case "theme": Ide.ThemeService.Apply((new[] { "Classic", "Dark", "Abyss", "HighContrastDark", "Classic 95" })[step.A % 5]); return;
            case "language": Ide.LocalizationService.Apply((new[] { "en", "ar", "en-GB", "ja", "de" })[step.A % 5]); return;
            case "switch":
                var settings = Ide.SettingsService;
                switch (step.A % 9)
                {
                    case 0: settings.IsMinimapVisible = !settings.IsMinimapVisible; break;
                    case 1: settings.ShowInlayHints = !settings.ShowInlayHints; break;
                    case 2: settings.ShowInlineValues = !settings.ShowInlineValues; break;
                    case 3: settings.ShowCodeLenses = !settings.ShowCodeLenses; break;
                    case 4: settings.ColorBracketsByDepth = !settings.ColorBracketsByDepth; break;
                    case 5: settings.ShowIndentGuides = !settings.ShowIndentGuides; break;
                    case 6: settings.IsStickyScrollEnabled = !settings.IsStickyScrollEnabled; break;
                    case 7: settings.TabWidth = 2 + step.B % 7; break;
                    default: settings.AutoIndent = !settings.AutoIndent; break;
                }
                return;
            case "saveall":
                AnswerNewFiles();
                ownWrites = true;
                try { await Finish(Ide.ProjectService.SaveAllProjects(false)); }
                catch (OperationCanceledException) { } // The answer was to leave it.
                return;
            case "headers":
                // For a replay: which lines of a form's file its window doesn't show, and its breakpoints.
                foreach (var f1 in project.Forms.Where(f => f.AbsolutePath is not null))
                {
                    var disk = File.ReadAllText(f1.AbsolutePath!, Ansi).Split((char)10).Select(l => l.TrimEnd()).ToArray();
                    var seen1 = (Codes.FirstOrDefault(c => c.FormDefinition == f1)?.Document.Text ?? "").Split((char)10).Select(l => l.TrimEnd()).ToArray();
                    File.AppendAllText(RandomStepsTests.LogPath, $"HEADER {f1.Name}: on disk only [{string.Join(" | ", disk.Except(seen1))}], in the window only [{string.Join(" | ", seen1.Except(disk))}], lines {disk.Length}/{seen1.Length}, breakpoints {string.Join(" ", Ide.BreakpointService.All().Select(b => b.Key.Name + ":" + string.Join(",", b.Value.Select(l => l + "=" + (b.Key.Name == f1.Name ? seen1.ElementAtOrDefault(l - 1)?.Trim() : "?")))))}" + (char)10);
                }
                return;
            case "cat":
                // For a replay: the end of every member's file, and of its text in HexIDE.
                foreach (var shown1 in Codes) File.AppendAllText(RandomStepsTests.LogPath, $"WINDOW {shown1.Title}: ...{Tail(shown1.Document.Text)}\n");
                foreach (var m1 in project.Modules) File.AppendAllText(RandomStepsTests.LogPath, $"MODEL {m1.Name}: ...{Tail(m1.Code)}\n");
                foreach (var f1 in Directory.GetFiles(folder, "*.*").Where(f => Path.GetExtension(f) is ".cls" or ".bas")) File.AppendAllText(RandomStepsTests.LogPath, $"FILE {Path.GetFileName(f1)}: ...{Tail(File.ReadAllText(f1, Ansi))}\n");
                return;
            case "backup":
                Ide.ProjectService.CaptureUnsavedWork();
                return;
            case "add" when !Shared:
                if (step.A % 7 == 6) await Finish(Ide.ProjectService.AddNewUserControl(project, Ide.ProjectService.NextFreeModuleName(project, ModuleKind.UserControl)));
                else if (step.A % 3 == 0) await Finish(Ide.ProjectService.AddNewForm(project, Ide.ProjectService.NextFreeFormName(project)));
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
            case "run":
                // Started and stopped again with nothing done in between: a code window must be as it was.
                Ide.ProjectRunnerService.RunProject(project);
                for (var i = 0; i < 5; i++) await Settle();
                if (Ide.ProjectRunnerService.RunningProject is not null) Ide.ProjectRunnerService.EndProject();
                for (var i = 0; i < 5; i++) await Settle();
                return;
            case "go":
                if (Debugger.State == HexIDE.Runtime.Debugging.DebugState.Paused) { Expect((_, _) => false); Ide.ProjectRunnerService.ContinueProject(); }
                else if (Ide.ProjectRunnerService.RunningProject is null)
                {
                    await LearnTheWay(project);
                    Start(project, step.B % 4 == 0);
                    if (step.B % 4 == 0) Expect((_, _) => true, true); else Expect((_, _) => false, true);
                }
                else at = Lost;
                await Flow();
                return;
            case "stepin":
                await StepFrom(project, (_, _) => true);
                if (Ide.ProjectRunnerService.CanStepIntoProject) Ide.ProjectRunnerService.StepIntoProject();
                await Flow();
                return;
            case "stepover":
                await StepFrom(project, (next, now) => next.Depth <= now.Depth);
                if (Ide.ProjectRunnerService.CanStepOverProject) Ide.ProjectRunnerService.StepOverProject();
                await Flow();
                return;
            case "stepout":
                if (!Ide.ProjectRunnerService.CanStepOutProject) return;
                await StepFrom(project, (next, now) => next.Depth < now.Depth);
                Ide.ProjectRunnerService.StepOutProject();
                await Flow();
                return;
            case "pause":
                at = Lost;
                if (Ide.ProjectRunnerService.CanBreakProject) Ide.ProjectRunnerService.BreakCurrentProject();
                await Flow();
                return;
            case "end":
                if (Ide.ProjectRunnerService.RunningProject is not null) Ide.ProjectRunnerService.EndProject();
                await Flow();
                return;
            case "click":
                // The running form's own button, while the program waits for one.
                if (Debugger.State != HexIDE.Runtime.Debugging.DebugState.Running || open.LastOrDefault(w => w is not DialogWindow && !ReferenceEquals(w, window)) is not { } shownForm2) return;
                shownForm2.GetVisualDescendants().OfType<Button>().FirstOrDefault()?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                if (undisturbed) clicks++;
                at = Lost;
                await Flow();
                return;
            case "imm":
                var asks = Immediates[step.A % Immediates.Length];
                var reply = Ide.Root.Immediate.EvaluateAsync(asks);
                await Finish(reply);
                if (Debugger.State == HexIDE.Runtime.Debugging.DebugState.Paused && asks.Contains(" = ") && !asks.StartsWith('?')) (assigned, undisturbed) = (true, false);
                said = asks + " -> " + await reply;
                if (asks.IndexOf(" = ", StringComparison.Ordinal) is > 0 and var equals && !asks.StartsWith('?') && string.IsNullOrEmpty(await reply)
                    && Debugger.State == HexIDE.Runtime.Debugging.DebugState.Paused && await Debugger.EvaluateWatchAsync(asks[..equals]) is { Ok: true } held)
                {
                    if (held.Node.Value != asks[(equals + 3)..]) wrong = ("what the Immediate window assigned isn't there", $"{asks}, and then {asks[..equals]} is {held.Node.Value}");
                    Looked("a value assigned in the Immediate window", true);
                }
                return;
            case "watch":
                var watched = Watched[step.A % Watched.Length];
                Ide.Root.Watches.Service.Add(new HexIDE.Debugging.WatchExpression(watched, (HexIDE.Debugging.WatchType)(step.B % 5 is 3 ? 1 : step.B % 5 is 4 ? 2 : 0),
                    HexIDE.Debugging.WatchExpression.AllProceduresContext));
                await Settle();
                return;
            case "unwatch":
                if (Ide.Root.Watches.Service.Watches is { Count: > 0 } watches) Ide.Root.Watches.Service.Remove(watches[step.A % watches.Count]);
                await Settle();
                return;
            case "expand":
                if (Ide.Root.Locals.Roots.Where(n => n.HasChildren).ToArray() is { Length: > 0 } branches)
                {
                    var branch = branches[step.A % branches.Length];
                    branch.IsExpanded = !branch.IsExpanded;
                    foreach (var twig in branch.Children.Where(n => n.HasChildren).Take(2)) twig.IsExpanded = step.B % 2 == 0;
                }
                await Settle();
                return;
            case "crash" when !Shared:
                await Crash(step);
                return;
            case "misname" when !Shared && project.AbsolutePath is { } misnamed:
                // A form whose two names disagree, which HexIDE changes as it opens it (#1407).
                Ide.ProjectManager.UnloadAllProjects();
                await Settle();
                var twoNames = Path.Combine(folder, "Form1.frm");
                File.WriteAllText(twoNames, File.ReadAllText(twoNames, Ansi).Replace("Attribute VB_Name = \"Form1\"", "Attribute VB_Name = \"OtherName\""), Ansi);
                await Finish(Ide.ProjectService.OpenProject(misnamed));
                await Settle();
                return;
            case "group" when !Shared && project.AbsolutePath is not null:
                // A project group whose second project shares nothing with the first.
                Ide.ProjectManager.UnloadAllProjects();
                await Settle();
                File.WriteAllText(Path.Combine(folder, "Second.bas"), "Attribute VB_Name = \"Second\"\r\nOption Explicit\r\n\r\nSub Main()\r\nEnd Sub\r\n", Ansi);
                File.WriteAllText(Path.Combine(folder, "Project3.vbp"), "Type=Exe\r\nModule=Second; Second.bas\r\nStartup=\"Sub Main\"\r\nName=\"Project3\"\r\n", Ansi);
                groupFile = Path.Combine(folder, "Group3.vbg");
                File.WriteAllText(groupFile, "VBGROUP 5.0\r\nStartupProject=Project1.vbp\r\nProject=Project3.vbp\r\n", Ansi);
                await Finish(Ide.ProjectService.OpenProject(groupFile));
                await Settle();
                return;
            case "late" when !Shared && project.AbsolutePath is not null:
                await DecideLater(step);
                return;
            case "addfile" when !Shared:
                // A module, class or form from another folder.
                var other1 = Directory.CreateDirectory(Path.Combine(folder, "extra")).FullName;
                var (own, text1) = (step.A % 3) switch { 0 => ("Extra" + step.B % 4 + ".bas", Bas), 1 => ("Extra" + step.B % 4 + ".cls", Cls), _ => ("Extra" + step.B % 4 + ".frm", Frm) };
                var added = Path.Combine(other1, own);
                var called = Path.GetFileNameWithoutExtension(own);
                if (!File.Exists(added)) File.WriteAllText(added, text1.Replace("Module1", called).Replace("Class1", called).Replace("Form1", called), Ansi);
                if (step.A % 3 == 2) await Finish(Ide.ProjectService.AddExistingForm(project, added));
                else await Finish(Ide.ProjectService.AddExistingModule(project, added, step.A % 3 == 0 ? ModuleKind.StandardModule : ModuleKind.ClassModule));
                ownWrites = true;
                return;
            case "runedit":
                // Its question is known by its English words.
                if (Ide.LocalizationService.ActiveLanguage is not ("en" or "en-GB" or "system")) Ide.LocalizationService.Apply("en");
                // Typing while the program runs asks about resetting it. Cancel puts the code back, and OK lets it stand.
                Ide.ProjectRunnerService.RunProject(project);
                for (var i = 0; i < 5; i++) await Settle();
                if (Ide.ProjectRunnerService.RunningProject is not null && View is { } running)
                {
                    var code = (CodeEditorViewModel)running.DataContext!;
                    window.Activate();
                    running.ActiveTextArea.ClearSelection();
                    running.ActiveTextArea.Focus();
                    var (was, sofar) = (code.Document.Text, boxes.Count);
                    foreach (var typed in step.A % 2 == 0 ? "q" : "qrs") { input.TextInput(typed.ToString()); RunJobs(); }
                    for (var i = 0; i < 5; i++) await Settle();
                    var kept = !boxes.Skip(sofar).Any(b => b.EndsWith("Cancel"));
                    if (boxes.Count == sofar && code.Document.Text != was) wrong = ("typing while running asked nothing", Difference(code.Document.Text, was));
                    else if (boxes.Count > sofar && !kept && code.Document.Text != was) wrong = ("Cancel didn't put the code back", Difference(code.Document.Text, was));
                    else if (boxes.Count > sofar && kept && code.Document.Text == was) wrong = ("OK didn't let the edit stand", boxes.Last());
                }
                if (Ide.ProjectRunnerService.RunningProject is not null) Ide.ProjectRunnerService.EndProject();
                for (var i = 0; i < 5; i++) await Settle();
                return;
            case "rename":
                await Rename(step);
                return;
            case "saveas":
                object[] all = [.. project.Forms, .. project.Modules];
                var member = all[step.A % all.Length];
                ScriptedFileDialogs.Clear();
                ScriptedFileDialogs.AnswerNextWith(Path.Combine(folder, "Copy" + step.B % 5 + (member is ModuleDefinition asModule ? Extension(asModule) : ".frm")));
                try
                {
                    if (member is FormDefinition formAs) await Finish(Ide.ProjectService.SaveForm(formAs, true));
                    else await Finish(Ide.ProjectService.SaveModule((ModuleDefinition)member, true));
                }
                catch (OperationCanceledException) { } // No to replacing the file opens the picker again, and that one is cancelled.
                return;
            case "outside":
                // Another program adds a line to a file, and the watcher hears of it.
                var files = project.Forms.Select(f => f.AbsolutePath).Concat(project.Modules.Select(m => m.AbsolutePath)).OfType<string>().ToArray();
                if (files.Length == 0) return;
                var touched = files[step.A % files.Length];
                var watcher = (FileWatcherService)Ide.FileWatcherService;
                var changedText = File.ReadAllText(touched, Ansi) + "' outside " + step.B % 10 + "\r\n";
                switch (step.B / 10 % 4)
                {
                    case 1:
                        // As many editors save: a new file, renamed over the old one.
                        File.WriteAllText(touched + ".tmp", changedText, Ansi);
                        File.Move(touched + ".tmp", touched, true);
                        break;
                    case 2:
                        // Gone and back, as a change of branch does.
                        File.Delete(touched);
                        for (var i = 0; i < 1 + step.A % 3 * 12; i++) { await Task.Delay(40); await Settle(); }
                        File.WriteAllText(touched, changedText, Ansi);
                        Looked("a file gone and back", true);
                        break;
                    case 3:
                        // The old one renamed away first, then the new one written under its name.
                        File.Move(touched, touched + ".old", true);
                        File.WriteAllText(touched, changedText, Ansi);
                        File.Delete(touched + ".old");
                        break;
                    default: File.WriteAllText(touched, changedText, Ansi); break;
                }
                var since = Stopwatch.StartNew();
                while (since.ElapsedMilliseconds < 1200 || watcher.HasPendingChanges && since.ElapsedMilliseconds < 8000) { await Task.Delay(50); await Settle(); }
                // A reload lets the undo history go, so what the window holds now is its new start.
                foreach (var reloaded in Codes.Where(v => PathOf(v) == touched && !v.Document.UndoStack.CanUndo)) atOpen[reloaded] = reloaded.BufferBody;
                // Declined for a form with no unsaved work, which HexIDE asks about after a designer edit (#8548): window and file differ until the next save.
                if (boxes.Contains("changed outside: keep") || boxes.Any(b => b.StartsWith("This action will reset your project") && b.EndsWith("Cancel"))) declined[touched] = File.ReadAllText(touched, Ansi);
                ownWrites = true;
                return;
            case "outname":
                // Another program renames a module or a form in its file, and with an odd B in the project file too, as VB6 or a checkout does.
                var nameWatcher = (FileWatcherService)Ide.FileWatcherService;
                var namedFiles = project.Forms.Select(f => f.AbsolutePath).Concat(project.Modules.Select(m => m.AbsolutePath)).OfType<string>().Where(File.Exists).ToArray();
                if (namedFiles.Length == 0) return;
                var renamedFile = namedFiles[step.A % namedFiles.Length];
                var asWas = File.ReadAllText(renamedFile, Ansi);
                var wasNamed = System.Text.RegularExpressions.Regex.Match(asWas, "Attribute VB_Name = \"(\\w+)\"").Groups[1].Value;
                File.WriteAllText(renamedFile, asWas.Replace("Attribute VB_Name = \"" + wasNamed + "\"", "Attribute VB_Name = \"Outside" + step.B % 7 + "\"").Replace("UserControl " + wasNamed + " ", "UserControl Outside" + step.B % 7 + " ").Replace("VB.Form " + wasNamed + " ", "VB.Form Outside" + step.B % 7 + " "), Ansi);
                if (step.B % 2 == 1 && project.AbsolutePath is { } listed)
                    File.WriteAllText(listed, File.ReadAllText(listed, Ansi).Replace("=" + wasNamed + "; ", "=Outside" + step.B % 7 + "; "), Ansi);
                var nameSince = Stopwatch.StartNew();
                while (nameSince.ElapsedMilliseconds < 1500 || nameWatcher.HasPendingChanges && nameSince.ElapsedMilliseconds < 8000) { await Task.Delay(50); await Settle(); }
                foreach (var reloaded in Codes.Where(v => PathOf(v) == renamedFile && !v.Document.UndoStack.CanUndo)) atOpen[reloaded] = reloaded.BufferBody;
                ownWrites = true;
                return;
            case "names":
                foreach (var f in Directory.GetFiles(folder).Where(f => Path.GetExtension(f) is ".bas" or ".cls" or ".frm" or ".ctl"))
                    File.AppendAllText(RandomStepsTests.LogPath, $"NAMES {Path.GetFileName(f)}: file {System.Text.RegularExpressions.Regex.Match(File.ReadAllText(f, Ansi), "VB_Name = \"(\\w+)\"").Groups[1].Value}, project {project.Forms.Where(x => x.AbsolutePath == f).Select(x => x.Name).Concat(project.Modules.Where(x => x.AbsolutePath == f).Select(x => x.Name)).FirstOrDefault()}, listed {File.ReadAllLines(Path.Combine(folder, "Project1.vbp"), Ansi).FirstOrDefault(l => l.EndsWith(Path.GetFileName(f)))}{(char)10}");
                return;
            case "strip":
                // Another program takes the button out of a form's file, as a checkout of an older state does.
                var stripWatcher = (FileWatcherService)Ide.FileWatcherService;
                if (project.Forms.Select(f => f.AbsolutePath).OfType<string>().Where(File.Exists).ToArray() is not { Length: > 0 } drawnFiles) return;
                var stripped = drawnFiles[step.A % drawnFiles.Length];
                var whole = File.ReadAllText(stripped, Ansi);
                var without = System.Text.RegularExpressions.Regex.Replace(whole, @"   Begin VB\.CommandButton .*?\r\n   End\r\n", "", System.Text.RegularExpressions.RegexOptions.Singleline);
                if (without == whole) return;
                File.WriteAllText(stripped, without, Ansi);
                var stripSince = Stopwatch.StartNew();
                while (stripSince.ElapsedMilliseconds < 1200 || stripWatcher.HasPendingChanges && stripSince.ElapsedMilliseconds < 8000) { await Task.Delay(50); await Settle(); }
                foreach (var reloaded in Codes.Where(v => PathOf(v) == stripped && !v.Document.UndoStack.CanUndo)) atOpen[reloaded] = reloaded.BufferBody;
                if (boxes.Contains("changed outside: keep") || boxes.Any(b => b.StartsWith("This action will reset your project") && b.EndsWith("Cancel"))) declined[stripped] = File.ReadAllText(stripped, Ansi);
                Looked("a control taken out of a form outside", true);
                ownWrites = true;
                return;
            case "endings":
                // Another program writes a file with bare LF line ends, as git does without autocrlf; B 1 leaves the header as it was.
                var endingsWatcher = (FileWatcherService)Ide.FileWatcherService;
                var all2 = project.Forms.Select(f => f.AbsolutePath).Concat(project.Modules.Select(m => m.AbsolutePath)).OfType<string>().ToArray();
                if (all2.Length == 0) return;
                var bare = all2[step.A % all2.Length];
                if (!File.Exists(bare)) return;
                var before1 = File.ReadAllText(bare, Ansi);
                var from1 = step.B % 2 == 1 ? Math.Max(0, before1.IndexOf("Option Explicit", StringComparison.Ordinal)) : 0;
                File.WriteAllText(bare, before1[..from1] + before1[from1..].Replace("\r\n", "\n"), Ansi);
                var endingsSince = Stopwatch.StartNew();
                while (endingsSince.ElapsedMilliseconds < 1200 || endingsWatcher.HasPendingChanges && endingsSince.ElapsedMilliseconds < 8000) { await Task.Delay(50); await Settle(); }
                foreach (var reloaded in Codes.Where(v => PathOf(v) == bare && !v.Document.UndoStack.CanUndo)) atOpen[reloaded] = reloaded.BufferBody;
                if (boxes.Contains("changed outside: keep") || boxes.Any(b => b.StartsWith("This action will reset your project") && b.EndsWith("Cancel"))) declined[bare] = File.ReadAllText(bare, Ansi);
                Looked("a file with bare LF", true);
                ownWrites = true;
                return;
            case "countends":
                foreach (var counted in Directory.GetFiles(folder).Where(f => Path.GetExtension(f) is ".bas" or ".cls" or ".frm" or ".ctl"))
                {
                    var bytes = File.ReadAllText(counted, Ansi);
                    var window1 = Codes.FirstOrDefault(c => PathOf(c) == counted);
                    File.AppendAllText(RandomStepsTests.LogPath, $"ENDS {Path.GetFileName(counted)}: {System.Text.RegularExpressions.Regex.Matches(bytes, "\r\n").Count} CRLF, {System.Text.RegularExpressions.Regex.Matches(bytes, "(?<!\r)\n").Count} bare LF; window {(window1 is null ? "none" : System.Text.RegularExpressions.Regex.Matches(window1.Document.Text, "\r\n").Count + " CRLF, " + System.Text.RegularExpressions.Regex.Matches(window1.Document.Text, "(?<!\r)\n").Count + " bare LF, modified " + window1.IsModified)}" + (char)10);
                }
                return;
            case "shrink":
                // Another program makes a file shorter, as a checkout of an older state does: B tenths of its code stay.
                var cutWatcher = (FileWatcherService)Ide.FileWatcherService;
                var all1 = project.Forms.Select(f => f.AbsolutePath).Concat(project.Modules.Select(m => m.AbsolutePath)).OfType<string>().Where(File.Exists).ToArray();
                if (all1.Length == 0) return;
                var cutFile = all1[step.A % all1.Length];
                var lines1 = File.ReadAllLines(cutFile, Ansi);
                var top = Array.FindLastIndex(lines1, l => l.StartsWith("Attribute VB_", StringComparison.Ordinal)) + 1;
                File.WriteAllText(cutFile, string.Concat(lines1.Take(top + (lines1.Length - top) * (step.B % 10) / 10).Select(l => l + "\r\n")), Ansi);
                var cutSince = Stopwatch.StartNew();
                while (cutSince.ElapsedMilliseconds < 1200 || cutWatcher.HasPendingChanges && cutSince.ElapsedMilliseconds < 8000) { await Task.Delay(50); await Settle(); }
                foreach (var reloaded in Codes.Where(v => PathOf(v) == cutFile && !v.Document.UndoStack.CanUndo)) atOpen[reloaded] = reloaded.BufferBody;
                if (boxes.Contains("changed outside: keep") || boxes.Any(b => b.StartsWith("This action will reset your project") && b.EndsWith("Cancel"))) declined[cutFile] = File.ReadAllText(cutFile, Ansi);
                Looked("a file made shorter outside", true);
                ownWrites = true;
                return;
            case "make":
                await MakeIt(step);
                return;
            case "print":
                await PrintIt(step);
                return;
            case "runmade":
                await RunMade();
                return;
            case "together" when !Shared:
                await SaveTogether(step);
                return;
            case "race":
                // Another program writes a file that has unsaved work here, and it's saved before the watcher has said so.
                if (View?.DataContext is not CodeEditorViewModel raced || PathOf(raced) is not { } mine || IsShared(mine) || !File.Exists(mine)) return;
                View.ActiveTextArea.ClearSelection();
                View.ActiveTextArea.Focus();
                input.TextInput("'");
                RunJobs();
                var theirs = "' race " + step.A + "\r\n";
                var stood = boxes.Count;
                File.WriteAllText(mine, File.ReadAllText(mine, Ansi) + theirs, Ansi);
                AnswerNewFiles();
                if (step.B % 3 == 0) { Key(Avalonia.Input.Key.S, RawInputModifiers.Control); for (var i = 0; i < 10; i++) await Settle(); }
                else
                {
                    try { await Finish(step.B % 3 == 1 ? Ide.ProjectService.SaveAllProjects(false) : raced.ModuleDefinition is { } racedModule ? Ide.ProjectService.SaveModule(racedModule, false) : Ide.ProjectService.SaveForm(raced.FormDefinition!, false)); }
                    catch (OperationCanceledException) { } // The answer was to leave it.
                }
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 1200) { await Task.Delay(50); await Settle(); }
                if (!File.ReadAllText(mine, Ansi).Contains(theirs) && boxes.Count == stood) wrong = ("SAVED OVER ANOTHER PROGRAM'S CHANGE WITHOUT ASKING", $"{raced.Title}, {(step.B % 3 == 0 ? "Ctrl+S" : step.B % 3 == 1 ? "Save All" : "Save")}");
                Looked("a save before the watcher", true);
                if (boxes.Count > stood) declined[mine] = File.ReadAllText(mine, Ansi);
                if (!raced.Document.UndoStack.CanUndo) atOpen[raced] = raced.BufferBody;
                ownWrites = true;
                return;
            case "saveover":
                // Save As, onto the file of another member of the project, and yes to replacing it.
                object[] every = [.. project.Forms, .. project.Modules];
                var one = every[step.A % every.Length];
                string? PathOfMember(object m) => (m as FormDefinition)?.AbsolutePath ?? (m as ModuleDefinition)?.AbsolutePath;
                var other = every.Where(m => !ReferenceEquals(m, one) && PathOfMember(m) is { } o && Path.GetExtension(o) == (one is ModuleDefinition mod ? Extension(mod) : ".frm")).ToArray();
                if (other.Length == 0) return;
                ScriptedFileDialogs.Clear();
                ScriptedFileDialogs.AnswerNextWith(PathOfMember(other[step.B % other.Length]));
                try
                {
                    if (one is FormDefinition over) await Finish(Ide.ProjectService.SaveForm(over, true));
                    else await Finish(Ide.ProjectService.SaveModule((ModuleDefinition)one, true));
                }
                catch (OperationCanceledException) { }
                ownWrites = true;
                return;
            case "menu":
                // The Menu Editor on a form or UserControl, with a few edits by the step's numbers, then OK or Cancel.
                var menued = project.Forms.Concat(project.Modules.Select(m => m.FormPart).OfType<FormDefinition>()).ToArray();
                if (menued.Length == 0) return;
                Ide.EditorService.EditForm(menued[step.A % menued.Length]);
                await Settle();
                if (Ide.DocumentDockService.ActiveDocument is not FormEditViewModel withMenu) return;
                (menuSeed, menuShown) = (step.A * 1000 + step.B, 0);
                await Finish(withMenu.EditMenu());
                await Settle();
                ownWrites = true;
                return;
            case "carried":
                // A text file the project carries: opened, typed in, undone, saved, or a character taken out of it.
                if (project.AbsolutePath is null) return;
                var carried = project.RelatedDocuments.FirstOrDefault();
                if (carried is null)
                {
                    var notes = Path.Combine(folder, project.Name + "-notes.txt");
                    File.WriteAllText(notes, "first line\r\nsecond \u00e9\r\nx = 1\r\n");
                    await Finish(Ide.ProjectService.AddExistingRelatedDocument(project, notes));
                    carried = project.RelatedDocuments.First();
                }
                Ide.EditorService.EditRelatedDocument(carried);
                await Settle();
                if (Ide.DocumentDockService.ActiveDocument is not RelatedDocumentEditorViewModel) return;
                var page = main.GetVisualDescendants().OfType<RelatedDocumentEditorView>()
                    .FirstOrDefault(v => ReferenceEquals(v.DataContext, Ide.DocumentDockService.ActiveDocument) && v.IsEffectivelyVisible);
                if (page?.GetVisualDescendants().OfType<AvaloniaEdit.Editing.TextArea>().FirstOrDefault() is not { } sheet) return;
                sheet.Focus();
                sheet.Caret.Offset = step.A % (sheet.Document.TextLength + 1);
                switch (step.B % 6)
                {
                    case 3: Key(Avalonia.Input.Key.Z, RawInputModifiers.Control); break;
                    case 4: Key(Avalonia.Input.Key.S, RawInputModifiers.Control); break;
                    case 5: Key(Avalonia.Input.Key.Back); break;
                    default: input.TextInput(Step.Texts[step.A % Step.Texts.Length]); break;
                }
                return;
            case "reopen":
                // The commands that close a project end its run first.
                if (Debug && Ide.ProjectRunnerService.RunningProject is not null) { Ide.ProjectRunnerService.EndProject(); await Flow(); }
                if (project.AbsolutePath is null)
                {
                    // Closed without a file, it's gone if the answer is No, so it's saved first.
                    AnswerNewFiles();
                    await Finish(Ide.ProjectService.SaveAllProjects(false));
                }
                var file = groupFile ?? (Shared ? Path.Combine(folder, "Group1.vbg") : project.AbsolutePath!);
                AnswerNewFiles();
                var unsaved = Ide.ProjectService.CaptureUnsavedWork().SelectMany(p => p.Documents.Select(d => (Project: p.Name, Document: d))).Where(d => d.Document.Content is not null).ToList();
                var before = Directory.GetFiles(folder).ToDictionary(f => f, f => File.ReadAllText(f, Ansi));
                var asked = boxes.Count;
                var pages = Ide.DocumentDockService.OpenDocuments.OfType<RelatedDocumentEditorViewModel>().Where(v => v.IsDirty)
                    .Select(v => (Path: v.RelatedDocument!.AbsolutePath!, v.Document.Text)).ToList();
                try { await Finish(Ide.ProjectService.UnloadAllProjects()); }
                catch (OperationCanceledException) { return; }
                await Settle();
                var questions = boxes.Skip(asked).ToList();
                var changed = Directory.GetFiles(folder).Where(f => !before.TryGetValue(f, out var old) || old != File.ReadAllText(f, Ansi)).Select(Path.GetFileName)
                    .Where(f => !f!.Contains(".user.hexproj")).ToList(); // The IDE's own file, for breakpoints and the like.
                if (questions.Count == 0 && pages.Count > 0) wrong = ("closing asked nothing with a carried file unsaved", Path.GetFileName(pages[0].Path));
                else if (questions.Contains("save changes? yes") && pages.FirstOrDefault(p => File.ReadAllText(p.Path) != p.Text) is { Path: { } lost }) wrong = ("closing with Yes didn't save a carried file", Path.GetFileName(lost));
                else if (questions.Count == 0 && unsaved.Count > 0) wrong = ("closing asked nothing with work unsaved", string.Join(", ", unsaved.Select(u => u.Document.Name)));
                else if (questions.LastOrDefault() == "save changes? no" && changed.Count > 0) wrong = ("answering No still wrote files", string.Join(", ", changed));
                await Finish(Ide.ProjectService.OpenProject(file));
                if (!Shared && questions.Contains("save changes? yes"))
                    foreach (var (_, document) in unsaved)
                    {
                        var path = Project!.Forms.FirstOrDefault(f => f.Name == document.Name)?.AbsolutePath ?? Project!.Modules.FirstOrDefault(m => m.Name == document.Name)?.AbsolutePath;
                        if (path is null) wrong = ("closing with Yes lost a file", $"{document.Name}; asked: {string.Join(" | ", questions)}");
                        else if (Unqualified(File.ReadAllText(path, Ansi)) != Unqualified(document.Content!.Text)) wrong = ("closing with Yes didn't save everything", $"{document.Name}: {Difference(File.ReadAllText(path, Ansi), document.Content.Text)}");
                    }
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
            case "stub":
                // The two drop-downs above the code: an object, then one of its events, which writes the handler where there is none.
                if (vm.ObjectNames.Count == 0) break;
                vm.SelectedObject = vm.ObjectNames[step.A % vm.ObjectNames.Count];
                await Settle();
                if (vm.ProcedureNames.Count > 0) vm.SelectedProcedure = vm.ProcedureNames[step.B % vm.ProcedureNames.Count];
                break;
            case "describe":
                // Tools, Procedure Attributes: a description for one member.
                vm.ProcedureAttributesDialogCommand.Execute(null);
                RunJobs();
                if (open.Select(w => (w.DataContext ?? w.Content) as ProcedureAttributesViewModel).FirstOrDefault(d => d is not null) is not { } described) break;
                if (described.Members.Count > 0) described.SelectedName = described.Members[step.A % described.Members.Count];
                described.Description = step.B % 4 == 0 ? "" : "Text " + step.B % 9;
                if (step.B % 5 == 0) described.HelpContextId = step.B;
                described.OkCommand.Execute(null);
                RunJobs();
                if (open.Any(w => (w.DataContext ?? w.Content) is ProcedureAttributesViewModel)) described.Cancel();
                break;
            case "mark":
                // F9 on a line of code somewhere in the window.
                area.ClearSelection();
                area.Caret.Offset = vm.BufferPrefixLength + (vm.Document.TextLength - vm.BufferPrefixLength) * (step.A % 1000) / 999;
                Key(Avalonia.Input.Key.F9);
                break;
            case "cursor":
                if (!Ide.ProjectRunnerService.CanRunToCursor) break;
                area.Caret.Offset = vm.BufferPrefixLength + (vm.Document.TextLength - vm.BufferPrefixLength) * (step.A % 1000) / 999;
                if (Ide.ProjectRunnerService.RunningProject is null) Begin(project);
                at = Lost;
                Ide.ProjectRunnerService.RunToCursorProject(vm.Identity, area.Caret.Line);
                await Flow();
                break;
            case "nextst":
                if (Debugger.State != HexIDE.Runtime.Debugging.DebugState.Paused) break;
                area.Caret.Offset = vm.BufferPrefixLength + (vm.Document.TextLength - vm.BufferPrefixLength) * (step.A % 1000) / 999;
                if (Ide.ProjectRunnerService.SetNextStatementProject(vm.Identity, area.Caret.Line).Moved) undisturbed = false;
                await Settle();
                break;
            case "at":
                // For a replay: the caret on a line and column, and a box exactly so many lines down and columns right.
                area.ClearSelection();
                var on = vm.Document.GetLineByNumber(Math.Clamp(step.A, 1, vm.Document.LineCount));
                area.Caret.Offset = on.Offset + Math.Min(step.B, on.Length);
                break;
            case "wheel":
                input.MouseWheel(InCode(area, 500, 500), new Vector(0, (step.A % 2 == 0 ? 1 : -1) * (1 + step.B % 12)), step.A % 7 == 0 ? RawInputModifiers.Control : RawInputModifiers.None);
                break;
            case "scrollto":
                // The scroll bar dragged, to one of its ends in two of five.
                var scrolled = (Avalonia.Controls.Primitives.IScrollable)area.TextView;
                var most = Math.Max(0, scrolled.Extent.Height - scrolled.Viewport.Height);
                scrolled.Offset = new Vector(scrolled.Offset.X, (step.B % 5) switch { 0 => 0, 1 => most, _ => most * (step.A % 1000) / 999 });
                break;
            case "size":
                window.Width = (new[] { 420, 700, 900, 1400 })[step.A % 4];
                window.Height = (new[] { 180, 300, 420, 700, 1200 })[step.B % 5];
                break;
            case "font": vm.Settings.EditorFontSize = (new[] { 7, 10, 13, 22, 40 })[step.A % 5]; break;
            case "page":
                Key(step.A % 2 == 0 ? Avalonia.Input.Key.PageDown : Avalonia.Input.Key.PageUp, step.B % 3 == 0 ? RawInputModifiers.Shift : RawInputModifiers.None);
                break;
            case "codeclick":
                // One, two or three clicks in the code, or one with Shift.
                for (var i = 0; i <= step.A % 3; i++) Press(InCode(area, step.A, step.B), null, step.B % 4 == 0 ? RawInputModifiers.Shift : RawInputModifiers.None);
                break;
            case "hard":
                // Text that's awkward to lay out, put in at the caret: A picks which, B how many times.
                var awkward = new[] { "' " + new string('x', 400), "' a\tb\t\tc\td", "' \u00dc\u00f1\u00ef \u20ac \u2013 \u201cq\u201d", "' \u65e5\u672c\u8a9e \u4e2d\u6587 \ud55c\uae00", "' \ud83d\ude00 \ud83d\udc68\u200d\ud83d\udc69\u200d\ud83d\udc67", "' \u05e9\u05dc\u05d5\u05dd \u0645\u0631\u062d\u0628\u0627", "' " + string.Concat(Enumerable.Repeat("word ", 90)), "' e\u0301 \u200b| \u00a0| \ufffd", "'" }[step.A % 9];
                area.ClearSelection();
                area.Caret.Offset = vm.Document.TextLength;
                area.PerformTextInput(string.Concat(Enumerable.Repeat(awkward + "\r\n", 1 + step.B % 400)));
                break;
            case "drag" or "boxdrag":
                // Up to a little beyond the window's edge, where it scrolls by itself.
                Press(InCode(area, step.A, step.B), InCode(area, (step.A * 7 + step.B) % 1100 - 50, (step.B * 3 + step.A) % 1300 - 150), step.Op == "drag" ? RawInputModifiers.None : RawInputModifiers.Alt);
                if (step.A % 4 == 0) input.TextInput("k");
                break;
            case "foldclick":
                // On the marker of one of the folds that show.
                var markers = area.GetVisualDescendants().Where(m => m.GetType().Name == "FoldingMarginMarker" && m.IsEffectivelyVisible && m.Bounds.Width > 0).ToArray();
                if (markers.Length == 0) break;
                var marker = markers[step.A % markers.Length];
                if (marker.TranslatePoint(new Point(marker.Bounds.Width / 2, marker.Bounds.Height / 2), window) is { } middle) Press(middle, null, RawInputModifiers.None);
                Looked("a fold's marker to click", true);
                break;
            case "bulk":
                // For a replay: a comment of so many characters, in one go, as a paste puts it.
                input.TextInput("'" + new string('x', step.A));
                break;
            case "box":
                for (var i = 0; i < step.A; i++) Key(Avalonia.Input.Key.Down, RawInputModifiers.Alt | RawInputModifiers.Shift);
                for (var i = 0; i < step.B; i++) Key(Avalonia.Input.Key.Right, RawInputModifiers.Alt | RawInputModifiers.Shift);
                break;
            case "boxselect":
                // A box selection, by the keys that make one, then sometimes a letter over it.
                for (var i = 0; i <= step.A % 4; i++) Key(Avalonia.Input.Key.Down, RawInputModifiers.Alt | RawInputModifiers.Shift);
                for (var i = 0; i <= step.B % 5; i++) Key(Avalonia.Input.Key.Right, RawInputModifiers.Alt | RawInputModifiers.Shift);
                if (step.B % 2 == 0) input.TextInput("k");
                break;
            case "wait": await Task.Delay(step.A); break;
            case "show": File.AppendAllText(RandomStepsTests.LogPath, $"{DateTime.Now:HH:mm:ss.f} {vm.Title}:\n{vm.BufferBody}\n----\n"); break;
            case "format":
                // Format Document, answered by the bundled server in its own process, so the answer is waited for.
                var unformatted = vm.Document.Text;
                Key(Avalonia.Input.Key.F, RawInputModifiers.Shift | RawInputModifiers.Alt);
                for (var i = 0; i < 40 && vm.Document.Text == unformatted; i++) { await Task.Delay(10); RunJobs(); }
                break;
            case "pastecomment": view.PasteAsComment.Execute(null); break;
            case "fold": Key(Avalonia.Input.Key.M, RawInputModifiers.Control); break;
            case "procname":
                // A letter added to a procedure's name where it's declared, whose attribute lines a save then follows.
                var names = System.Text.RegularExpressions.Regex.Matches(vm.Document.Text, @"^(Public |Private )?(Sub|Function|Property Get) \w+", System.Text.RegularExpressions.RegexOptions.Multiline);
                if (names.Count == 0) break;
                area.ClearSelection();
                area.Caret.Offset = names[step.A % names.Count].Index + names[step.A % names.Count].Length;
                input.TextInput("Z");
                break;
            case "pane":
                // The other half of a split window, as a click in it does.
                var panes = main.GetVisualDescendants().OfType<AvaloniaEdit.Editing.TextArea>().Where(t => t.IsEffectivelyVisible && ReferenceEquals(t.Document, vm.Document)).ToArray();
                panes[step.A % panes.Length].Focus();
                break;
            case "replace" or "replaceall":
                // Finding with a long selection throws while the old length still stands.
                if (Known.Contains("findselected")) { area.ClearSelection(); await Settle(); }
                Ide.Root.ReplaceInCodeCommand.Execute(null);
                await Settle();
                if (open.Select(w => w.DataContext as FindReplaceViewModel ?? w.Content as FindReplaceViewModel).FirstOrDefault(f => f is not null) is not { } find) break;
                find.SearchText = new[] { "n", "End Sub", "Total", "Name", "a", "1", " " }[step.A % 7];
                find.ReplaceText = new[] { "", "zz", "Total2", "n", "'x" }[step.B % 5];
                if (step.Op == "replaceall") find.Scope = Shared && step.A % 2 == 0 ? FindScope.AllProjects : FindScope.CurrentProject;
                else find.SelectedScopeIndex = step.A % find.ScopeItems.Length;
                await Settle();
                if (step.Op == "replaceall" || step.B % 3 == 0) find.ReplaceAllCommand.Execute(null);
                else { find.FindNextCommand.Execute(null); await Settle(); find.ReplaceOneCommand.Execute(null); }
                await Settle();
                find.CancelCommand.Execute(null);
                break;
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

    // A file another program wrote with bare LF shows with whole line ends, and counts as changed only once somebody types in it.
    private static bool Alike(string window, string file) => window == file
        || (BareEnds(file) || BareEnds(window)) && window.Replace("\r\n", "\n") == file.Replace("\r\n", "\n");

    private static bool BareEnds(string text) => System.Text.RegularExpressions.Regex.IsMatch(text, "(?<!\r)\n");

    private static string Tail(string text) => text.Replace("\r\n", "|") is { Length: > 60 } flat ? flat[^60..] : text.Replace("\r\n", "|");

    private Dock.Model.Core.IFactory Factory => Ide.Root.Layout.Factory!;

    private Dock.Model.Controls.IDocumentDock[] Areas => Ide.DocumentDockService.AllTabs.Select(t => t.Owner).OfType<Dock.Model.Controls.IDocumentDock>().Distinct().ToArray();

    private string Screen()
    {
        if (main.GetVisualDescendants().OfType<CodeEditorView>().FirstOrDefault(v => v.IsEffectivelyVisible)?.ActiveTextArea is not { } area) return "no code";
        var seen = (Avalonia.Controls.Primitives.IScrollable)area.TextView;
        return $"{Areas.Length} areas {string.Join("/", Areas.Select(d => d.VisibleDockables!.Count))}, {Ide.ThemeService.ActiveTheme}, {Ide.LocalizationService.ActiveLanguage}, window {window.Bounds.Width:0}x{window.Bounds.Height:0}, scrolled {seen.Offset.Y:0} of {seen.Extent.Height - seen.Viewport.Height:0}, line {area.TextView.DefaultLineHeight:0.0} high, {area.Selection.GetType().Name} {area.Selection.Length}, caret {area.Caret.Line}:{area.Caret.Column}, {area.GetVisualDescendants().Count(m => m.GetType().Name == "FoldingMarginMarker")} markers, {main.GetVisualDescendants().OfType<AvaloniaEdit.Editing.TextArea>().Count(t => t.IsEffectivelyVisible && ReferenceEquals(t.Document, area.Document))} halves";
    }

    // A place in the code window that has the focus, in thousandths of its size, as the window sees it.
    private Point InCode(AvaloniaEdit.Editing.TextArea area, int across, int down)
    {
        var seen = area.TextView;
        return seen.TranslatePoint(new Point(seen.Bounds.Width * across / 1000, seen.Bounds.Height * down / 1000), window) ?? default;
    }

    private void Press(Point from, Point? to, RawInputModifiers modifiers)
    {
        input.MouseMove(from, modifiers);
        input.MouseDown(from, MouseButton.Left, modifiers);
        RunJobs();
        if (to is { } end)
            for (var i = 1; i <= 4; i++)
            {
                input.MouseMove(from + (end - from) * (i / 4.0), modifiers | RawInputModifiers.LeftMouseButton);
                RunJobs();
            }
        input.MouseUp(to ?? from, MouseButton.Left, modifiers);
        RunJobs();
    }

    private static bool IsOnDisk(FormDefinition? form, ModuleDefinition? module) => (module?.AbsolutePath ?? form?.AbsolutePath) is not null;

    // The name it offers, or the next one that's free: a file of that name can be left from one removed earlier.
    private string NewPath(FormDefinition? form, ModuleDefinition? module)
    {
        var (name, extension) = (module?.Name ?? form!.Name, module is null ? ".frm" : Extension(module));
        for (var n = 0; ; n++)
            if (Path.Combine(folder, name + (n == 0 ? "" : "_" + n) + extension) is var path && !File.Exists(path)) return path;
    }

    private static string Extension(ModuleDefinition module) => module.Kind switch
    {
        ModuleKind.ClassModule => ".cls",
        ModuleKind.UserControl => ".ctl",
        ModuleKind.PropertyPage => ".pag",
        _ => ".bas",
    };

    // A file never saved asks for its place: the name it offers, in the project's folder, forms first as a save asks.
    private void AnswerNewFiles()
    {
        ScriptedFileDialogs.Clear();
        foreach (var form in Projects.SelectMany(p => p.Forms).Where(f => f.AbsolutePath is null)) ScriptedFileDialogs.AnswerNextWith(NewPath(form, null));
        foreach (var module in Projects.SelectMany(p => p.Modules).Where(m => m.AbsolutePath is null)) ScriptedFileDialogs.AnswerNextWith(NewPath(null, module));
        // Then the project's own file, last, as a save asks.
        if (Project!.AbsolutePath is null) ScriptedFileDialogs.AnswerNextWith(Path.Combine(folder, "Project1.vbp"));
    }

    private (string Kind, string Detail)? crashed;
    private bool fileGone;

    // The IDE dies with its last backup written, and the project is opened again and its work restored. The backup is written by
    // the recovery service's own writer, under another process's number, as a dead run leaves it.
    // What another program does while HexIDE asks about a changed file, given how many times it has asked.
    private Action<int>? whenAsked;
    private int askings;
    private bool reloads;

    // Two files with unsaved work are changed by another program and saved together. B: 0 keeps both, 1 and 2 change the first or
    // the second again while the question is open, 3 changes the first at each of three questions, 4 reloads, 5 lets the other
    // program write just what HexIDE is about to write.
    private async Task SaveTogether(Step step)
    {
        var mine = Codes.Where(c => c.IsModified && PathOf(c) is { } p && File.Exists(p)).Take(2).ToArray();
        if (mine.Length < 2) return;
        var how = step.B % 6;
        var paths = mine.Select(c => PathOf(c)!).ToArray();
        var texts = mine.Select(c => c.Document.Text).ToArray();
        void Other(int file, string line) => File.WriteAllText(paths[file], File.ReadAllText(paths[file], Ansi) + line + "\r\n", Ansi);
        (askings, reloads) = (0, how == 4);
        whenAsked = n =>
        {
            if (how == 1 && n == 1) Other(0, "' again");
            if (how == 2 && n == 1) Other(1, "' again");
            if (how == 3 && n <= 3) Other(0, "' again " + n);
            if (how == 5 && n == 1) File.WriteAllText(paths[0], texts[0], Ansi);
        };
        AnswerNewFiles();
        Other(0, "' theirs");
        Other(1, "' theirs");
        try { await Finish(Ide.ProjectService.SaveAllProjects(false)); }
        catch (OperationCanceledException) { } // The answer was Reload.
        finally { whenAsked = null; }
        for (var i = 0; i < 3; i++) await Settle();
        var expected = how switch { 1 or 2 => 2, 3 => 4, _ => 1 };
        if (askings != expected) wrong = ("A SAVE ASKED " + (askings > expected ? "TOO OFTEN" : "TOO SELDOM"), $"{askings} times, where {expected} was expected, B {how}: {string.Join(" | ", boxes)}");
        else if (how != 4 && paths.Zip(texts, mine).FirstOrDefault(f => !Alike(f.Third.Document.Text, File.ReadAllText(f.First, Ansi)) || Unnamed(f.Third.Document.Text) != Unnamed(f.Second)) is { First: { } unwritten }) wrong = ("a save with Keep didn't write what the window shows", Path.GetFileName(unwritten));
        else if (how == 4 && mine.FirstOrDefault(c => !c.Document.Text.Contains("' theirs")) is { } old) wrong = ("a reload didn't bring the other program's text", old.Title);
        Looked("two changed files saved together", true);
        ownWrites = true;
        foreach (var vm in mine.Where(v => !v.Document.UndoStack.CanUndo)) atOpen[vm] = vm.BufferBody;
    }

    // File > Print into a PDF. A picks the range; B: 0 to 4 as it is, 5 over the last one, 6 with that one open elsewhere, 7 with a
    // name that isn't a PDF's, 8 with the dialog cancelled, 9 into a folder that isn't there, which is made.
    private async Task PrintIt(Step step)
    {
        if (!Ide.Root.PrintCommand.CanExecute(null)) return;
        var how = step.B % 10;
        var target = Path.Combine(folder, how switch { 5 or 6 => "print.pdf", 7 => "print.txt", 9 => "nowhere/print.pdf", _ => $"print{step.A % 7}.pdf" });
        var windows = Codes.ToDictionary(c => c, c => (c.Document.Text, c.IsModified, c.SelectionStart, c.SelectionLength));
        var before = File.Exists(target) ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(target))) : "none";
        ScriptedFileDialogs.Clear();
        ScriptedFileDialogs.AnswerNextWith(how == 8 ? null : target);
        var (stood, given) = (boxes.Count, answer);
        answer = 900;
        printRange = step.A % 3;
        printed = "";
        using (var held = how == 6 && File.Exists(target) ? new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read) : null)
        {
            Ide.Root.PrintCommand.Execute(null);
            if (Ide.Root.PrintCommand.ExecutionTask is { } printing) await Finish(printing);
        }
        answer = given;
        ScriptedFileDialogs.Clear();
        await Settle();
        var bytes = File.Exists(target) ? File.ReadAllBytes(target) : [];
        var now = bytes.Length > 0 ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) : "none";
        var asked = string.Join(" | ", boxes.Skip(stood));
        File.AppendAllText(RandomStepsTests.LogPath, $"PRINT {Path.GetFileName(target)} {how} {printed}: {bytes.Length} bytes; asked {asked}{(char)10}");
        if (windows.FirstOrDefault(w => (w.Key.Document.Text, w.Key.IsModified, w.Key.SelectionLength) != (w.Value.Text, w.Value.IsModified, w.Value.SelectionLength)
            || w.Key.SelectionLength > 0 && w.Key.SelectionStart != w.Value.SelectionStart) is { Key: not null } touched)
            wrong = ("PRINTING CHANGED A WINDOW", $"{touched.Key.Title}: {(touched.Key.Document.Text != touched.Value.Text ? "text" : "")} marked {touched.Value.IsModified} to {touched.Key.IsModified}, selection {touched.Value.SelectionStart}+{touched.Value.SelectionLength} to {touched.Key.SelectionStart}+{touched.Key.SelectionLength}, length {touched.Key.Document.TextLength}");
        else if (how is 6 or 7 or 8 && now != before && (how != 6 || before != "none")) wrong = ("not printed, yet the file changed", $"{Path.GetFileName(target)} {how}; asked {asked}");
        else if (how < 6 && printed.Length > 0 && (bytes.Length < 200 || Encoding.Latin1.GetString(bytes, 0, 5) != "%PDF-" || !Encoding.Latin1.GetString(bytes).TrimEnd().EndsWith("%%EOF"))) wrong = ("a printed file isn't a whole PDF", $"{bytes.Length} bytes; asked {asked}");
        else if (how is 6 or 7 && printed.Length > 0 && boxes.Count == stood + 1 && (how != 6 || before != "none")) wrong = ("NOT PRINTED, AND NOT A WORD ABOUT IT", $"{Path.GetFileName(target)} {how}");
        else if (Directory.GetFiles(folder, "*.tmp").FirstOrDefault() is { } leftover) wrong = ("printing left a temporary file", Path.GetFileName(leftover));
        if (Environment.GetEnvironmentVariable("STEPS_PRINTS") is { Length: > 0 } keep && how < 6 && bytes.Length > 0)
        {
            var name = Path.Combine(keep, $"p{Directory.GetFiles(keep, "*.pdf").Length:000}-{printed}");
            File.Copy(target, name + ".pdf", true);
            File.WriteAllText(name + ".txt", printed == "project" ? string.Concat(Projects[0].Forms.Select(f => f.Code).Concat(Projects[0].Modules.Select(m => m.Code)))
                : View?.DataContext is CodeEditorViewModel shown ? printed == "selection" ? shown.Document.Text.Substring(shown.SelectionStart, shown.SelectionLength) : shown.BufferBody : "");
        }
        Looked("something printed", bytes.Length > 0 && how < 6);
        ownWrites = true;
    }

    private int printRange;
    private string printed = "";

    private static readonly string[] MadeNames = ["Project1.exe", "Project1.exe", "Second.exe", "K\u00e4sebuch 100%.exe", "sub\\Project1.exe", "Module1.exe", "Project1.v2.exe", "Project1.exe"];
    private string? lastMade;
    private bool marksUnsure;

    // File > Make, with the save dialog answered. A picks the name; B: 0 to 5 as it is, 6 with the program open elsewhere, 7 with it
    // read-only, 8 with the dialog cancelled, 9 into a folder that has gone. Afterwards the project must be as it was, and what was
    // made must hold what the windows show.
    private async Task MakeIt(Step step)
    {
        if (Ide.ProjectRunnerService.RunningProject is not null || Project is not { } made) return;
        var runner = Path.Combine(AppContext.BaseDirectory, "standalone", "HexIDE.Standalone.exe");
        if (!File.Exists(runner)) throw new InvalidOperationException("no runner to make programs of: " + runner);
        var how = step.B % 10;
        var program = Path.Combine(folder, how == 9 ? "gone\\Project1.exe" : MadeNames[step.A % MadeNames.Length]);
        if (how != 9) Directory.CreateDirectory(Path.GetDirectoryName(program)!);
        var archive = Path.ChangeExtension(program, ".dll");
        var paths = MemberPaths(made);
        var windows = Codes.ToDictionary(c => c, c => (c.Document.Text, c.IsModified, Undo: c.Document.UndoStack.CanUndo));
        var files = Directory.GetFiles(folder).Where(f => Path.GetExtension(f) is ".bas" or ".cls" or ".frm" or ".ctl" or ".vbp" or ".vbg").ToDictionary(f => f, f => File.ReadAllText(f, Ansi));
        var designers = Ide.DocumentDockService.OpenDocuments.OfType<FormEditViewModel>().ToDictionary(d => d, d => d.IsModified);
        var dirty = Unsaved();
        var before = (Program: Stamp(program), Archive: Stamp(archive));
        ScriptedFileDialogs.Clear();
        ScriptedFileDialogs.AnswerNextWith(how == 8 ? null : program);
        var stood = boxes.Count;
        var threw = "";
        // Yes to every question, but for 5.
        var given = answer;
        if (how != 5) answer = 900;
        using (var held = how == 6 && File.Exists(program) ? new FileStream(program, FileMode.Open, FileAccess.Read, FileShare.Read) : null)
        {
            if (how == 7 && File.Exists(program)) File.SetAttributes(program, FileAttributes.ReadOnly);
            try { await Finish(Ide.ProjectService.MakeProject(made)); }
            catch (OperationCanceledException) { threw = "declined"; }
            // It has shown its box by now, and passes the error on for the log.
            catch (Exception e) when (how is 6 or 7 && e is IOException or UnauthorizedAccessException) { threw = "failed"; }
        }
        answer = given;
        if (File.Exists(program)) File.SetAttributes(program, FileAttributes.Normal);
        ScriptedFileDialogs.Clear();
        for (var i = 0; i < 3; i++) await Settle();
        var asked = string.Join(" | ", boxes.Skip(stood));
        var outcome = HexIDE.Projects.MakeOutcomes.Latest is { Ended.IsCompletedSuccessfully: true } latest ? latest.Ended.Result : null;
        var after = (Program: Stamp(program), Archive: Stamp(archive));
        var success = outcome?.ProgramPath is not null;
        File.AppendAllText(RandomStepsTests.LogPath, $"MAKE {Path.GetFileName(program)} {how}: {(success ? "made" : "not made: " + outcome)} {threw}; asked {asked}{(char)10}");

        // The project, its files and its windows, as they were.
        if (MemberPaths(made) != paths) wrong = ("MAKE LEFT A FILE POINTING ELSEWHERE", $"{MemberPaths(made)} where {paths} was");
        else if (files.FirstOrDefault(f => !File.Exists(f.Key) || File.ReadAllText(f.Key, Ansi) != f.Value) is { Key: not null } touched) wrong = ("MAKE CHANGED A FILE OF THE PROJECT", Path.GetFileName(touched.Key));
        else if (windows.FirstOrDefault(w => w.Key.Document.Text != w.Value.Text) is { Key: not null } shown) wrong = ("MAKE CHANGED A WINDOW'S TEXT", $"{shown.Key.Title}: {Difference(shown.Key.Document.Text, shown.Value.Text)}");
        else if (windows.FirstOrDefault(w => w.Key.IsModified != w.Value.IsModified && w.Value.IsModified) is { Key: not null } mark && !Known.Contains("makemark")) wrong = ("MAKE TOOK THE MARK OFF UNSAVED WORK", mark.Key.Title);
        else if (windows.FirstOrDefault(w => w.Value.Undo && !w.Key.Document.UndoStack.CanUndo) is { Key: not null } undo) wrong = ("MAKE LET THE UNDO LIST GO", undo.Key.Title);
        else if (Unsaved() is var still && string.Join(",", still.Order()) != string.Join(",", dirty.Order())) wrong = ("MAKE CHANGED WHAT COUNTS AS UNSAVED", $"[{string.Join(",", still.Order())}] where [{string.Join(",", dirty.Order())}] was");
        else if (designers.FirstOrDefault(d => d.Key.IsModified != d.Value) is { Key: not null } drawn && !Known.Contains("makemark")) wrong = ("make changed the mark of a designer", $"{drawn.Key.Title} was {drawn.Value}");
        // All of it made, or none of it.
        else if (!success && (before.Program != after.Program || before.Archive != after.Archive) && !Known.Contains("halfmade"))
            wrong = ("NOT MADE, YET SOMETHING WAS WRITTEN", $"{Path.GetFileName(program)} {(before.Program != after.Program ? "changed" : "same")}, archive {(before.Archive != after.Archive ? "changed" : "same")}; asked {asked}");
        else if (success && how == 8) wrong = ("made with the dialog cancelled", program);
        else if (threw == "failed" && !boxes.Skip(stood).Any(b => !b.Contains("replace", StringComparison.OrdinalIgnoreCase))) wrong = ("NOT MADE, AND NOT A WORD ABOUT IT", asked);
        else if (success && (!File.Exists(program) || !File.Exists(archive))) wrong = ("SAID TO BE MADE, BUT ISN'T THERE", Path.GetFileName(program));
        else if (success && new FileInfo(program).Length != new FileInfo(runner).Length) wrong = ("a made program isn't whole", $"{new FileInfo(program).Length} of {new FileInfo(runner).Length} bytes");
        else if (success && InArchive(made, archive) is { } different) wrong = ("THE MADE PROGRAM HOLDS OTHER CODE THAN THE WINDOWS SHOW", different);
        else if (Directory.GetFiles(folder, "*.tmp", SearchOption.AllDirectories).FirstOrDefault() is { } leftover) wrong = ("a make left a temporary file", Path.GetFileName(leftover));
        // A new or restored file has no mark until its window looks (#8610), so one that isn't as its window shows it may well get one.
        else if (windows.FirstOrDefault(w => w.Key.IsModified && !w.Value.IsModified && (w.Key.ModuleDefinition?.AbsolutePath ?? w.Key.FormDefinition?.AbsolutePath) is { } own
            && File.Exists(own) && Alike(w.Key.Document.Text, File.ReadAllText(own, Ansi))) is { Key: not null } added && !Known.Contains("makemark")) wrong = ("make marked a file nobody changed", added.Key.Title);
        // Until #8799 is mended, a tab's mark says nothing after this.
        if (success && Known.Contains("makemark")) marksUnsure = true;
        if (success) lastMade = program;
        Looked("a make beside a designer with unsaved work", designers.ContainsValue(true));
        Looked(success ? "a program made" : "a program not made", true);

        static string Stamp(string path) => File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks + "/" + new FileInfo(path).Length + "/" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))) : "none";
        string[] Unsaved() => [.. Ide.ProjectService.CaptureUnsavedWork().SelectMany(p => p.Documents).Where(d => d.Content is not null).Select(d => d.Name)];
    }

    private static string MemberPaths(ProjectDefinition project) => project.AbsolutePath + "; " + string.Join(", ", project.Forms.Select(f => f.Name + "=" + f.AbsolutePath)
        .Concat(project.Modules.Select(m => m.Name + "=" + m.AbsolutePath + (m.FormPart is { } part ? "/" + part.AbsolutePath : ""))));

    // Null when each member's code in the archive is what HexIDE holds, and its project file names just what is there.
    private string? InArchive(ProjectDefinition project, string archive)
    {
        using var zip = System.IO.Compression.ZipFile.OpenRead(archive);
        string Read(System.IO.Compression.ZipArchiveEntry entry) { using var reader = new StreamReader(entry.Open(), Encoding.UTF8, true); return reader.ReadToEnd(); }
        static string Flat(string text) => Unnamed(text).Replace("\r\n", "\n").TrimEnd();
        var listed = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".vbp", StringComparison.OrdinalIgnoreCase)) is { } projectFile ? Read(projectFile) : null;
        if (listed is null) return "no project file in it";
        foreach (var (name, code) in project.Forms.Select(f => (f.Name + ".frm", CodeOf(f, null))).Concat(project.Modules.Select(m => (m.Name + Extension(m), CodeOf(null, m)))))
        {
            if (zip.Entries.FirstOrDefault(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } entry) return name + " isn't in it: " + string.Join(", ", zip.Entries.Select(e => e.Name));
            if (!listed.Contains(name, StringComparison.OrdinalIgnoreCase)) return name + " isn't in its project file";
            if (!Flat(Read(entry)).EndsWith(Flat(code), StringComparison.Ordinal)) return $"{name}: {Difference(Flat(Read(entry)), Flat(code))}";
        }
        return zip.Entries.Count(e => Path.GetExtension(e.Name).ToLowerInvariant() is ".frm" or ".bas" or ".cls" or ".ctl" or ".pag") != project.Forms.Count + project.Modules.Count ? "it holds more files than the project: " + string.Join(", ", zip.Entries.Select(e => e.Name)) : null;

        string CodeOf(FormDefinition? form, ModuleDefinition? module) => Codes.FirstOrDefault(c => form is not null ? c.FormDefinition == form : c.ModuleDefinition == module)?.BufferBody ?? form?.Code ?? module!.Code;
    }

    // The sources in the last made program, run without a window by the runner itself.
    private async Task RunMade()
    {
        if (lastMade is null || !File.Exists(Path.ChangeExtension(lastMade, ".dll"))) return;
        var apart = Directory.CreateTempSubdirectory("hexide-made-").FullName;
        System.IO.Compression.ZipFile.ExtractToDirectory(Path.ChangeExtension(lastMade, ".dll"), apart);
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "standalone", "HexIDE.Standalone.exe")) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("--headless");
        start.ArgumentList.Add(Directory.GetFiles(apart, "*.vbp").Single());
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using (var limit = new CancellationTokenSource(20000))
            try { await process.WaitForExitAsync(limit.Token); } catch (OperationCanceledException) { process.Kill(); }
        File.AppendAllText(RandomStepsTests.LogPath, $"RAN {Path.GetFileName(lastMade)}: exit {(process.HasExited ? process.ExitCode : -1)}: {(await output).ReplaceLineEndings("|")} {(await errors).ReplaceLineEndings("|")}{(char)10}");
        Directory.Delete(apart, true);
        Looked("a made program run", true);
    }

    private bool reloadsWait;
    private string? groupFile;
    private bool later;
    // The entries of the recovery question already restored once; null where a crash's own question is answered.
    private HashSet<RecoveryItemViewModel>? tried;

    // The IDE dies with unsaved work, the person chooses Decide Later, works on, and restores the old work after that. Nothing
    // unsaved may be replaced, and no backup may go whose text isn't back (#8722). B: 0 types in the same file again, 1 changes a
    // form in its designer, 2 changes another file, 3 has two backups of the project, 4 changes nothing at all, 5 is 1 with the designer closed again,
    // 6 has two files in the backup and changes one, 7 saves the new work before the restore,
    // 8 only opens the form's designer.
    private async Task DecideLater(Step step)
    {
        // While a program runs, HexIDE asks before each edit, and a Cancel leaves nothing typed to look for.
        if (Ide.ProjectRunnerService.RunningProject is not null) { Ide.ProjectRunnerService.EndProject(); await Flow(); }
        if (Ide.Recovery.RunFolder is null) ((RecoveryService)Ide.Recovery).Begin().Should().BeTrue();
        var root = Path.GetDirectoryName(Ide.Recovery.RunFolder!)!;
        var file = groupFile ?? Project!.AbsolutePath!;
        var names = Projects.SelectMany(p => p.Forms).Where(f => f.AbsolutePath is not null).Select(f => f.Name).Concat(Projects.SelectMany(p => p.Modules).Where(m => m.AbsolutePath is not null).Select(m => m.Name)).ToArray();
        if (names.Length < 2) return;
        var (one, other, how) = (names[step.A % names.Length], names[(step.A + 1) % names.Length], step.B % 9);
        if (how is 1 or 5 or 8) one = Project!.Forms.FirstOrDefault(f => f.AbsolutePath is not null)?.Name ?? one;
        var offers = (RecoveryOffers)Ide.RecoveryOffers;
        var waiting = (System.Collections.IList)typeof(RecoveryOffers).GetField("waiting", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(offers)!;
        if (waiting.Count > 0) return;

        await TypeInto(one, "'old ");
        if (how == 6) await TypeInto(other, "'also ");
        var backups = new List<Dictionary<string, string>> { Unsaved() };
        RecoveryRun.Begin(root, 4243, DateTime.UtcNow.AddMinutes(-9)).Write(Ide.ProjectService.CaptureUnsavedWork(), DateTime.UtcNow.AddMinutes(-2));
        if (how == 3)
        {
            await TypeInto(one, "'second ");
            backups.Add(Unsaved());
            RecoveryRun.Begin(root, 4244, DateTime.UtcNow.AddMinutes(-8)).Write(Ide.ProjectService.CaptureUnsavedWork(), DateTime.UtcNow.AddMinutes(-1));
        }
        foreach (var closed in Codes.ToArray()) atOpen.Remove(closed);
        Ide.ProjectManager.UnloadAllProjects();
        await Settle();
        typeof(RecoveryOffers).GetField("detected", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(offers, false);
        try
        {
            (later, tried) = (true, []);
            await Finish(Ide.ProjectService.OpenProject(file));
            for (var i = 0; i < 5; i++) await Settle();
            if (Project is null) { crashed = ("the project did not open after the crash", string.Join(" | ", boxes)); return; }
            var offered = waiting.Count;
            // What the opening itself changed isn't anybody's work.
            var opened = Unsaved();

            if (how == 8 && Project.Forms.FirstOrDefault(f => f.Name == one) is { } looked) { Ide.EditorService.EditForm(looked); for (var i = 0; i < 3; i++) await Settle(); }
            if (how is 0 or 6 or 7) await TypeInto(one, "'NEW ");
            if (how == 7) { AnswerNewFiles(); await Finish(Ide.ProjectService.SaveAllProjects(false)); await Settle(); }
            else if (how is 1 or 5 && Project.Forms.FirstOrDefault(f => f.Name == one) is { } drawn)
            {
                Ide.EditorService.EditForm(drawn);
                await Settle();
                if (Ide.DocumentDockService.ActiveDocument is FormEditViewModel design) design.SelectedComponent = design.AllComponents[0];
                await Settle();
                if (Row(HexIDE.Runtime.Components.VBProperties.CaptionProperty) is { } caption) caption.Value = "NEW " + step.A;
                await Settle();
                if (how == 5)
                {
                    foreach (var open in Ide.DocumentDockService.OpenDocuments.ToArray()) { if (open is CodeEditorViewModel shut) atOpen.Remove(shut); Ide.DocumentDockService.CloseDocument(open); }
                    await Settle();
                }
            }
            else if (how == 2) await TypeInto(other, "'NEW ");
            var mine = Unsaved().Where(d => opened.GetValueOrDefault(d.Key) != d.Value).ToDictionary(d => d.Key, d => d.Value);

            later = false;
            await Finish(Ide.RecoveryOffers.ShowPendingAsync());
            for (var i = 0; i < 5; i++) await Settle();
            ownWrites = true;
            Looked("work restored after Decide Later", offered > 0);
            // A text the restore put in place starts an undo list of its own.
            foreach (var restored in Codes.Where(v => !v.Document.UndoStack.CanUndo)) atOpen[restored] = restored.BufferBody;

            var now = Unsaved();
            string Now(string name) => now.GetValueOrDefault(name) ?? (Projects.SelectMany(p => p.Forms).Select(f => (f.Name, f.AbsolutePath)).Concat(Projects.SelectMany(p => p.Modules).Select(m => (m.Name, m.AbsolutePath))).FirstOrDefault(m => m.Name == name).AbsolutePath is { } at ? File.ReadAllText(at, Ansi) : "");
            if (mine.FirstOrDefault(m => Now(m.Key) != m.Value) is { Key: not null } replaced)
                crashed = ("RESTORING REPLACED UNSAVED WORK", $"{replaced.Key}: {Difference(Now(replaced.Key), replaced.Value)}; asked: {string.Join(" | ", boxes)}");
            // What isn't back must still be waiting.
            var missing = backups.Count(b => b.Any(d => Now(d.Key) != d.Value));
            if (missing > waiting.Count)
                crashed ??= ("A BACKUP IS GONE AND ITS TEXT ISN'T BACK", $"{missing} of {backups.Count} not back, {waiting.Count} waiting; asked: {string.Join(" | ", boxes)}");
            if (how == 7 && !Directory.EnumerateFiles(Path.GetDirectoryName(file)!, "*", SearchOption.AllDirectories).Any(f => File.ReadAllText(f, Ansi).Contains("'NEW ")))
                crashed ??= ("SAVED WORK IS NOT IN ITS FILE AFTER A RESTORE", $"{one}; asked: {string.Join(" | ", boxes)}");
            // Where nothing unsaved is in the way, the work comes back, also beside a file that has some.
            if (backups.Count == 1 && backups[0].FirstOrDefault(d => !mine.ContainsKey(d.Key) && Now(d.Key) != d.Value) is { Key: not null } kept)
                crashed ??= ("a restore over nothing unsaved didn't bring the work back", $"{kept.Key}: {Difference(Now(kept.Key), kept.Value)}; asked: {string.Join(" | ", boxes)}");
        }
        finally
        {
            (later, tried) = (false, null);
            foreach (var left in waiting.Cast<object>().ToArray()) typeof(RecoveryOffers).GetMethod("Resolve", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(offers, [left]);
        }

        Dictionary<string, string> Unsaved() => Ide.ProjectService.CaptureUnsavedWork().SelectMany(p => p.Documents).Where(d => d.Content is not null).ToDictionary(d => d.Name, d => d.Content!.Text);
    }

    private async Task TypeInto(string member, string typed)
    {
        if (Projects.SelectMany(p => p.Forms).FirstOrDefault(f => f.Name == member) is { } form) Ide.EditorService.EditCode(form);
        else if (Projects.SelectMany(p => p.Modules).FirstOrDefault(m => m.Name == member) is { } module) Ide.EditorService.EditCode(module);
        await Settle();
        if (View is not { } view) return;
        foreach (var opened in Codes.Where(v => !v.Document.UndoStack.CanUndo)) atOpen[opened] = opened.BufferBody;
        var area = view.ActiveTextArea;
        area.Focus();
        area.ClearSelection();
        area.Caret.Offset = area.Document.TextLength;
        foreach (var letter in typed) { input.TextInput(letter.ToString()); RunJobs(); }
        await Settle();
    }

    // One file, however its path is written.
    private static bool Same(string? a, string? b) => a is null || b is null ? a == b : string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    private async Task Crash(Step step)
    {
        if (Ide.Recovery.RunFolder is null) ((RecoveryService)Ide.Recovery).Begin().Should().BeTrue();
        var root = Path.GetDirectoryName(Ide.Recovery.RunFolder!)!;
        var captured = Ide.ProjectService.CaptureUnsavedWork();
        var file = Project!.AbsolutePath;
        var expected = Project!.Forms.Select(f => (f.Name, Path: f.AbsolutePath)).Concat(Project!.Modules.Select(m => (m.Name, Path: m.AbsolutePath)))
            .ToDictionary(m => m.Name, m => (m.Path, Text: captured.SelectMany(p => p.Documents).FirstOrDefault(d => d.Name == m.Name)?.Content?.Text
                ?? File.ReadAllText(m.Path!, Ansi)));
        boxes.RemoveAll(b => b == "restore?");
        RecoveryRun.Begin(root, 4242, DateTime.UtcNow.AddMinutes(-5)).Write(captured, DateTime.UtcNow);
        // Now and then a file with unsaved work is gone by then. Its work comes back as a new file.
        if (file is null && step.B % 4 == 0 && captured.SelectMany(p => p.Documents).FirstOrDefault(d => d.Content is not null && expected.GetValueOrDefault(d.Name).Path is not null) is { } without)
        {
            File.Delete(expected[without.Name].Path!);
            expected[without.Name] = (null, expected[without.Name].Text);
            Looked("a file gone before the restore", true);
            fileGone = true;
        }

        foreach (var closed in Codes.ToArray()) atOpen.Remove(closed);
        Ide.ProjectManager.UnloadAllProjects();
        await Settle();
        // A fresh start looks for dead runs once; this window has looked already.
        typeof(RecoveryOffers).GetField("detected", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Ide.RecoveryOffers, false);
        var asked = boxes.Count;
        if (file is not null) await Finish(Ide.ProjectService.OpenProject(file));
        // One that was never saved is offered at the start.
        else { await Finish(Ide.RecoveryOffers.OfferAtStartAsync()); Looked("a never-saved project after a crash", true); }
        for (var i = 0; i < 5; i++) await Settle();
        ownWrites = true;
        if (Project is null) { crashed = ("the project did not open after the crash", string.Join(" | ", boxes.Skip(asked))); return; }

        var now = Ide.ProjectService.CaptureUnsavedWork().SelectMany(p => p.Documents).ToList();
        var members = Project.Forms.Select(f => (f.Name, Path: f.AbsolutePath)).Concat(Project.Modules.Select(m => (m.Name, Path: m.AbsolutePath))).ToList();
        foreach (var (name, was) in expected)
        {
            if (members.All(m => m.Name != name)) { crashed = ("restoring lost a file", $"{name}; there now: {string.Join(", ", members)}; asked: {string.Join(" | ", boxes.Skip(asked))}"); return; }
            var text = now.FirstOrDefault(d => d.Name == name)?.Content?.Text ?? File.ReadAllText(members.First(m => m.Name == name).Path!, Ansi);
            if (text != was.Text) { crashed = ("restoring lost what was typed", $"{name}: {Difference(text, was.Text)}; asked: {string.Join(" | ", boxes.Skip(asked))}"); return; }
        }
        // Unsaved work must come back to its own file, or the next save writes it over another.
        if (members.FirstOrDefault(m => m.Path is not null && now.Any(d => d.Name == m.Name && d.Content is not null)
                && expected.TryGetValue(m.Name, out var e) && !Same(e.Path, m.Path)) is { Name: not null } moved)
        {
            crashed = ("RESTORED INTO ANOTHER FILE", $"{moved.Name} was {expected[moved.Name].Path ?? "never saved"} and is now {moved.Path}, which holds {File.ReadAllText(moved.Path!, Ansi).Length} characters of other code");
            return;
        }
        // One removed since the last save comes back, since only documents are restored. A second copy of one that's there must not.
        if (members.FirstOrDefault(m => !expected.ContainsKey(m.Name) && expected.Values.Any(e => e.Path is not null && Same(e.Path, m.Path))) is { Name: not null } second)
            crashed = ("restoring left the old copy beside the new one", $"{second}; there now: {string.Join(", ", members)}");
    }

    // In the Properties window, as a person does: the (Name) row of what the active tab shows.
    private async Task Rename(Step step)
    {
        ownWrites = true;
        if (Ide.DocumentDockService.ActiveDocument is FormEditViewModel designer) designer.SelectedComponent = designer.AllComponents[0];
        await Settle();
        if (Row(HexIDE.Runtime.Components.VBProperties.NameProperty) is { } row) row.Value = step.B % 8 is var n && n < 6 ? "Name" + n : n == 6 ? "Module1" : "Class1";
    }

    private PropertyViewModel? Row(object property) => Ide.Root.Properties.Properties.OfType<PropertyViewModel>()
        .FirstOrDefault(p => ReferenceEquals(p.PropertyClass, property));

    // ── What must always hold ──────────────────────────────────────────────────────────────────

    private IEnumerable<CodeEditorViewModel> Codes => Ide.DocumentDockService.OpenDocuments.OfType<CodeEditorViewModel>();

    private bool IsShared(string path) => Projects.SelectMany(p => p.Modules).Count(m => m.AbsolutePath == path) > 1;

    private static string? PathOf(CodeEditorViewModel vm) => vm.ModuleDefinition?.AbsolutePath ?? vm.FormDefinition?.AbsolutePath;

    private HexIDE.Runtime.Debugging.IDebugController Debugger => Ide.DebugController;

    private static readonly string[] Immediates =
    [
        "?n", "?s & \"x\"", "?small + 1", "?big", "?v", "?arr(2)", "?p.B", "?col.Count", "?obj Is Nothing", "?Total", "?1/0", "?nosuch", "?)", "", "   ", "'a comment",
        "small = 7", "big = 2.5", "s = \"new\"", "Total = 100", "p.A = 3", "arr(1) = 9", "v = Null", "Print n; s", "Debug.Print n", "?n = 1", "?i", "?mCount", "?Now", "x = 1", "End", "?Work(1, \"a\")",
    ];

    private static readonly string[] Watched = ["n", "s", "small", "big", "flag", "v", "arr(2)", "p.B", "Total", "i", "sum", "mCount", "n > 1", "Len(s)", "nosuch", "small * 2 +", "obj", "col.Count", "d", "c"];

    // Since the last stop a value was assigned, after which Locals and Watches keep the old one until the next (#8440).
    private bool assigned;
    // Nothing has changed what the program does: no assignment, no statement skipped to, no edit.
    private bool undisturbed;
    private int clicks, printedFrom;
    private string codeAtStart = "";
    private string AllCode() => string.Concat(Codes.OrderBy(v => v.Title, StringComparer.Ordinal).Select(v => v.BufferBody)).Length + "|" + string.Concat(Projects.SelectMany(p => p.Forms.Select(f => f.Code).Concat(p.Modules.Select(m => m.Code))));
    private string said = "";
    private int pausesSeen;

    private void Start(ProjectDefinition project, bool stepInto)
    {
        Begin(project);
        Ide.ProjectRunnerService.RunProject(project, stepInto);
    }

    private void Begin(ProjectDefinition project)
    {
        undisturbed = File.Exists(Path.Combine(folder, "Module1.bas")) && File.ReadAllText(Path.Combine(folder, "Module1.bas"), Ansi) == DebugBas && project.Forms.Count == 1 && project.Forms[0].Code.Contains("P:click\"; n; mCount", StringComparison.Ordinal)
            && project.Forms[0].Code.StartsWith("Option Explicit", StringComparison.Ordinal) && DebugFrm.EndsWith(project.Forms[0].Code, StringComparison.Ordinal) && project.Modules.Any(m => m.Name == "Module1" && DebugBas.EndsWith(m.Code, StringComparison.Ordinal))
            // Nor anything else changed: unfinished code in another module keeps the program from starting.
            && project.Modules.Count == 3 && project.Modules.All(m => m.Name == "Module1" || m.Name == "Class1" && (Cls + Longer(true)).EndsWith(m.Code, StringComparison.Ordinal) || m.Name == "UserControl1" && Ctl.EndsWith(m.Code, StringComparison.Ordinal));
        (clicks, assigned) = (0, false);
        codeAtStart = AllCode();
        printedFrom = Ide.Root.Immediate.Document.TextLength;
    }

    // Until the program stops, ends, or waits for something to happen.
    private async Task Flow()
    {
        assigned = false;
        for (var i = 0; i < 25; i++)
        {
            await Settle();
            if (Debugger.State != HexIDE.Runtime.Debugging.DebugState.Running) return;
        }
    }

    // The way of the undisturbed program through its lines, learned once by stepping into everything.
    private static List<(string Module, int Line, int Depth)>? way;
    private const int Lost = -2, Ends = -3;
    // A form's lines count from the top of its file, so they move when its header grows or shrinks.
    private static int wayHeader;

    private int HeaderLines(ProjectDefinition project)
    {
        if (project.Forms.FirstOrDefault() is not { AbsolutePath: { } path } form) return -1;
        var text = Ide.ProjectService.CaptureUnsavedWork().SelectMany(p => p.Documents).FirstOrDefault(d => d.Name == form.Name)?.Content?.Text ?? (File.Exists(path) ? File.ReadAllText(path, Ansi) : "");
        return text.Count(c => c == '\n') - form.Code.Count(c => c == '\n');
    }

    // Where on that way the program is, or must stop next.
    private int at = Lost;

    private async Task LearnTheWay(ProjectDefinition project)
    {
        // A breakpoint on a declaration would put that line on the way, for every run after this one.
        if (way is not null && wayHeader == HeaderLines(project)) return;
        if (Ide.BreakpointService.All().Any(b => b.Value.Count > 0) || Ide.Root.Watches.Service.Watches.Any(w => w.Type != HexIDE.Debugging.WatchType.Expression)) return;
        Start(project, true);
        if (!undisturbed) { Ide.ProjectRunnerService.EndProject(); await Flow(); return; }
        await Flow();
        var learned = new List<(string, int, int)>();
        while (Debugger.State == HexIDE.Runtime.Debugging.DebugState.Paused && learned.Count < 600)
        {
            learned.Add((Debugger.CurrentStop!.Value.Module, Debugger.CurrentStop.Value.Line, Debugger.GetCallStack().Count));
            Ide.ProjectRunnerService.StepIntoProject();
            await Flow();
        }
        if (learned.Count > 1) (way, wayHeader) = (learned, HeaderLines(project));
        Ide.ProjectRunnerService.EndProject();
        await Flow();
        string Lined(string text, int line) => text.Split((char)10).ElementAtOrDefault(line - 1)?.Trim() ?? "none";
        if (learned.FirstOrDefault(l => l.Item1 == "Form1") is { Item1: not null } first && project.Forms.FirstOrDefault(f => f.Name == "Form1") is { AbsolutePath: { } formFile } shownForm)
            File.AppendAllText(RandomStepsTests.LogPath, $"First stop: Form1:{first.Item2}; header {HeaderLines(project)}; on disk '{Lined(File.ReadAllText(formFile, Ansi), first.Item2)}'; in the window '{Lined(Codes.FirstOrDefault(c => c.FormDefinition == shownForm)?.Document.Text ?? "not open", first.Item2)}'" + (char)10);
        File.AppendAllText(RandomStepsTests.LogPath, $"The way: {learned.Count} lines, {string.Join(" ", learned.Take(60).Select(l => $"{l.Item1[..1]}{l.Item2}/{l.Item3}"))}\n");
    }

    // A step from where the program stopped. With no program running each of the three starts one and stops at its first line.
    private async Task StepFrom(ProjectDefinition project, Func<(string Module, int Line, int Depth), (string Module, int Line, int Depth), bool> stops)
    {
        if (Ide.ProjectRunnerService.RunningProject is null)
        {
            await LearnTheWay(project);
            Begin(project);
            Expect((_, _) => true, true);
        }
        else if (Debugger.State == HexIDE.Runtime.Debugging.DebugState.Paused && Debugger.CurrentStop is { HasStatement: true }) Expect(stops);
        else at = Lost;
    }

    private string? LineOf(string module, int line)
    {
        var path = Projects.SelectMany(p => p.Forms.Where(f => f.Name == module).Select(f => f.AbsolutePath).Concat(p.Modules.Where(m => m.Name == module).Select(m => m.AbsolutePath))).FirstOrDefault();
        return path is null ? null : File.ReadLines(path, Ansi).ElementAtOrDefault(line - 1);
    }

    // The next place on the way that the command stops at, or an earlier line with a breakpoint.
    private void Expect(Func<(string Module, int Line, int Depth), (string Module, int Line, int Depth), bool> stops, bool start = false)
    {
        var from = start ? -1 : at;
        if (way is null || !undisturbed || from <= Lost || wayHeader != HeaderLines(Project!) || Ide.Root.Watches.Service.Watches.Any(w => w.Type != HexIDE.Debugging.WatchType.Expression)) { at = Lost; return; }
        var marked = Ide.BreakpointService.All().SelectMany(b => b.Value.Select(line => (b.Key.Name, line))).ToHashSet();
        // A breakpoint also stops at a declaration, of a procedure or a variable, which Step Into passes over.
        if (marked.Any(m => LineOf(m.Name, m.line) is { Length: > 0 } && !way.Any(w => w.Module == m.Name && w.Line == m.line))) { at = Lost; return; }
        var now = from < 0 ? default : way[from];
        for (at = from + 1; at < way.Count; at++)
            if (stops(way[at], now) || marked.Contains((way[at].Module, way[at].Line))) return;
        at = Ends;
    }

    private const string Prints = "P: 1  4.33333333333333 |P: 2  11 |P: 3  19.5 |P:done 6  1 ";

    private async Task<(string Kind, string Detail)?> DebugCheck()
    {
        var paused = Debugger.State == HexIDE.Runtime.Debugging.DebugState.Paused;
        var where = Debugger.CurrentStop is { } stop ? $"{stop.Module}:{stop.Line} ({stop.Reason})" : "no stop";
        var running = Ide.ProjectRunnerService.RunningProject is not null;
        // An edit the run takes changes what it does from here on.
        if (undisturbed && running && Codes.Any(v => v.IsModified)) undisturbed = false;
        if (undisturbed && running)
        {
            var printed = string.Join("|", Ide.Root.Immediate.Document.Text[Math.Min(printedFrom, Ide.Root.Immediate.Document.TextLength)..].Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith("P:")));
            var whole = Prints + string.Concat(Enumerable.Range(0, clicks).Select(c => $"|P:click 10  {c + 2} "));
            if (!whole.StartsWith(printed, StringComparison.Ordinal)) return ("stopping changed what the program prints", $"[{printed}] where [{whole}] was expected, at {where}");
        }
        if (!paused)
        {
            if (undisturbed && running && at >= 0) return ("ran past a place where it must stop", $"{way![at].Module}:{way[at].Line} at depth {way[at].Depth}; breakpoints {string.Join(" ", Ide.BreakpointService.All().Select(b => b.Key.Name + ":" + string.Join(",", b.Value)))}");
            Looked("ran to its end as foretold", undisturbed && running && at == Ends);
            if (Ide.Root.Locals.Roots.Count > 0) return ("Locals shows values while nothing is stopped", where);
            if (!running && open.Any(w => w is not DialogWindow && !ReferenceEquals(w, window) && w.IsVisible)) return ("a form of the program is still open after it ended", Windows());
            return null;
        }
        pausesSeen++;
        if (undisturbed && at != Lost && Debugger.CurrentStop is { } here)
        {
            var must = at == Ends ? "it should have run to its end" : $"{way![at].Module}:{way[at].Line} at depth {way[at].Depth}";
            if (at == Ends || (here.Module, here.Line, Debugger.GetCallStack().Count) != way![at]) return ("stopped in another place than it must", $"at {where}, depth {Debugger.GetCallStack().Count}, where {must}");
            Looked("a stop where it was foretold", true);
        }
        Looked("a program stopped", true);
        if (!running) return ("stopped, but no project is running", where);
        if (Debugger.GetLocals() is { } scope && !assigned)
        {
            var shown = Ide.Root.Locals.Roots.Select(n => (Name: n.Expression, n.Value, Type: n.TypeName)).ToList();
            var fresh = scope.Locals.Where(n => n.TruncatedRemaining == 0).Select(n => (n.Name, n.Value, Type: n.TypeName)).ToList();
            if (!shown.Take(fresh.Count).SequenceEqual(fresh)) return ("Locals shows something else than the program holds", $"at {where}: [{string.Join(", ", shown.Except(fresh))}] where [{string.Join(", ", fresh.Except(shown))}]");
            foreach (var node in scope.Locals.Where(n => !n.HasChildren && n.TruncatedRemaining == 0 && n.Name.All(ch => char.IsLetterOrDigit(ch) || ch == '_')))
            {
                var value = await Debugger.EvaluateWatchAsync(node.Name);
                if (node.Value != "Nothing" && (value is not { Ok: true } || value.Node.Value != node.Value)) return ("Locals and a watch differ", $"at {where}: {node.Name} is [{node.Value}] ({node.TypeName}) in Locals and [{value?.Node.Value}] ({value?.TypeName}, shown as [{value?.Display}]) as a watch");
                Looked("a local compared with a watch", true);
            }
        }
        if (!assigned)
            foreach (var row in Ide.Root.Watches.Rows)
            {
                var now = await Debugger.EvaluateScopedWatchAsync(row.Watch.Expression, row.Watch.Context);
                if (now is { Ok: true } && row.Value != now.Display) return ("a watch shows an old value", $"at {where}: {row.Expression} shows [{row.Value}] where [{now.Display}]");
                Looked("a watch at a stop", now is { Ok: true });
            }
        if (Debugger.CurrentStop is { HasStatement: true } top)
        {
            if (Debugger.GetCallStack() is { Count: > 0 } calls && (calls[0].Module != top.Module || calls[0].Line != top.Line)) return ("the call stack's top is not where the program stopped", $"{calls[0].Module}:{calls[0].Line} where {where}");
        }
        return null;
    }

    private (string Kind, string Detail)? Check()
    {
        if (log.Take() is { } logged && !Known.Contains("logged") && !(fileGone && logged.Contains("MemberNotFound"))) return ("logged", logged);
        if (crashed is { } bad && !Known.Contains(bad.Kind.StartsWith("restoring left") ? "oldcopy" : bad.Kind.StartsWith("RESTORED INTO") ? "wrongfile" : "none")) return bad;
        crashed = null;
        if (wrong is { } close) return close;
        // HexIDE hides the designers itself while a program runs.
        if (!Known.Contains("unseen") && Ide.ProjectRunnerService.RunningProject is null && Ide.DocumentDockService.OpenDocuments.FirstOrDefault(d => !Ide.DocumentDockService.AllTabs.Contains(d)) is { } unseen) return ("an open document has no tab", unseen.Title ?? "");
        // A reload waits until the program has ended, and lets the undo history go when it comes.
        if (Ide.ProjectRunnerService.RunningProject is not null) reloadsWait = true;
        foreach (var vm in Codes)
        {
            if (reloadsWait && !vm.Document.UndoStack.CanUndo && !vm.IsModified) atOpen[vm] = vm.BufferBody;
            if (!atOpen.ContainsKey(vm)) atOpen[vm] = codeBefore.GetValueOrDefault((object?)vm.ModuleDefinition ?? vm.FormDefinition!, vm.BufferBody);
            // A member's attribute lines are folded away and only the IDE writes them, so nobody would see one damaged.
            if (!Known.Contains("hidden") && vm.Document.Text.Split('\n').FirstOrDefault(l => l.Contains(".VB_") && !System.Text.RegularExpressions.Regex.IsMatch(l, @"^Attribute \w+\.VB_\w+ = ")) is { } hurt)
                return ("A HIDDEN ATTRIBUTE LINE IS DAMAGED", $"{vm.Title}: {hurt.TrimEnd()}");
            if (PathOf(vm) is not { } path || copiesMayDiffer && IsShared(path)) continue;
            var file = File.ReadAllText(path, Ansi);
            var same = Alike(vm.Document.Text, file);
            if (!marksUnsure && !vm.IsModified && !same && declined.GetValueOrDefault(path) != file && Ide.ProjectRunnerService.RunningProject is null)
            {
                // What decides whether closing the project asks. With no answer here either, the work would go without a question.
                Ide.ProjectService.CaptureUnsavedWork();
                var asks = vm.ModuleDefinition is { } m ? Ide.ProjectService.HasUnsavedChanges(m) : Ide.ProjectService.HasUnsavedChanges(vm.FormDefinition!);
                if (!asks && !Known.Contains("stale")) return ("UNSAVED AND NOBODY KNOWS", $"{vm.Title}: {Difference(vm.Document.Text, file)}");
                if (!Known.Contains("mark")) return ("only the mark is missing", $"{vm.Title}: {Difference(vm.Document.Text, file)}");
                continue;
            }
            // The backup's tick, every five seconds, is what takes a mark off again once the text is back.
            if (vm.IsModified && same) Ide.ProjectService.CaptureUnsavedWork();
            if (!marksUnsure && vm.IsModified == same && (same || declined.GetValueOrDefault(path) != file && Ide.ProjectRunnerService.RunningProject is null))
                return (same ? "marked but the same as its file" : "not marked but different from its file",
                    $"{vm.Title}: {Difference(vm.Document.Text, file)}");
        }
        foreach (var designer in Ide.DocumentDockService.OpenDocuments.OfType<FormEditViewModel>())
        {
            // The designer and the code window show one form: the same controls, and the menus in the same order.
            var twin = Codes.FirstOrDefault(v => designer.FormDefinition is { } f && (ReferenceEquals(v.FormDefinition, f) || ReferenceEquals(v.ModuleDefinition?.FormPart, f)));
            if (twin is null) continue;
            var written = System.Text.RegularExpressions.Regex.Matches(twin.Document.Text[..twin.BufferPrefixLength], @"^\s*Begin (\w+\.\w+) (\w+)", System.Text.RegularExpressions.RegexOptions.Multiline);
            var inText = string.Join(" ", written.Select(m => m.Groups[2].Value).Order());
            var onScreen = string.Join(" ", designer.AllComponents.Select(c => c.Instance.GetPropertyOrDefault(HexIDE.Runtime.Components.VBProperties.NameProperty)).Order());
            if (inText != onScreen) return ("the designer and the code window hold different controls", $"{designer.Title}: designer [{onScreen}], code window [{inText}]");
            var menusInText = string.Join(" ", written.Where(m => m.Groups[1].Value == "VB.Menu").Select(m => m.Groups[2].Value));
            var menusOnScreen = string.Join(" ", designer.TopLevelMenu.SelectMany(m => MenuNames(m.Instance)));
            Looked("menus of a form in both windows", menusOnScreen.Length > 0);
            if (menusInText != menusOnScreen) return ("the designer and the code window hold different menus", $"{designer.Title}: designer [{menusOnScreen}], code window [{menusInText}]");
        }
        foreach (var page in Ide.DocumentDockService.OpenDocuments.OfType<RelatedDocumentEditorViewModel>())
        {
            if (page.RelatedDocument?.AbsolutePath is not { } where) continue;
            var same = File.ReadAllText(where) == page.Document.Text;
            Looked("carried file with unsaved text", !same);
            if (page.IsDirty == same || page.IsModified != page.IsDirty)
                return ("a carried file's mark is wrong", $"{page.Title}: marked {page.IsModified}, dirty {page.IsDirty}, same as its file {same}");
        }
        return null;
    }

    private static IEnumerable<string> MenuNames(HexIDE.Runtime.Components.ComponentInstance menu) =>
        new[] { menu.GetPropertyOrDefault(HexIDE.Runtime.Components.VBProperties.NameProperty) ?? "" }
            .Concat((menu.GetPropertyOrDefault(HexIDE.VisualDesigner.MenuPropertyNames.SubItemsProperty) ?? []).SelectMany(MenuNames));

    /// <summary>How often a check met what it is there for, since a check that never does passes everything.</summary>
    public static readonly Dictionary<string, int> Seen = [];

    private static void Looked(string at, bool met) => Seen[at] = Seen.GetValueOrDefault(at) + (met ? 1 : 0);

    private int menuSeed, menuShown;

    private static readonly string[] MenuCaptions = ["&File", "-", "Say \"hi\"", "Caf\u00e9", "E&xit", "A && B", " lead", "\u2013 dash"];

    private void EditMenus(MenuEditorViewModel menus)
    {
        var random = new Random(menuSeed);
        var did = new List<string>();
        for (var n = 1 + random.Next(5); n > 0; n--)
        {
            menus.SelectedMenu = menus.FlatMenu[random.Next(menus.FlatMenu.Count)];
            var what = random.Next(10);
            did.Add(new[] { "add", "add", "add", "insert", "delete", "right", "left", "up", "down", "change" }[what]);
            switch (what)
            {
                case < 3:
                    menus.SelectedMenu = menus.FlatMenu[^1];
                    (menus.SelectedMenu.Caption, menus.SelectedMenu.Name) = (MenuCaptions[random.Next(MenuCaptions.Length)], "mnu" + random.Next(30));
                    if (random.Next(2) == 0) menus.MoveRight();
                    break;
                case 3:
                    menus.Insert();
                    (menus.SelectedMenu!.Caption, menus.SelectedMenu.Name) = (MenuCaptions[random.Next(MenuCaptions.Length)], "mnu" + random.Next(30));
                    break;
                case 4: menus.Delete(); break;
                case 5: menus.MoveRight(); break;
                case 6: menus.MoveLeft(); break;
                case 7: menus.MoveUp(); break;
                case 8: menus.MoveDown(); break;
                default:
                    if (menus.SelectedMenu == menus.FlatMenu[^1]) break;
                    menus.SelectedMenu.Caption = MenuCaptions[random.Next(MenuCaptions.Length)];
                    menus.SelectedMenu.IsEnable = random.Next(2) == 0;
                    break;
            }
        }
        boxes.Add("menus: " + string.Join("+", did));
    }

    private async Task<(string Kind, string Detail)?> AtTheEnd()
    {
        if (Debug)
        {
            if (Ide.ProjectRunnerService.RunningProject is not null) Ide.ProjectRunnerService.EndProject();
            await Flow();
            // Before the first program runs, the debugger's state says nothing.
            if (Ide.ProjectRunnerService.RunningProject is not null || codeAtStart.Length > 0 && Debugger.State != HexIDE.Runtime.Debugging.DebugState.Stopped)
                return ("the program did not end", $"{Debugger.State}; {Windows()}");
            if (await DebugCheck() is { } left) return (left.Kind + ", after ending it", left.Detail);
        }
        // The crash backup holds what isn't saved.
        var backup = Ide.ProjectService.CaptureUnsavedWork();
        foreach (var vm in Codes.Where(v => v.IsModified))
        {
            var name = vm.ModuleDefinition?.Name ?? vm.FormDefinition!.Name;
            var kept = backup.FirstOrDefault(p => p.Name == vm.Identity.Project.Name)?.Documents.FirstOrDefault(d => d.Name == name)?.Content?.Text;
            if (kept is null || !Alike(vm.Document.Text, kept)) return ("the backup differs from the window", $"{vm.Title}: {Difference(kept ?? "(nothing)", vm.Document.Text)}");
        }

        // Undoing everything gives the code from when the window opened, and redoing it all gives the end back.
        foreach (var vm in Codes.ToArray())
        {
            Ide.DocumentDockService.TryActivateAny(t => ReferenceEquals(t, vm));
            await Settle();
            if (View is not { } view) continue;
            view.ActiveTextArea.Focus();
            // With something still to redo, redoing everything goes further than where the steps ended.
            var (before, body, ended) = (vm.Document.Text, vm.BufferBody, !vm.Document.UndoStack.CanRedo);
            Repeat(vm, RawInputModifiers.Control);
            await Settle();
            if (Unnamed(vm.BufferBody) != Unnamed(atOpen[vm])) return ("undoing everything differs from the start", $"{vm.Title}: {Difference(vm.BufferBody, atOpen[vm])}");
            var redone = vm.Document.UndoStack.CanRedo;
            Repeat(vm, RawInputModifiers.Control | RawInputModifiers.Shift);
            await Settle();
            if (redone && ended && !ownWrites && vm.BufferBody != body) return ("redoing everything differs from the end", $"{vm.Title}: {Difference(vm.BufferBody, body)}");
            if (redone && Check() is { } undone) return (undone.Kind + ", after undoing and redoing everything", undone.Detail);
            if (redone && !vm.Document.Text.StartsWith(before[..Math.Min(vm.BufferPrefixLength, before.Length)], StringComparison.Ordinal))
                return ("the header changed after undo and redo", vm.Title);
        }

        // What's saved and opened again is what was on the screen.
        AnswerNewFiles();
        await Finish(Ide.ProjectService.SaveAllProjects(false));
        await Settle();
        if (Check() is { } unsaved) return (unsaved.Kind + ", after saving everything", unsaved.Detail);
        var shown = Codes.Where(v => !IsShared(PathOf(v)!)).ToDictionary(v => PathOf(v)!, v => v.Document.Text);
        foreach (var (path, text) in shown)
            if (!Known.Contains("hidden") && Misplaced(File.ReadAllText(path, Ansi)) is { } misplaced) return ("AN ATTRIBUTE LINE NAMES ANOTHER MEMBER", Path.GetFileName(path) + ": " + misplaced);
            else if (!Alike(text, File.ReadAllText(path, Ansi))) return ("the saved file differs from the window", Path.GetFileName(path) + ": " + Difference(File.ReadAllText(path, Ansi), text));
        Func<string> Members = () => string.Join(", ", Projects.SelectMany(p => p.Forms).Select(f => $"{f.Owner.Name}.{f.Name}={Path.GetFileName(f.AbsolutePath)}")
            .Concat(Projects.SelectMany(p => p.Modules).Select(m => $"{m.Owner.Name}.{m.Name}={Path.GetFileName(m.AbsolutePath)}")).Order());
        // A shared file's name can differ between the projects until they're opened again, so only the files are compared.
        if (Shared || groupFile is not null) Members = () => string.Join(", ", Projects.SelectMany(p => p.Forms.Select(f => f.AbsolutePath).Concat(p.Modules.Select(m => m.AbsolutePath)).Select(f => p.Name + "." + Path.GetFileName(f))).Order());
        var members = Members();
        var projectFile = groupFile ?? (Shared ? Path.Combine(folder, "Group1.vbg") : Project!.AbsolutePath!);
        // Declined, as with two changed copies of a shared file: everything stays open, so nothing is lost and nothing can be compared.
        try { await Finish(Ide.ProjectService.UnloadAllProjects()); }
        catch (OperationCanceledException) { return null; }
        await Settle();
        await Finish(Ide.ProjectService.OpenProject(projectFile));
        await Settle();
        if (Project is null) return ("the project did not open again", string.Join(" | ", boxes));
        if (Members() != members) return ("opened again its files differ", $"[{Members()}] where [{members}] was expected; boxes: {string.Join(" | ", boxes)}");
        foreach (var form in Projects.SelectMany(p => p.Forms)) Ide.EditorService.EditCode(form);
        foreach (var module in Projects.SelectMany(p => p.Modules)) Ide.EditorService.EditCode(module);
        await Settle();
        foreach (var vm in Codes)
            if (shown.TryGetValue(PathOf(vm)!, out var text) && vm.Document.Text != text)
                return ("opened again it differs from what was on the screen", $"{vm.Title}: {Difference(vm.Document.Text, text)}");
        return Check();
    }

    // For a replay: the tab in front, each tab's mark, and what has been asked so far.
    private string State() => (Debug ? $"{Debugger.State} at {(Debugger.CurrentStop is { } s ? s.Module + ":" + s.Line + " " + s.Reason : "-")}, breakpoints {string.Join(" ", Ide.BreakpointService.All().Select(b => b.Key.Name + ":" + string.Join(",", b.Value)))}, locals {Ide.Root.Locals.Roots.Count}, watches [{string.Join(", ", Ide.Root.Watches.Rows.Select(w => w.Expression + "=" + w.Value))}], undisturbed {undisturbed}, said [{said.Replace("\r\n", "/")}], printed [{string.Join("|", Ide.Root.Immediate.Document.Text.Split('\n').Where(l => l.StartsWith("P:")).Select(l => l.TrimEnd('\r')))}]\n     " : "") + $"server {(Ide.LspClient.IsRunning ? "up" : "down")} {string.Join(",", ((HexIDE.Lsp.LspClientRegistry)Ide.LspClient).Connections.Select(c => c.Id + ":" + c.State))}; front {Ide.DocumentDockService.ActiveDocument?.Title}; tabs " + string.Join(", ", Ide.DocumentDockService.OpenDocuments
        .Select(d => d.Title + (d.IsModified ? "*" : ""))) + $"; Caption/Tag rows {Row(HexIDE.Runtime.Components.VBProperties.CaptionProperty)?.Value}/"
        + $"{Row(HexIDE.Runtime.Components.VBProperties.TagProperty)?.Value}; selected {View?.ActiveTextArea.Selection.Length} of {View?.ActiveTextArea.Document.TextLength}; {Screen()}; focus {window.FocusManager?.GetFocusedElement()?.GetType().Name}; asked {string.Join(" | ", boxes)}\n     files " + string.Join(", ", Directory.GetFiles(folder).Select(f => $"{Path.GetFileName(f)}={File.ReadAllText(f, Ansi).GetHashCode() & 0xffff:x4}"))
        + "\n     project " + string.Join(", ", Projects.SelectMany(p => p.Forms.Select(f => $"{f.Name}={Path.GetFileName(f.AbsolutePath) ?? "unsaved"}").Concat(p.Modules.Select(m => $"{m.Name}={Path.GetFileName(m.AbsolutePath) ?? "unsaved"}"))));

    // A save makes a member's attribute lines follow the member's name, so what they're called by isn't compared.
    private static string Unqualified(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"^Attribute \w+\.", "Attribute .", System.Text.RegularExpressions.RegexOptions.Multiline);

    // A rename stands whatever is undone in the code window, and a form's or UserControl's name line is in its code.
    // Nor does undo take back the member's name in its attribute lines when a save changed it and nothing else could be undone.
    private static string Unnamed(string code) => System.Text.RegularExpressions.Regex.Replace(code, @"^Attribute (VB_Name = .*$|\w+(?=\.VB_))", "", System.Text.RegularExpressions.RegexOptions.Multiline);

    // After a save each attribute line names the member it stands under.
    private static string? Misplaced(string code)
    {
        string? member = null;
        foreach (var line in code.Split((char)10))
        {
            if (System.Text.RegularExpressions.Regex.Match(line, @"^(?:(?:Public|Private|Friend|Static) )*(?:Sub|Function|Property (?:Get|Let|Set)) (\w+)") is { Success: true } declared) member = declared.Groups[1].Value;
            else if (System.Text.RegularExpressions.Regex.Match(line, @"^Attribute (\w+)\.VB_") is { Success: true } named && member is not null && !named.Groups[1].Value.Equals(member, StringComparison.OrdinalIgnoreCase)) return $"{line.Trim()} under {member}";
        }
        return null;
    }

    private static string Difference(string now, string expected)
    {
        var at = 0;
        while (at < now.Length && at < expected.Length && now[at] == expected[at]) at++;
        string Around(string s) => (at > 20 ? "..." : "") + s[Math.Max(0, Math.Min(s.Length, at) - 20)..Math.Min(s.Length, at + 60)].Replace("\r", "\\r").Replace("\n", "\n");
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
        private readonly Action<Point, RawInputModifiers> move = Of<Action<Point, RawInputModifiers>>(window, "MouseMove");
        private readonly Action<Point, MouseButton, RawInputModifiers> down = Of<Action<Point, MouseButton, RawInputModifiers>>(window, "MouseDown");
        private readonly Action<Point, MouseButton, RawInputModifiers> up = Of<Action<Point, MouseButton, RawInputModifiers>>(window, "MouseUp");
        private readonly Action<Point, Vector, RawInputModifiers> wheel = Of<Action<Point, Vector, RawInputModifiers>>(window, "MouseWheel");

        private static T Of<T>(Window window, string name) where T : Delegate
        {
            var type = typeof(HeadlessWindowExtensions).Assembly.GetTypes().Single(t => t.Name == "IHeadlessWindow");
            return type.GetMethod(name)!.CreateDelegate<T>(window.PlatformImpl);
        }

        public void KeyPress(Key key, RawInputModifiers modifiers) => press(key, modifiers, PhysicalKey.None, null);
        public void KeyRelease(Key key, RawInputModifiers modifiers) => release(key, modifiers, PhysicalKey.None, null);
        public void TextInput(string typed) => text(typed);
        public void MouseMove(Point at, RawInputModifiers modifiers) => move(at, modifiers);
        public void MouseDown(Point at, MouseButton button, RawInputModifiers modifiers) => down(at, button, modifiers);
        public void MouseUp(Point at, MouseButton button, RawInputModifiers modifiers) => up(at, button, modifiers);
        public void MouseWheel(Point at, Vector delta, RawInputModifiers modifiers) => wheel(at, delta, modifiers);
    }

    private static void RunJobs()
    {
        var context = ExecutionContext.Capture();
        try { Dispatcher.UIThread.RunJobs(); }
        finally { if (context is not null) ExecutionContext.Restore(context); }
    }

    private async Task Settle()
    {
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < 3; i++)
        {
            if (clock.Elapsed.TotalSeconds > 20) throw new TimeoutException("the windows never settled: " + Windows() + "; asked: " + string.Join(" | ", boxes));
            RunJobs();
            await Task.Yield();
            // The one on top, as a person must.
            foreach (var box in open.Where(w => !ReferenceEquals(w, window) && w.IsVisible).Reverse().Take(1).ToArray())
            {
                i = 0;
                if ((box.DataContext ?? box.Content) is SaveChangesViewModel save)
                {
                    // Which of a shared file's changed copies to keep: one of them, or the question comes back.
                    if (boxes.LastOrDefault()?.StartsWith("Multiple copies") == true)
                    {
                        copiesMayDiffer = true;
                        while (save.SelectedFiles.Count > 1) save.SelectedFiles.RemoveAt((answer + save.SelectedFiles.Count) % save.SelectedFiles.Count);
                    }
                    var no = answer % 3 == 0;
                    boxes.Add("save changes? " + (no ? "no" : "yes"));
                    if (no) save.No(); else save.Yes();
                }
                else if (box.Content is HexIDE.Dialogs.MessageBox message)
                {
                    // Any of its buttons, by the step's own number, so a replay answers alike.
                    var buttons = message.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToArray();
                    if (buttons.Length == 0) { box.UpdateLayout(); if (boxes.Count > 200) throw new InvalidOperationException("a box with no buttons: " + message.Text); boxes.Add("(waiting for buttons)"); continue; }
                    var chosen = answer >= 900 ? buttons[0] : buttons[(answer + boxes.Count) % buttons.Length];
                    boxes.Add($"{message.Text} -> {chosen.Content}");
                    if (message.Text.Contains("share") || message.Text.Contains("discard") || message.Text.Contains("changed on disk")) copiesMayDiffer |= chosen != buttons[0];
                    chosen.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    if (boxes.Count > 200) throw new InvalidOperationException("a box keeps coming back: " + message.Text);
                }
                else if ((box.DataContext ?? box.Content) is RecoveryDialogViewModel recovery)
                {
                    // Still restoring, or asking something that hasn't opened yet: wait, as a person does.
                    if (!recovery.RestoreCommand.CanExecute(null)) { await Task.Delay(10); if (++waited > 1000) throw new TimeoutException("the restore never ended; asked: " + string.Join(" | ", boxes)); continue; }
                    if (tried is not null)
                    {
                        if (later || recovery.Items.FirstOrDefault(i => !tried.Contains(i)) is not { } entry) { boxes.Add("later"); recovery.LaterCommand.Execute(null); continue; }
                        tried.Add(entry);
                        recovery.SelectedItem = entry;
                        boxes.Add("restore " + tried.Count);
                        recovery.RestoreCommand.Execute(null);
                        continue;
                    }
                    if (boxes.Count(b => b == "restore?") > 1) throw new InvalidOperationException("the restore was refused twice; asked: " + string.Join(" | ", boxes));
                    boxes.Add("restore?");
                    recovery.RestoreCommand.Execute(null);
                }
                else if ((box.DataContext ?? box.Content) is MenuEditorViewModel menus)
                {
                    // Refused once, for a name or a level VB6 wouldn't take, it's cancelled.
                    if (menuShown++ > 0) { boxes.Add("menus: cancel"); menus.Cancel(); }
                    else
                    {
                        EditMenus(menus);
                        if (answer % 6 == 0) { boxes.Add("menus: cancel"); menus.Cancel(); }
                        else menus.Accept();
                    }
                }
                else if ((box.DataContext ?? box.Content) is FileConflictViewModel conflict)
                {
                    var reload = whenAsked is null ? answer % 2 == 0 : reloads;
                    boxes.Add("changed outside: " + (reload ? "reload" : "keep"));
                    whenAsked?.Invoke(++askings);
                    if (reload) conflict.ReloadAll(); else conflict.KeepAll();
                }
                else if ((box.DataContext ?? box.Content) is HexIDE.Printing.PrintScopeViewModel scope)
                {
                    // The range asked for where it's offered, else what the dialog proposes.
                    if (printRange == 0 && scope.CanSelect) scope.UseSelection = true;
                    else if (printRange == 1 && scope.CanPrintModule) scope.UseModule = true;
                    else if (printRange == 2 && scope.CanPrintProject) scope.UseProject = true;
                    printed = scope.UseSelection ? "selection" : scope.UseModule ? "module" : "project";
                    boxes.Add("print " + printed);
                    scope.AcceptCommand.Execute(null);
                }
                else if ((box.DataContext ?? box.Content) is FindReplaceViewModel) { i = 3; break; }
                // The running program's own form stays until the program ends.
                else if (box is not DialogWindow) { i = 3; break; }
                else if ((box.DataContext ?? box.Content) is RuntimeErrorViewModel error)
                {
                    boxes.Add("run-time error");
                    box.Close();
                }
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

        public LogCatcher() => Log.Logger = (Verbose ? new LoggerConfiguration().MinimumLevel.Debug() : new LoggerConfiguration().MinimumLevel.Warning()).WriteTo.Sink(this).CreateLogger();

        // STEPS_VERBOSE=1 keeps the whole log beside the report.
        private static readonly bool Verbose = Environment.GetEnvironmentVariable("STEPS_VERBOSE") == "1";

        public void Emit(LogEvent logEvent)
        {
            if (Verbose) lock (caught) File.AppendAllText(RandomStepsTests.LogPath + ".log", $"{logEvent.Timestamp:HH:mm:ss.fff} [{logEvent.Level}] {logEvent.RenderMessage()}{Environment.NewLine}");
            if (logEvent.Level < LogEventLevel.Warning) return;
            // The window before this one was closed while its server was still starting.
            if (logEvent.Exception?.ToString() is { } from && from.Contains("SemaphoreSlim") && from.Contains("EnsureStartedAsync")) return;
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
