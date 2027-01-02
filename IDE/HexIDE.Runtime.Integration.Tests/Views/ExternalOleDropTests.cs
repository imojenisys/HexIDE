using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Dialogs;
using HexIDE.Runtime.Debugging;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// Files and WordPad text, VB6 SP6 native and p-code, measured in #9385.
public class ExternalOleDropTests
{
    private const string Over = "Data As DataObject, Effect As Long, Button As Integer, Shift As Integer, X As Single, Y As Single, State As Integer";
    private const string Drop = "Data As DataObject, Effect As Long, Button As Integer, Shift As Integer, X As Single, Y As Single";
    private const DragDropEffects FilesOffer = DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;
    private const DragDropEffects TextOffer = DragDropEffects.Copy | DragDropEffects.Move;
    private const RawInputModifiers Shift = RawInputModifiers.Shift | RawInputModifiers.Control | RawInputModifiers.Alt;
    private static readonly Point OnForm = new(10, 12);

    [AvaloniaTheory]
    [InlineData(1.0, false)]
    [InlineData(1.5, false)]
    [InlineData(1.5, true)]
    public void Enter_move_drop_and_leave_have_the_measured_arguments(double scaling, bool refuse)
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragOver({{Over}})
                Debug.Print "over|" & State & "|" & Effect & "|" & Button & "|" & Shift & "|" & X & "|" & Y
                If State = 2 Then Effect = {{(refuse ? 0 : 1)}}
            End Sub
            Private Sub Form_OLEDragDrop({{Drop}})
                Debug.Print "drop|" & Effect & "|" & Button & "|" & Shift & "|" & X & "|" & Y
            End Sub
            """);
        run.Window.SetRenderScaling(scaling);
        using var data = FileData(run.Path);
        run.Send(RawDragEventType.DragEnter, OnForm, data, FilesOffer, Shift).Should().Be(FilesOffer);
        run.Send(RawDragEventType.DragOver, new Point(15, 16), data, FilesOffer, Shift)
            .Should().Be(refuse ? DragDropEffects.None : DragDropEffects.Copy);
        run.Send(RawDragEventType.Drop, new Point(16, 18), data, FilesOffer, Shift)
            .Should().Be(refuse ? DragDropEffects.None : DragDropEffects.Copy | DragDropEffects.Link);
        run.Printed.Should().Equal("over|0|7|1|7|10|12", "over|2|7|1|7|15|16",
            refuse ? "over|1|0|1|7|0|0" : "drop|7|0|7|16|18");
    }

    [AvaloniaTheory]
    [InlineData("Label", true, false)]
    [InlineData("Image", true, false)]
    [InlineData("TextBox", true, false)]
    [InlineData("TextBox", false, false)]
    [InlineData("TextBox", true, true)]
    [InlineData("Label", true, true)]
    [InlineData("Image", true, true)]
    public void Windowless_and_disabled_controls_route_to_the_measured_target(string kind, bool enabled, bool manual)
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragOver({{Over}})
                Debug.Print "form|" & State
            End Sub
            Private Sub Target_OLEDragOver({{Over}})
                Debug.Print "control|" & State & "|" & X & "|" & Y
            End Sub
            """, Control(kind, enabled, manual ? 1 : null));
        using var data = FileData(run.Path);
        run.Send(RawDragEventType.DragEnter, OnForm, data, FilesOffer);
        // mouse-events.md measured the default 3-D TextBox's client origin two pixels inside its border.
        var offset = kind == "TextBox" ? 12 : 10;
        run.Send(RawDragEventType.DragOver, run.At("Target", offset, offset), data, FilesOffer);
        run.Send(RawDragEventType.DragLeave, OnForm, data, DragDropEffects.None);
        if (!enabled)
            run.Printed.Should().Equal("form|0", "form|2", "form|1");
        else if (manual)
            run.Printed.Should().Equal("form|0", "form|1", "control|0|150|150", "control|1|0|0");
        else
            run.Printed.Should().Equal("form|0", "form|1");
    }

    [AvaloniaTheory]
    [InlineData(3, DragDropEffects.Copy)]
    [InlineData(2, DragDropEffects.Move)]
    [InlineData(1, DragDropEffects.Copy)]
    [InlineData(0, DragDropEffects.None)]
    public void Text_formats_and_completed_drop_effect_reach_both_programs(int effect, DragDropEffects expected)
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragDrop({{Drop}})
                Debug.Print CStr(Effect) & "|" & Data.GetFormat(1) & "|" & Data.GetFormat(vbCFRTF) & "|" & Data.GetFormat(15)
                Debug.Print CStr(Data.GetFormat(3)) & "|" & Data.GetFormat(14) & "|" & Data.Files.Count
                Debug.Print Data.GetData(1)
                Debug.Print Data.GetData(vbCFRTF)
                Effect = {{effect}}
            End Sub
            """);
        using var data = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        run.Send(RawDragEventType.Drop, OnForm, data, TextOffer).Should().Be(expected);
        run.Printed.Should().Equal("3|True|True|False", "False|False|0", "hello", @"{\rtf1 hello}");
    }

    [AvaloniaFact]
    public void Unsupported_picture_formats_are_absent_on_the_data_object()
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragDrop({{Drop}})
                Debug.Print CStr(Data.GetFormat(2)) & "|" & Data.GetFormat(14) & "|" & Data.Files.Count
                Effect = 1
            End Sub
            """);
        var item = new DataTransferItem();
        item.Set(DataFormat.CreateBytesPlatformFormat("image/png"), [1, 2, 3]);
        using var data = new DataTransfer();
        data.Add(item);
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        run.Send(RawDragEventType.Drop, OnForm, data, TextOffer).Should().Be(DragDropEffects.Copy);
        run.Printed.Should().Equal("False|False|0");
    }

    [AvaloniaFact]
    public void Files_are_enumerable_mutable_and_expire_with_the_event()
    {
        using var run = new Running($$"""
            Private saved As DataObject
            Private paths As DataObjectFiles
            Private Sub Form_OLEDragDrop({{Drop}})
                If Not saved Is Nothing Then
                    On Error Resume Next
                    Debug.Print saved.GetFormat(15)
                    Debug.Print CStr(Err.Number)
                    Err.Clear
                    Debug.Print paths.Count
                    Debug.Print CStr(Err.Number)
                    Exit Sub
                End If
                Set saved = Data
                Set paths = Data.Files
                Debug.Print CStr(Data.GetFormat(15)) & "|" & Data.GetFormat(1) & "|" & paths.Count
                Debug.Print Data.Files(1)
                Debug.Print paths.Item(2)
                Dim entry As Variant
                For Each entry In paths
                    Debug.Print entry
                Next
                On Error Resume Next
                Debug.Print paths(3)
                Debug.Print CStr(Err.Number) & "|" & Err.Description
                paths.Add "a"
                paths.Remove 1
                Debug.Print paths(2)
                paths.Clear
                Debug.Print CStr(paths.Count)
                On Error Resume Next
                Debug.Print paths(0)
                Debug.Print CStr(Err.Number) & "|" & Err.Description
                Debug.Print Data.GetData(15)
                Debug.Print CStr(Err.Number)
                Debug.Print Data.GetData(1)
                Debug.Print CStr(Err.Number)
                Data.Clear
                Debug.Print CStr(Err.Number)
                Data.SetData "x", 1
                Debug.Print CStr(Err.Number)
            End Sub
            """);
        using var data = FileData(run.Path, run.Folder);
        for (var i = 0; i < 2; i++)
        {
            run.Send(RawDragEventType.DragEnter, OnForm, data, FilesOffer);
            run.Send(RawDragEventType.Drop, OnForm, data, FilesOffer);
        }
        run.Printed.Should().Equal("True|False|2", run.Path, run.Folder, run.Path, run.Folder,
            "-2147352565|Subscript out of range", "a", "0", "-2147352565|Subscript out of range", "5", "461", "425", "425", "425", "425");
    }

    // #9435 measured the source's response in WordPad. HexIDE deliberately copies when Effect stays at 3.
    [AvaloniaTheory]
    [InlineData("", DragDropEffects.Copy)]
    [InlineData("Effect = 3", DragDropEffects.Copy)]
    [InlineData("Effect = 2", DragDropEffects.Move)]
    [InlineData("Effect = 1", DragDropEffects.Copy)]
    [InlineData("Effect = 0", DragDropEffects.None)]
    public void Text_drop_answers_the_same_before_the_source_regains_control(string statement, DragDropEffects expected)
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragDrop({{Drop}})
                {{statement}}
            End Sub
            """);
        using var data = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        run.Send(RawDragEventType.Drop, OnForm, data, TextOffer, pump: false).Should().Be(expected);
    }

    [AvaloniaTheory]
    [InlineData("", DragDropEffects.Copy)]
    [InlineData("Effect = 3", DragDropEffects.Copy)]
    [InlineData("Effect = 2", DragDropEffects.Move)]
    [InlineData("Effect = 1", DragDropEffects.Copy)]
    [InlineData("Effect = 0", DragDropEffects.None)]
    public void Text_drop_answers_after_writing_to_a_file(string statement, DragDropEffects expected)
    {
        var path = Path.GetTempFileName();
        try
        {
            var debugger = new DebugController { TimeSliceMs = -1 };
            debugger.Reset();
            using var run = new Running($$"""
                Private Sub Form_OLEDragDrop({{Drop}})
                    Open "{{path}}" For Output As #1
                    Print #1, Data.GetData(1)
                    Close #1
                    {{statement}}
                End Sub
                """, debugger: debugger);
            using var data = TextData();
            run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
            var effect = run.Send(RawDragEventType.Drop, OnForm, data, TextOffer, pump: false);
            var written = File.ReadAllText(path);
            Dispatcher.UIThread.RunJobs();

            effect.Should().Be(expected);
            written.ReplaceLineEndings().Should().Be("hello" + Environment.NewLine);
        }
        finally { File.Delete(path); }
    }

    [AvaloniaTheory]
    [InlineData("", DragDropEffects.Copy)]
    [InlineData("Effect = 3", DragDropEffects.Copy)]
    [InlineData("Effect = 2", DragDropEffects.Move)]
    [InlineData("Effect = 1", DragDropEffects.Copy)]
    [InlineData("Effect = 0", DragDropEffects.None)]
    public void Text_drop_answers_after_the_dispatcher_resumes_its_handler(string statement, DragDropEffects expected)
    {
        var debugger = Substitute.For<IDebugGate>();
        using var run = new Running($$"""
            Private Sub Form_OLEDragDrop({{Drop}})
                Debug.Print Data.GetData(1)
                {{statement}}
            End Sub
            """, debugger: debugger);
        using var data = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        HoldNextStatement(debugger);
        var effect = run.Send(RawDragEventType.Drop, OnForm, data, TextOffer, pump: false);
        var printed = run.Printed.ToArray();
        Dispatcher.UIThread.RunJobs();

        effect.Should().Be(expected);
        printed.Should().Equal("hello");
    }

    [AvaloniaFact]
    public void A_drop_that_yields_to_DoEvents_returns_its_final_effect()
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragDrop({{Drop}})
                Effect = 0
                DoEvents
                Debug.Print Data.GetData(1)
                Effect = 2
            End Sub
            """);
        using var data = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        var answer = run.Send(RawDragEventType.Drop, OnForm, data, TextOffer, pump: false);
        Dispatcher.UIThread.RunJobs();
        answer.Should().Be(DragDropEffects.Move);
        run.Printed.Should().Equal("hello");
    }

    [AvaloniaTheory]
    [InlineData("", DragDropEffects.Copy)]
    [InlineData("Effect = 2", DragDropEffects.Move)]
    public void A_move_only_offer_needs_an_explicit_move_request(string statement, DragDropEffects expected)
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragDrop({{Drop}})
                Debug.Print CStr(Effect)
                {{statement}}
            End Sub
            """);
        using var data = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, DragDropEffects.Move).Should().Be(DragDropEffects.Move);
        run.Send(RawDragEventType.Drop, OnForm, data, DragDropEffects.Move).Should().Be(expected);
        run.Printed.Should().Equal("2");
    }

    [AvaloniaFact]
    public void A_timer_and_close_request_wait_behind_the_drop_and_other_drags_are_refused()
    {
        var debugger = Substitute.For<IDebugGate>();
        using var run = new Running($$"""
            Private Sub Form_OLEDragOver({{Over}})
                Debug.Print "over"
            End Sub
            Private Sub Form_OLEDragDrop({{Drop}})
                Debug.Print "drop|" & Data.GetData(1)
                Effect = 2
            End Sub
            Private Sub Timer1_Timer()
                Debug.Print "tick"
            End Sub
            Private Sub Form_QueryUnload(Cancel As Integer, UnloadMode As Integer)
                Debug.Print "query"
            End Sub
            Private Sub Form_Unload(Cancel As Integer)
                Debug.Print "unload"
            End Sub
            """, "   Begin VB.Timer Timer1\r\n      Interval = 60000\r\n   End\r\n", debugger);
        using var data = TextData();
        using var second = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        var timer = run.Window.GetLogicalDescendants().OfType<VBTimer>().Single();
        var closing = typeof(IWindowImpl).GetProperty("Closing", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        var close = (Func<WindowCloseReason, bool>)closing.GetValue(run.Window.PlatformImpl)!;
        HoldNextStatement(debugger, () =>
        {
            run.Send(RawDragEventType.DragOver, OnForm, second, TextOffer, pump: false).Should().Be(DragDropEffects.None);
            run.Send(RawDragEventType.Drop, OnForm, second, TextOffer, pump: false).Should().Be(DragDropEffects.None);
            // Deliver the timer's event on this dispatcher turn without waiting for its interval.
            timer.ExecuteSub(TimerComponentClass.TimerEvent);
            close(WindowCloseReason.WindowClosing).Should().BeTrue();
            run.Window.IsVisible.Should().BeTrue();
            run.Printed.Should().Equal("over");
        });

        var effect = run.Send(RawDragEventType.Drop, OnForm, data, TextOffer, pump: false);
        Dispatcher.UIThread.RunJobs();
        effect.Should().Be(DragDropEffects.Move);
        run.Printed.Should().Equal("over", "drop|hello", "tick", "query", "unload");
        run.Window.IsVisible.Should().BeFalse();
    }

    private static void HoldNextStatement(IDebugGate debugger, Action? whileHeld = null)
    {
        var held = false;
        debugger.OnStatementAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<IDebugFrame?>()).Returns(_ =>
        {
            if (held) return ValueTask.CompletedTask;
            held = true;
            var resume = new TaskCompletionSource();
            Dispatcher.UIThread.Post(() =>
            {
                try { whileHeld?.Invoke(); }
                finally { resume.SetResult(); }
            }, DispatcherPriority.Input);
            return new ValueTask(resume.Task);
        });
    }

    [AvaloniaTheory]
    [InlineData("TextBox", true, false)]
    [InlineData("RichTextLib.RichTextBox", true, false)]
    [InlineData("TextBox", false, false)]
    [InlineData("RichTextLib.RichTextBox", false, false)]
    [InlineData("TextBox", false, true)]
    [InlineData("RichTextLib.RichTextBox", false, true)]
    public void Automatic_text_goes_at_the_pointer_and_files_are_refused(string kind, bool text, bool fileWithText)
    {
        using var run = new Running($$"""
            Private Sub Target_Change()
                Debug.Print Target.Text
            End Sub
            Private Sub Target_OLEDragOver({{Over}})
                Debug.Print "over"
            End Sub
            Private Sub Target_OLEDragDrop({{Drop}})
                Debug.Print "drop"
            End Sub
            """, Control(kind, true, 2));
        using var data = text || fileWithText ? TextData() : FileData(run.Path);
        if (fileWithText) data.Add(FileItem(run.Path));
        var point = run.At("Target", 8, 8);
        var offer = text ? TextOffer : FilesOffer;
        var expected = text ? DragDropEffects.Move : DragDropEffects.None;
        run.Send(RawDragEventType.DragEnter, point, data, offer).Should().Be(expected);
        run.Send(RawDragEventType.Drop, point, data, offer).Should().Be(expected);
        if (text)
        {
            run.Printed.Should().Equal("hello");
            if (kind == "TextBox") VBProps.GetName(run.Window.ActiveControl!).Should().Be("Target");
        }
        else run.Printed.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void An_automatic_drop_that_only_fits_part_of_the_text_keeps_the_source()
    {
        var control = Control("TextBox", true, 2).Replace("      OLEDropMode", "      MaxLength = 2\r\n      OLEDropMode");
        using var run = new Running("""
            Private Sub Target_Change()
                Debug.Print Target.Text
            End Sub
            """, control);
        using var data = TextData();
        var point = run.At("Target", 8, 8);
        run.Send(RawDragEventType.DragEnter, point, data, TextOffer);
        run.Send(RawDragEventType.Drop, point, data, TextOffer).Should().Be(DragDropEffects.Copy);
        run.Printed.Should().ContainSingle().Which.Should().NotBe("hello");
    }

    // Reasoned: VB6 hands 7 back where the program left Effect alone. A file manager that takes it for a move deletes the files.
    [AvaloniaTheory]
    [InlineData("", DragDropEffects.Copy | DragDropEffects.Link)]
    [InlineData("Effect = 7", DragDropEffects.Copy | DragDropEffects.Link)]
    [InlineData("Effect = 6", DragDropEffects.Link)]
    [InlineData("Effect = 3", DragDropEffects.Copy)]
    [InlineData("Effect = 2", DragDropEffects.Move)]
    [InlineData("Effect = 1", DragDropEffects.Copy)]
    [InlineData("Effect = 0", DragDropEffects.None)]
    public void Dropped_files_are_told_as_moved_only_where_the_program_asks_for_nothing_else(string statement, DragDropEffects expected)
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragDrop({{Drop}})
                {{statement}}
            End Sub
            """);
        using var data = FileData(run.Path);
        run.Send(RawDragEventType.DragEnter, OnForm, data, FilesOffer);
        run.Send(RawDragEventType.Drop, OnForm, data, FilesOffer).Should().Be(expected);
    }

    // A move comes many times a second, and each read asks the other program for all of its data.
    [AvaloniaFact]
    public void On_the_way_only_what_the_program_asks_for_is_read()
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragOver({{Over}})
                If X = 20 Then Debug.Print Data.GetData(1) & Data.GetData(1)
                Debug.Print CStr(Data.GetFormat(1))
            End Sub
            Private Sub Form_OLEDragDrop({{Drop}})
            End Sub
            """);
        var reads = 0;
        var item = new DataTransferItem();
        item.Set(DataFormat.Text, () =>
        {
            reads++;
            return "hello";
        });
        using var data = new DataTransfer();
        data.Add(item);

        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        run.Send(RawDragEventType.DragOver, new Point(15, 16), data, TextOffer);
        reads.Should().Be(0);
        run.Send(RawDragEventType.DragOver, new Point(20, 16), data, TextOffer);
        reads.Should().Be(1);
        run.Send(RawDragEventType.Drop, new Point(20, 16), data, TextOffer);
        reads.Should().Be(2, "the drop reads before its event");
        run.Printed.Should().Equal("True", "True", "hellohello", "True");
    }

    [AvaloniaFact]
    public void An_over_handler_that_waits_still_has_the_data_once_the_source_has_let_go_of_it()
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragOver({{Over}})
                DoEvents
                Debug.Print Data.GetData(1)
            End Sub
            """);
        var released = false;
        var item = new DataTransferItem();
        item.Set(DataFormat.Text, () => released ? null : "hello");
        using var data = new DataTransfer();
        data.Add(item);
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        run.Printed.Clear();

        run.Send(RawDragEventType.DragOver, OnForm, data, TextOffer, pump: false);
        run.Window.Events.IsInDoEvents.Should().BeTrue("the premise");
        released = true;
        Dispatcher.UIThread.RunJobs();

        run.Printed.Should().Equal("hello");
    }

    [AvaloniaFact]
    public void An_unhandled_manual_drop_does_not_tell_the_source_to_move()
    {
        using var run = new Running("");
        using var data = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        run.Send(RawDragEventType.Drop, OnForm, data, TextOffer).Should().Be(DragDropEffects.None);
    }

    [AvaloniaTheory]
    [InlineData(2, DragDropEffects.Copy)]
    [InlineData(0, DragDropEffects.None)]
    public void A_MsgBox_holds_the_drop_data_and_refuses_a_second_drag(int effect, DragDropEffects expected)
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragOver({{Over}})
                Debug.Print CStr(State)
            End Sub
            Private Sub Form_OLEDragDrop({{Drop}})
                Effect = {{effect}}
                MsgBox "Receive"
                Debug.Print Data.GetData(1)
            End Sub
            """);
        var boxes = new List<Window>();
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window.Content is MessageBox) boxes.Add(window);
        });
        var released = false;
        var item = new DataTransferItem();
        item.Set(DataFormat.Text, () => released ? null : "hello");
        using var data = new DataTransfer();
        data.Add(item);
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer);
        var wait = Stopwatch.StartNew();
        var answer = run.Send(RawDragEventType.Drop, OnForm, data, TextOffer, pump: false);
        wait.Stop();
        boxes.Should().ContainSingle();
        run.Send(RawDragEventType.DragOver, OnForm, data, TextOffer).Should().Be(DragDropEffects.None);
        released = true;
        ((Control)boxes[0].Content!).GetVisualDescendants().OfType<Button>().First()
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        run.Send(RawDragEventType.DragOver, OnForm, data, TextOffer).Should().Be(TextOffer);
        run.Printed.Should().Equal("0", "hello", "0");
        answer.Should().Be(expected);
        wait.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1.9));
        wait.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
    }

    [AvaloniaTheory]
    [InlineData("TextBox", 2)]
    [InlineData("RichTextLib.RichTextBox", 2)]
    [InlineData("ListBox", 1)]
    [InlineData("PictureBox", 1)]
    [InlineData("Label", 1)]
    [InlineData("Image", 1)]
    [InlineData("CommandButton", 1)]
    [InlineData("Frame", 1)]
    [InlineData("ComboBox", 1)]
    [InlineData("MSComctlLib.ListView", 1)]
    [InlineData("MSComctlLib.TreeView", 1)]
    public void A_running_control_reads_and_sets_the_saved_mode(string kind, int maximum)
    {
        using var run = new Running($$"""
            Private Sub Form_Load()
                Debug.Print CStr(Target.OLEDropMode)
                Target.OLEDropMode = 0
                Debug.Print CStr(Target.OLEDropMode)
                Target.OLEDropMode = {{maximum}}
                Debug.Print CStr(Target.OLEDropMode)
                On Error Resume Next
                Target.OLEDropMode = -1
                Debug.Print CStr(Err.Number)
                Err.Clear
                Target.OLEDropMode = {{maximum + 1}}
                Debug.Print CStr(Err.Number)
                Debug.Print CStr(Target.OLEDropMode)
                Target.OLEDropMode = 1
            End Sub
            Private Sub Target_OLEDragOver({{Over}})
                Debug.Print "target over|" & State & "|" & Effect
            End Sub
            Private Sub Target_OLEDragDrop({{Drop}})
                Debug.Print "target drop|" & Button & "|" & Data.Files.Count
            End Sub
            """, Control(kind, true, 1));
        using var data = FileData(run.Path);
        var point = run.At("Target", 10, 10);
        run.Send(RawDragEventType.DragEnter, point, data, FilesOffer);
        run.Send(RawDragEventType.DragOver, point, data, FilesOffer);
        run.Send(RawDragEventType.Drop, point, data, FilesOffer);
        run.Printed.Should().Equal("1", "0", maximum.ToString(), "380", "380", maximum.ToString(),
            "target over|0|7", "target over|2|7", "target drop|0|1");
    }

    [AvaloniaFact]
    public void A_paused_program_refuses_without_queuing_and_the_next_move_enters()
    {
        var debugger = new DebugController { TimeSliceMs = null };
        debugger.Reset();
        using var run = new Running($$"""
            Private Sub Form_OLEDragOver({{Over}})
                Debug.Print CStr(State)
            End Sub
            """, debugger: debugger);
        using var data = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, TextOffer).Should().Be(TextOffer);
        debugger.Pause();
        debugger.State.Should().Be(DebugState.Paused);
        run.Send(RawDragEventType.DragOver, OnForm, data, TextOffer).Should().Be(DragDropEffects.None);
        debugger.Continue();
        Dispatcher.UIThread.RunJobs();
        run.Printed.Should().Equal("0");
        run.Send(RawDragEventType.DragOver, OnForm, data, TextOffer).Should().Be(TextOffer);
        run.Printed.Should().Equal("0", "0");
    }

    [AvaloniaTheory]
    [InlineData(DragDropEffects.Copy, 2, DragDropEffects.Copy)]
    [InlineData(DragDropEffects.Copy | DragDropEffects.Move, 6, DragDropEffects.Move)]
    public void Feedback_uses_the_requested_offered_bits_or_copy(DragDropEffects offer, int changed, DragDropEffects result)
    {
        using var run = new Running($$"""
            Private Sub Form_OLEDragOver({{Over}})
                Effect = {{changed}}
            End Sub
            Private Sub Form_OLEDragDrop({{Drop}})
                Debug.Print CStr(Effect)
                Effect = {{changed}}
            End Sub
            """);
        using var data = TextData();
        run.Send(RawDragEventType.DragEnter, OnForm, data, offer).Should().Be(result);
        run.Send(RawDragEventType.Drop, OnForm, data, offer).Should().Be(DragDropEffects.Copy);
        run.Printed.Should().Equal(((int)offer).ToString());
    }

    // The issue specifies the same routing for an MDI child by design. Its parent has no external drag handler.
    [AvaloniaFact]
    public void A_drop_reaches_the_MDI_child_on_the_parent_window()
    {
        var log = MDIChildRuntimeTests.Run("Form1.Show", designerLines: "   OLEDropMode = 1",
            form1Events: $$"""
                Private Sub Form_OLEDragOver({{Over}})
                    Debug.Print "child over|" & State
                End Sub
                Private Sub Form_OLEDragDrop({{Drop}})
                    Debug.Print "child drop|" & Data.GetData(1)
                End Sub
                """, input: window =>
                {
                    window.UpdateLayout();
                    var child = window.GetVisualDescendants().OfType<MdiChildFrame>().Single();
                    var client = child.GetVisualDescendants().OfType<Canvas>().First();
                    var at = client.TranslatePoint(new Point(10, 10), window)!.Value;
                    using var data = TextData();
                    window.DragDrop(at, RawDragEventType.DragEnter, data, TextOffer);
                    window.DragDrop(at, RawDragEventType.Drop, data, TextOffer);
                });
        log.Errors.Should().BeEmpty();
        log.Log.Where(line => line.StartsWith("child ", StringComparison.Ordinal)).Should().Equal("child over|0", "child drop|hello");
    }

    private static string Control(string kind, bool enabled, int? mode) =>
        $"   Begin {(kind.Contains('.') ? kind : "VB." + kind)} Target\r\n      Left = 600\r\n      Top = 450\r\n      Width = 1500\r\n      Height = 450\r\n"
        + (enabled ? "" : "      Enabled = 0\r\n")
        + (mode is { } value ? $"      OLEDropMode = {value}\r\n" : "") + "   End\r\n";

    private static DataTransfer TextData()
    {
        var item = DataTransferItem.CreateText("hello");
        item.Set(AvaloniaTextClipboard.RtfFormat, System.Text.Encoding.ASCII.GetBytes("{\\rtf1 hello}\0"));
        var data = new DataTransfer();
        data.Add(item);
        return data;
    }

    private static DataTransfer FileData(params string[] paths)
    {
        var data = new DataTransfer();
        foreach (var path in paths)
            data.Add(FileItem(path));
        return data;
    }

    private static DataTransferItem FileItem(string path)
    {
        var item = Substitute.For<IStorageItem>();
        item.Path.Returns(new Uri(path));
        return DataTransferItem.CreateFile(item);
    }

    private sealed class Running : IDisposable
    {
        private readonly List<Exception> errors = [];
        public List<string> Printed { get; } = [];
        public VBFormRuntime Window { get; }
        public string Folder { get; } = System.IO.Path.GetTempPath();
        public string Path => System.IO.Path.Combine(Folder, "文件.txt");

        public Running(string code, string control = "", IDebugGate? debugger = null)
        {
            VBDebugConsole.Output += Printed.Add;
            VBWindowContext.Faulted += Error;
            VBWindowContext.RunTimeError += Error;
            VBWindowContext.CompileError += Error;
            var project = new ProjectDefinition(VBProjectType.EXE, "P");
            var form = new FormDeserializer().Deserialize(project,
                "VERSION 5.00\r\nBegin VB.Form Form1\r\n   ClientHeight = 3090\r\n   ClientWidth = 4680\r\n"
                + "   ScaleMode = 3\r\n   ScaleHeight = 206\r\n   ScaleWidth = 312\r\n   OLEDropMode = 1  'Manual\r\n"
                + control + "End\r\nAttribute VB_Name = \"Form1\"\r\n" + code, new Sink())!;
            project.AddForm(form);
            VBLoader.RunForm(form, CancellationToken.None, out var window, debugger);
            Window = window;
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public Point At(string name, double x, double y) => Window.GetVisualDescendants().OfType<Control>()
            .First(c => VBProps.GetName(c) == name).TranslatePoint(new Point(x, y), Window)!.Value;

        public DragDropEffects Send(RawDragEventType type, Point point, IDataTransfer data, DragDropEffects offer,
            RawInputModifiers modifiers = RawInputModifiers.None, bool pump = true)
        {
            var platform = Window.PlatformImpl!;
            var property = platform.GetType().GetProperty("Input")!;
            var input = (Action<RawInputEventArgs>)property.GetValue(platform)!;
            var effect = DragDropEffects.None;
            property.SetValue(platform, (Action<RawInputEventArgs>)(e =>
            {
                input(e);
                if (e is RawDragEvent drag) effect = ReadEffect(drag);
            }));
            try
            {
                if (pump)
                    Window.DragDrop(point, type, data, offer, modifiers);
                else
                {
                    // Invoke the same headless input path without the dispatcher drain after the native callback.
                    var drag = platform.GetType().GetInterfaces().Single(i => i.Name == "IHeadlessWindow").GetMethod("DragDrop")!;
                    drag.Invoke(platform, [point, type, data, offer, modifiers]);
                }
                return effect;
            }
            finally { property.SetValue(platform, input); }
        }

        private static DragDropEffects ReadEffect(RawDragEvent e) =>
            (DragDropEffects)typeof(RawDragEvent).GetProperty("Effects")!.GetValue(e)!;

        private void Error(VBWindowContext _, Exception error) => errors.Add(error);

        public void Dispose()
        {
            Window.Close();
            VBDebugConsole.Output -= Printed.Add;
            VBWindowContext.Faulted -= Error;
            VBWindowContext.RunTimeError -= Error;
            VBWindowContext.CompileError -= Error;
            errors.Should().BeEmpty();
        }
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }
}
