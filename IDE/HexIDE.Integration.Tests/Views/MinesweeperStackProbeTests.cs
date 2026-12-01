using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using HexIDE.Automation;
using HexIDE.IDE;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Integration.Tests.Views;

/// <summary>Measures the interpreter stack on the Minesweeper click route from #6034.</summary>
public sealed class MinesweeperStackProbeTests(ITestOutputHelper output)
{
    // Deepest of 100,000 Beginner fields using HexIDE's Rnd with initial states sampled by new Random(6034).
    // State &H8D322A gave 51 nested Uncover calls. Coordinates are zero-based and in draw order.
    private static readonly (int Row, int Column)[] Mines =
        [(8, 8), (0, 1), (4, 8), (0, 8), (2, 8), (1, 8), (5, 7), (8, 7), (0, 0), (5, 8)];

    // Optional temporary instrumentation in BasicInterpreter for a measurement build. Add a NoInlining helper
    // Probe6034(string point, string name) that calls the Action<string, string, int> in AppContext.GetData(ProbeKey)
    // with point, name and activationStack.Count, if the action is present. Use the literal key below in that helper.
    // Call Probe6034("entry", name) before the try in the CallArg RaiseFormEvent overload and Probe6034("return", name)
    // in its finally. In RunProcedure call Probe6034("call", proc.Name) after activationStack.Add.
    private const string ProbeKey = "HexIDE.MinesweeperStackProbe";

    [AvaloniaFact(Explicit = true)]
    public Task Deepest_sampled_field_after_two_right_clicks() => MeasureField(flagFirst: true);

    [AvaloniaFact(Explicit = true)]
    public Task Deepest_sampled_field_as_first_input() => MeasureField(flagFirst: false);

    private async Task MeasureField(bool flagFirst)
    {
        using var scratch = new ScratchProject();
        var project = (await new ProjectLoader().LoadAsync(scratch.ProjectFile, new ErrorSink())).Project;
        using var samples = new Samples();
        var errors = new List<Exception>();
        void OnFault(VBWindowContext _, Exception e) => errors.Add(e);
        VBWindowContext.Faulted += OnFault;
        VBWindowContext.RunTimeError += OnFault;
        VBWindowContext.CompileError += OnFault;
        using var cancel = new CancellationTokenSource();
        VBFormRuntime? form = null;
        try
        {
            _ = VBLoader.RunMadeProgram(project, cancel.Token, out form);
            Pump();
            var cells = form!.GetLogicalDescendants().OfType<VBLabel>().ToArray();
            VBLabel Cell(int row, int column) =>
                cells.Single(label => Canvas.GetLeft(label) == 8 + 20 * column && Canvas.GetTop(label) == 40 + 20 * row);

            output.WriteLine($"Headless dispatcher: {ThreadInfo()}, stack reservation {StackBytes()} bytes");
            AppContext.SetData(ProbeKey, (Action<string, string, int>)samples.Record);
            if (flagFirst)
            {
                await Click(Cell(0, 0), "right");
                samples.Write(output, "First right click");
                await Click(Cell(0, 0), "right");
                samples.Write(output, "Second right click");
            }
            await Click(Cell(4, 4));
            samples.Write(output, "Dig (4, 4)");
            output.WriteLine($"Dug cells: {cells.Count(label => label.BackColor.R == 0xE0)}. Runtime reports: {errors.Count}.");
            foreach (var error in errors)
                output.WriteLine(error.ToString());
        }
        finally
        {
            AppContext.SetData(ProbeKey, null);
            cancel.Cancel();
            Pump();
            form?.Close();
            VBWindowContext.Faulted -= OnFault;
            VBWindowContext.RunTimeError -= OnFault;
            VBWindowContext.CompileError -= OnFault;
        }
    }

    [AvaloniaFact(Explicit = true)]
    public async Task Recursive_form_event_on_sized_threads()
    {
        foreach (var size in new[] { 1024 * 1024, 1536 * 1024, 4096 * 1024, 0 })
        {
            var done = new TaskCompletionSource<(List<Vb6Value> Values, nuint? Bytes, string Thread)>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using var samples = new Samples();
            var thread = new Thread(() =>
            {
                try
                {
                    var log = new ProbeLibrary();
                    var context = new VBWindowContext(log);
                    context.SetCode("""
                        Private Reached As Long

                        Private Sub ProbeEvent()
                            On Error GoTo Done
                            R 1
                        Done:
                            Debug.Print Err.Number
                            Debug.Print Reached
                        End Sub

                        Private Sub R(ByVal n As Long)
                            Reached = n
                            R n + 1
                        End Sub
                        """);
                    // VBWindowContext.Raise and its event pump run inline here, on the thread sized for this row.
                    context.ExecuteSub("ProbeEvent");
                    context.Events.IsIdle.Should().BeTrue("the event must return on its sized thread");
                    done.SetResult((log.Values, StackBytes(), ThreadInfo()));
                }
                catch (Exception error)
                {
                    done.SetException(error);
                }
            }, size) { IsBackground = true };

            AppContext.SetData(ProbeKey, (Action<string, string, int>)samples.Record);
            try
            {
                thread.Start();
                var result = await done.Task;
                result.Values.Should().HaveCount(2, "the form handler must write its result");
                var requested = size == 0 ? "default" : size.ToString();
                output.WriteLine($"Requested {requested}, stack reservation {result.Bytes} bytes, {result.Thread}: " +
                                 $"Err.Number {result.Values[0].Value}, R depth {result.Values[1].Value}");
                samples.Write(output, $"Recursive form event ({requested})");
            }
            finally
            {
                AppContext.SetData(ProbeKey, null);
            }
        }
    }

