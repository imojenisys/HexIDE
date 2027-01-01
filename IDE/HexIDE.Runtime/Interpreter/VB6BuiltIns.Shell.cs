using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia.Controls;
using HexIDE.IDE;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Interpreter;

public partial class VB6BuiltIns
{
    internal async Task<Vb6Value?> EvaluateShell(string name, List<Vb6Value> args, BasicInterpreter interpreter,
        Stack<List<Vb6Value>>? callerFrames)
    {
        // A host can call ExecuteSub without an enclosing VB statement. Hold any returns for that call too.
        List<Vb6Value>? frame = null;
        if (callerFrames is not { Count: > 0 })
            callerFrames = new Stack<List<Vb6Value>>([frame = []]);
        try
        {
            return await EvaluateBuiltInFunction(name, args, compareText: false,
                path => ReadShellPathName(path, interpreter, callerFrames));
        }
        finally
        {
            if (frame is not null)
                await interpreter.FlushFrame(frame);
        }
    }

    // vb6.exe SP6, native and p-code: docs/vb6-fidelity-oracle/shell.md, "Objects with a default member" (#8046).
    private static async ValueTask<Vb6Value> ReadShellPathName(Vb6Value path, BasicInterpreter interpreter,
        Stack<List<Vb6Value>> callerFrames)
    {
        HashSet<VbObject>? read = null;
        while (path.IsObject)
        {
            CheckShellObject(path);
            switch (path.Value)
            {
                case VbObject obj:
                    if (interpreter.DefaultMemberOf(path, obj) is null)
                        throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
                    read ??= [];
                    // Bound cycles and chains that keep returning a fresh object.
                    if (read.Count >= BasicInterpreter.MaxCallDepth || !read.Add(obj))
                        throw ShellDefaultNotImplemented();
                    path = await interpreter.ReadDefaultMemberOfOperand(path, "Shell", callerFrames,
                        wrapRuntimeError: false, keepRuntimeError: null);
                    break;
                case VbErr or ControlFont or VbApp:
                    path = ObjectAsValue.Scalar(path, null);
                    break;
                default:
                    throw ShellDefaultNotImplemented();
            }
        }
        return path;
    }

    private static void CheckShellObject(Vb6Value path)
    {
        if (path.Value is VbObject { ClassDef.HostedControl: true })
            throw new NotImplementedException("Shell: a control's PathName default member is not implemented (#790)");
        // vb6.exe SP6, native and p-code: #4406 (oracle PR #4721).
        if (path.Value is null)
            throw new VBRunTimeException(VBStandardError.ObjectVariableOrWithBlockVariableNotSet);
        if (path.Value is VbCollection or VbObject { ClassDef.Kind: InterpreterModuleKind.Form } or IRuntimeFormView)
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
        if (path.Type == Vb6Value.ValueType.Control || path.Value is Control or LibraryControlObject
            or VBUserControl.RootObject or VBUserControl.Extender)
            throw new NotImplementedException("Shell: a control's PathName default member is not implemented (#790)");
    }

    private static NotImplementedException ShellDefaultNotImplemented() =>
        new("Shell: an object's default member as PathName is not implemented (#8046)");

    private static Vb6Value Shell(IReadOnlyList<Vb6Value> args)
    {
        if (args[0].IsNull)
            throw InvalidUseOfNull();
        if (args[0].IsObject)
        {
            CheckShellObject(args[0]);
            throw ShellDefaultNotImplemented();
        }
        if (args[0].Type == Vb6Value.ValueType.UserDefinedType || args[0].Value is VbUdt
            || args[0].Type == Vb6Value.ValueType.Missing
            || args[0].Type == Vb6Value.ValueType.AutomationUnsignedLong
            || args[0].Type == Vb6Value.ValueType.Color
            || args[0].Type == Vb6Value.ValueType.File
            || args[0].Type == Vb6Value.ValueType.Nothing)
            throw new NotImplementedException("Shell: this PathName conversion has not been measured (#8046)");
        // A NUL ends the command, and a leading Tab isn't skipped: it leaves the program's name empty. vb6.exe SP6, native
        // and p-code: docs/vb6-fidelity-oracle/shell.md (#7829, oracle PR #7811).
        var command = AsStr(args[0]).TrimStart(' ');
        if (command.IndexOf('\0') is >= 0 and var nul)
            command = command[..nul];
        var style = Supplied(args, 1)
            ? Convert.ToInt32(NumericArgument(args[1], Vb6Value.ValueType.Integer).Value) : 2;
        if (style is < 0 or > 9 || command.Length == 0)
            throw InvalidCall();

        var end = command[0] == '"' ? command.IndexOf('"', 1) : command.IndexOfAny([' ', '\t']);
        var program = end < 0 ? command : command[0] == '"' ? command[1..end] : command[..end];
        if (program.Length == 0 || Directory.Exists(command) || Directory.Exists(program))
            throw InvalidCall();

        if (OperatingSystem.IsWindows())
        {
            var startup = new ShellStartupInfo
            {
                Size = Marshal.SizeOf<ShellStartupInfo>(), Flags = 1, ShowWindow = (short)style
            };
            // Batch files need the command interpreter; other programs receive the original command line.
            var launchCommand = File.Exists(program) && Path.GetExtension(program).Equals(".bat", StringComparison.OrdinalIgnoreCase)
                ? "\"" + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe")
                    + "\" /c \"" + command + "\""
                : command;
            var buffer = (launchCommand + '\0').ToCharArray();
            if (!ShellCreateProcess(null, buffer, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null,
                    ref startup, out var process))
                throw new VBRunTimeException(ShellWindowsLaunchError(Marshal.GetLastPInvokeError()));
            ShellCloseHandle(process.Thread);
            ShellCloseHandle(process.Process);
            ShellLaunches.Record((int)process.ProcessId, command, style);
            return new Vb6Value((double)process.ProcessId);
        }

        // Windows' own limit: CreateProcess takes 32,767 characters with the closing NUL. Measured either side of it: 32,000
        // start and 40,000 are 5 (#7829).
        if (command.Length >= 32767)
            throw InvalidCall();

        // Unix has no Windows show state. Launch directly; do not interpret shell operators ourselves.
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program, end < 0 ? "" : command[(end + 1)..])
            {
                UseShellExecute = false
            });
            ShellLaunches.Record(process!.Id, command, style);
            return new Vb6Value((double)process.Id);
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 2 && !ShellProgramExists(program))
        {
            throw new VBRunTimeException(VBStandardError.FileNotFound);
        }
        catch (Win32Exception e) when (!OperatingSystem.IsWindows() && e.NativeErrorCode is 8 or 13 && ShellProgramExists(program))
        {
            throw InvalidCall();
        }
        catch (Win32Exception e)
        {
            throw new NotImplementedException($"Shell: process launch error {e.NativeErrorCode} has not been measured (#8046)");
        }
    }

    internal static VBStandardError ShellWindowsLaunchError(int error) => error switch
    {
        2 or 3 => VBStandardError.FileNotFound,
        5 or 87 or 193 or 206 or 216 or 740 => VBStandardError.InvalidProcedureCall,
        _ => throw new NotImplementedException($"Shell: process launch error {error} has not been measured (#8046)")
    };

    private static bool ShellProgramExists(string program)
    {
        if (File.Exists(program))
            return true;
        if (program.Contains(Path.DirectorySeparatorChar))
            return false;
        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            if (File.Exists(Path.Combine(directory, program)))
                return true;
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShellStartupInfo
    {
        public int Size;
        public IntPtr Reserved, Desktop, Title;
        public int X, Y, Width, Height, XChars, YChars, Fill, Flags;
        public short ShowWindow, ReservedSize;
        public IntPtr ReservedBytes, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShellProcessInfo
    {
        public IntPtr Process, Thread;
        public uint ProcessId, ThreadId;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateProcessW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShellCreateProcess(string? application, [In, Out] char[] command,
        IntPtr processAttributes, IntPtr threadAttributes, [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint flags, IntPtr environment, string? directory, ref ShellStartupInfo startup, out ShellProcessInfo process);

    [LibraryImport("kernel32.dll", EntryPoint = "CloseHandle")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShellCloseHandle(IntPtr handle);
}