    private sealed class Samples : IDisposable
    {
        private readonly List<string> boundaries = [];
        private (int Depth, int Frames, string? Name) deepest;
        private string? firstError;

        public Samples() => AppDomain.CurrentDomain.FirstChanceException += OnFirstChanceException;

        public void Dispose() => AppDomain.CurrentDomain.FirstChanceException -= OnFirstChanceException;

        private void OnFirstChanceException(object? sender, FirstChanceExceptionEventArgs args)
        {
            // RunProcedure truncates the exception's trace as it unwinds. Save the actual throw site.
            if (firstError is null && args.Exception is VBRunTimeException { Error.ErrNo: 28 } error &&
                new StackTrace(error, fNeedFileInfo: true).GetFrame(0) is { } frame)
                firstError = $"{frame.GetMethod()} in {Path.GetFileName(frame.GetFileName())}:{frame.GetFileLineNumber()}";
        }

        public void Record(string point, string name, int depth)
        {
            if (point == "call")
            {
                if (depth >= deepest.Depth)
                {
                    var frames = new StackTrace().FrameCount;
                    if (depth > deepest.Depth || frames > deepest.Frames)
                        deepest = (depth, frames, name);
                }
                return;
            }
            if (name is "lblCell_MouseDown" or "lblCell_MouseUp" or "ProbeEvent")
                boundaries.Add($"{name} {point}: {new StackTrace().FrameCount} managed frames, VB depth {depth}, {ThreadInfo()}");
        }

        public void Write(ITestOutputHelper output, string action)
        {
            output.WriteLine(action);
            foreach (var boundary in boundaries)
                output.WriteLine(boundary);
            if (deepest.Name is { } name)
                output.WriteLine($"Deepest call ({name}): {deepest.Frames} managed frames, VB depth {deepest.Depth}");
            else
                output.WriteLine("No interpreter stack samples. See ProbeKey for the temporary instrumentation.");
            if (firstError is not null)
                output.WriteLine($"First Error 28 throw: {firstError}");
            boundaries.Clear();
            deepest = default;
            firstError = null;
        }
    }

    private sealed class ScratchProject : IDisposable
    {
        private readonly string folder = Directory.CreateTempSubdirectory("hexide-minesweeper-stack-").FullName;
        public string ProjectFile => Path.Combine(folder, "MinesweeperForms.vbp");

        public ScratchProject()
        {
            try
            {
                var demo = Path.Combine(RepoTree.Root(), "demo", "minesweeper-forms");
                File.Copy(Path.Combine(demo, "MinesweeperForms.vbp"), ProjectFile);
                var source = File.ReadAllText(Path.Combine(demo, "frmMines.frm"), Encoding.Latin1).ReplaceLineEndings("\n");
                var start = source.IndexOf("    Do While placed < mMines\n", StringComparison.Ordinal);
                var end = source.IndexOf("    For r = 0 To mRows - 1\n", start, StringComparison.Ordinal);
                var layout = string.Concat(Mines.Select(mine => $"    mMine({mine.Row}, {mine.Column}) = True\n"));
                File.WriteAllText(Path.Combine(folder, "frmMines.frm"),
                    (source[..start] + layout + source[end..]).ReplaceLineEndings("\r\n"), Encoding.Latin1);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose() => Directory.Delete(folder, recursive: true);
    }

    private sealed class ErrorSink : IDeserializeErrorSink
    {
        public void LogError(string error) => throw new InvalidOperationException(error);
    }

    private sealed class ProbeLibrary : IBasicStandardLibrary
    {
        public List<Vb6Value> Values { get; } = [];
        public void DebugPrint(Vb6Value value) => Values.Add(value);
        public Task<MessageBoxResult> MsgBox(string text, string? caption, MessageBoxButtons buttons, MessageBoxIcon icon) =>
            throw new NotSupportedException();
        public Task<string?> InputBox(string prompt, string? title, string defaultText) => throw new NotSupportedException();
    }

    private static async Task Click(Control cell, string? button = null)
    {
        var result = await UiAutomationDriver.FinishAsync(await UiAutomationDriver.InteractAsync(cell, "click", button));
        result.Success.Should().BeTrue(result.Error);
        Pump();
    }

    private static void Pump()
    {
        for (var i = 0; i < 20; i++)
            Dispatcher.UIThread.RunJobs();
    }

    private static string ThreadInfo() =>
        $"thread {Environment.CurrentManagedThreadId} (UI {Dispatcher.UIThread.CheckAccess()}, pool {Thread.CurrentThread.IsThreadPoolThread})";

    private static nuint? StackBytes()
    {
        if (OperatingSystem.IsWindows())
        {
            GetCurrentThreadStackLimits(out var low, out var high);
            return high - low;
        }
        if (!OperatingSystem.IsLinux())
            return null;
        // Opaque pthread_attr_t, with room for the supported glibc ABIs and native alignment.
        var attributes = Marshal.AllocHGlobal(128);
        try
        {
            if (pthread_getattr_np(pthread_self(), attributes) != 0)
                return null;
            try { return pthread_attr_getstack(attributes, out _, out var size) == 0 ? size : null; }
            finally { pthread_attr_destroy(attributes); }
        }
        finally { Marshal.FreeHGlobal(attributes); }
    }

    [DllImport("kernel32.dll")]
    private static extern void GetCurrentThreadStackLimits(out nuint low, out nuint high);

    [DllImport("libc")]
    private static extern nuint pthread_self();

    [DllImport("libc")]
    private static extern int pthread_getattr_np(nuint thread, nint attributes);

    [DllImport("libc")]
    private static extern int pthread_attr_getstack(nint attributes, out nint address, out nuint size);

    [DllImport("libc")]
    private static extern int pthread_attr_destroy(nint attributes);
}
