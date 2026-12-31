using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Avalonia.Threading;
using HexIDE.Integration.Tests;
using HexIDE.Runtime;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/8068 (31 December measurements).
public class FormOwnMemberTests
{
    [AvaloniaTheory]
    [InlineData("BorderStyle", "", "Integer", "2", "3", "3")]
    [InlineData("ControlBox", "", "Boolean", "True", "0", "False")]
    [InlineData("MinButton", "", "Boolean", "True", "0", "False")]
    [InlineData("MaxButton", "", "Boolean", "True", "0", "False")]
    [InlineData("ShowInTaskbar", "", "Boolean", "True", "0", "False")]
    [InlineData("StartUpPosition", "", "Integer", "0", "3", "3")]
    [InlineData("StartUpPosition", "MDIForm", "Integer", "0", "3", "3")]
    [InlineData("ClipControls", "", "Boolean", "True", "0", "False")]
    [InlineData("KeyPreview", "", "Boolean", "False", "-1", "True")]
    [InlineData("PaletteMode", "", "Integer", "0", "2", "2")]
    [InlineData("Palette", "", "Picture", "0", null, null)]
    [InlineData("OLEDropMode", "", "Integer", "0", "1", "1")]
    [InlineData("OLEDropMode", "MDIForm", "Integer", "0", "1", "1")]
    [InlineData("LinkTopic", "", "String", "", "\"saved\"", "saved")]
    [InlineData("LinkTopic", "MDIForm", "String", "", "\"saved\"", "saved")]
    [InlineData("LinkMode", "", "Integer", "0", "1", "1")]
    [InlineData("LinkMode", "MDIForm", "Integer", "0", "1", "1")]
    [InlineData("Moveable", "", "Boolean", "True", "0", "False")]
    [InlineData("Moveable", "MDIForm", "Boolean", "True", "0", "False")]
    [InlineData("HasDC", "", "Boolean", "True", "0", "False")]
    [InlineData("WhatsThisHelp", "", "Boolean", "False", "-1", "True")]
    [InlineData("WhatsThisHelp", "MDIForm", "Boolean", "False", "-1", "True")]
    [InlineData("WhatsThisButton", "", "Boolean", "False", "-1", "True")]
    [InlineData("MDIChild", "", "Boolean", "False", null, null)]
    public void Reads_type_and_value_before_and_after_Show(string member, string root, string type, string omitted,
        string? saved, string? expected)
    {
        var suffix = member == "Palette" ? ".Type" : "";
        var main = $"""
            Dim o As Object
            Set o = Form1
            Debug.Print TypeName(Form1.{member}) & "|" & Form1.{member}{suffix}
            Debug.Print TypeName(o.{member}) & "|" & o.{member}{suffix}
            Form1.Show
            Debug.Print TypeName(Form1.{member}) & "|" & Form1.{member}{suffix}
            Debug.Print TypeName(o.{member}) & "|" & o.{member}{suffix}
            """;
        Expect(main, "", type + "|" + omitted);
        if (saved is not null)
            Expect(main, $"{member} = {saved}", type + "|" + expected);

        void Expect(string code, string lines, string value)
        {
            var run = Run(code, lines, root: root.Length == 0 ? "Form" : root);
            run.Errors.Should().BeEmpty();
            run.Printed.Should().Equal(value, value, value, value);
        }
    }

    // Repeated properties take the last readable line: docs/vb6-fidelity-oracle/a-property-named-twice-and-a-measurement-vb6-cant-set-in-a-frm.md.
    [AvaloniaFact]
    public void MDIChild_reads_the_flag_the_loader_used()
    {
        var run = Run("Debug.Print CStr(Form1.MDIChild)", "MDIChild = -1\r\nMDIChild = 0");
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("False");
    }

    [AvaloniaFact]
    public void Fixed_dialog_reads_its_saved_flags_even_without_the_window_buttons()
    {
        var run = Run("""
            Dim o As Object
            Set o = Form1
            Form1.Show
            Debug.Print o.BorderStyle & "|" & o.ControlBox & "|" & o.MinButton & "|" & o.MaxButton & "|" & o.ShowInTaskbar
            """, "BorderStyle = 3");
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("3|True|True|True|True");
    }

    // A child with StartUpPosition 0 loads in VB6. See the maximizing-child section of
    // docs/vb6-fidelity-oracle/an-mdi-form-and-its-child-at-run-time.md.
    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("StartUpPosition = 0")]
    public void MDI_child_has_Form_members(string lines)
    {
        var run = Run("""
            Dim o As Object
            Set o = Form1
            Debug.Print Form1.MDIChild & "|" & Form1.StartUpPosition
            Form1.Show
            Debug.Print o.MDIChild & "|" & o.StartUpPosition
            """, "MDIChild = -1\r\n" + lines, child: true);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("True|0", "True|0");
    }

    [AvaloniaTheory]
    [InlineData("BorderStyle")]
    [InlineData("ClipControls")]
    [InlineData("KeyPreview")]
    [InlineData("PaletteMode")]
    [InlineData("Palette")]
    [InlineData("ControlBox")]
    [InlineData("MinButton")]
    [InlineData("MaxButton")]
    [InlineData("ShowInTaskbar")]
    [InlineData("HasDC")]
    [InlineData("WhatsThisButton")]
    [InlineData("MDIChild")]
    public void MDIForm_refuses_Form_only_members(string member)
    {
        var early = Run($"Debug.Print Form1.{member}", root: "MDIForm");
        early.Errors.Should().ContainSingle().Which.Should().BeAssignableTo<VBMethodOrDataMemberNotFoundException>();

        var late = Run($"""
            Dim o As Object
            Set o = Form1
            On Error Resume Next
            Debug.Print o.{member}
            Debug.Print CStr(Err.Number)
            Err.Clear
            o.{member} = 0
            Debug.Print CStr(Err.Number)
            """, root: "MDIForm");
        late.Errors.Should().BeEmpty();
        late.Printed.Should().Equal("438", "438");
    }

    [AvaloniaTheory]
    [InlineData("StartUpPosition")]
    [InlineData("ControlBox")]
    [InlineData("MinButton")]
    [InlineData("MaxButton")]
    [InlineData("ShowInTaskbar")]
    [InlineData("HasDC")]
    [InlineData("Moveable")]
    [InlineData("WhatsThisHelp")]
    [InlineData("WhatsThisButton")]
    [InlineData("MDIChild")]
    public void Read_only_assignments_refuse_with_the_measured_error(string member)
    {
        var early = Run($"Form1.{member} = 0");
        early.Errors.Should().ContainSingle().Which.Should().BeOfType<VBCompileErrorException>()
            .Which.Message.Should().Contain(FormMembers.AssignToReadOnly);

        var late = Run($"""
            Dim o As Object
            Set o = Form1
            On Error Resume Next
            o.{member} = 0
            Debug.Print Err.Number & "|" & Err.Description
            Err.Clear
            o.{member} = -1
            Debug.Print Err.Number & "|" & Err.Description
            """);
        late.Errors.Should().BeEmpty();
        var expected = $"382|'{member}' property cannot be set at run time";
        late.Printed.Should().Equal(expected, expected);
    }

    [AvaloniaTheory]
    [InlineData("Form1")]
    [InlineData("o")]
    public void Writable_scalar_properties_read_back_and_check_measured_values(string receiver)
    {
        var run = Run($"""
            Dim o As Object
            Set o = Form1
            {receiver}.ClipControls = False
            {receiver}.KeyPreview = True
            {receiver}.PaletteMode = 1
            {receiver}.OLEDropMode = 1
            {receiver}.LinkTopic = "topic"
            Debug.Print o.ClipControls & "|" & o.KeyPreview & "|" & o.PaletteMode & "|" & o.OLEDropMode & "|" & o.LinkTopic
            {receiver}.PaletteMode = 2
            {receiver}.OLEDropMode = 0
            {receiver}.LinkTopic = 5
            Debug.Print o.PaletteMode & "|" & o.OLEDropMode & "|" & o.LinkTopic
            {receiver}.PaletteMode = 0
            Debug.Print CStr(o.PaletteMode)
            """);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("False|True|1|1|topic", "2|0|5", "0");
    }

    [AvaloniaTheory]
    [InlineData("Form1", "ClipControls", "\"a\"", "13")]
    [InlineData("o", "ClipControls", "\"a\"", "13")]
    [InlineData("Form1", "PaletteMode", "3", "380")]
    [InlineData("o", "PaletteMode", "-1", "380")]
    [InlineData("Form1", "OLEDropMode", "2", "380")]
    [InlineData("o", "OLEDropMode", "3", "380")]
    [InlineData("o", "OLEDropMode", "-1", "380")]
    [InlineData("Form1", "LinkMode", "0", "382")]
    [InlineData("o", "LinkMode", "0", "382")]
    [InlineData("o", "LinkMode", "1", "382")]
    [InlineData("Form1", "LinkMode", "2", "380")]
    [InlineData("o", "LinkMode", "3", "380")]
    [InlineData("Form1", "LinkTopic", "Null", "94")]
    [InlineData("o", "LinkTopic", "Null", "13")]
    public void Invalid_assignments_raise_measured_errors(string receiver, string member, string value, string error)
    {
        var run = Run($"""
            Dim o As Object
            Set o = Form1
            On Error Resume Next
            {receiver}.{member} = {value}
            Debug.Print CStr(Err.Number)
            """);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(error);
    }

    [AvaloniaTheory]
    [InlineData("Form1")]
    [InlineData("o")]
    public void Setting_Palette_takes_a_picture_or_Nothing_and_keeps_PaletteMode(string receiver)
    {
        var bitmap = LoadPictureFileTests.Literal(Path.Combine(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests",
            "TestData", "SavePicture", "x24.bmp"));
        var run = Run($"""
            Dim o As Object, p As Picture
            Set o = Form1
            Set p = LoadPicture({bitmap})
            Set {receiver}.Palette = p
            Debug.Print o.Palette.Type = p.Type
            Set {receiver}.Palette = LoadPicture()
            Debug.Print CStr(o.Palette.Type)
            Set {receiver}.Palette = p
            Set {receiver}.Palette = Nothing
            Debug.Print TypeName(o.Palette) & "|" & o.Palette.Type & "|" & o.PaletteMode
            """, "PaletteMode = 2");
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("True", "0", "Picture|0|2");
    }

    [AvaloniaFact]
    public void Code_assignments_are_per_instance_and_reload_from_the_file()
    {
        var run = Run("""
            Dim first As New Form1, second As New Form1
            Load first
            Load second
            first.LinkTopic = "first"
            first.PaletteMode = 2
            second.LinkTopic = "second"
            Debug.Print first.LinkTopic & "|" & first.PaletteMode
            Debug.Print second.LinkTopic & "|" & second.PaletteMode
            Unload first
            Load first
            Debug.Print first.LinkTopic & "|" & first.PaletteMode
            """, "LinkTopic = \"saved\"\r\nPaletteMode = 1");
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("first|2", "second|1", "saved|1");
    }

    [AvaloniaFact]
    public void NegotiateMenus_is_absent_early_and_raises_393_or_382_through_Object()
    {
        var early = Run("Debug.Print Form1.NegotiateMenus");
        early.Errors.Should().ContainSingle().Which.Should().BeAssignableTo<VBMethodOrDataMemberNotFoundException>();

        var late = Run("""
            Dim o As Object
            Set o = Form1
            On Error Resume Next
            Debug.Print o.NegotiateMenus
            Debug.Print Err.Number & "|" & Err.Description
            Err.Clear
            o.NegotiateMenus = 0
            Debug.Print CStr(Err.Number)
            """);
        late.Errors.Should().BeEmpty();
        late.Printed.Should().Equal("393|Get not supported at runtime", "382");
    }

    [AvaloniaTheory]
    [InlineData("Form1.WhatsThisMode")]
    [InlineData("Call o.WhatsThisMode()")]
    [InlineData("Form1.OLEDrag")]
    [InlineData("Call o.OLEDrag()")]
    [InlineData("CallByName o, \"OLEDrag\", VbMethod")]
    public void Methods_return_without_error_in_the_measured_no_op_cases(string call)
    {
        var run = Run($"""
            Dim o As Object
            Set o = Form1
            {call}
            Debug.Print "after"
            """);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("after");
    }

    [AvaloniaTheory]
    [InlineData("WhatsThisMode")]
    [InlineData("OLEDrag")]
    [InlineData("PrintForm")]
    public void Methods_with_an_argument_through_Object_raise_450(string name)
    {
        var run = Run($"""
            Dim o As Object
            Set o = Form1
            On Error Resume Next
            o.{name} 1
            Debug.Print CStr(Err.Number)
            """);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("450");
    }

    [AvaloniaFact]
    public void OLEDrag_as_a_value_raises_438_through_Object()
    {
        var run = Run("""
            Dim o As Object, v
            Set o = Form1
            On Error Resume Next
            v = o.OLEDrag
            Debug.Print CStr(Err.Number)
            """);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("438");
    }

    [AvaloniaTheory]
    [InlineData("Form1.BorderStyle = 3", "", "", "BorderStyle", "#8068")]
    [InlineData("Form1.PrintForm", "", "", "PrintForm", "#9114")]
    [InlineData("Form1.WhatsThisMode", "WhatsThisHelp = -1", "", "WhatsThisMode", "#9114")]
    [InlineData("Form1.OLEDrag", "", "Private Sub Form_OLEStartDrag(Data As DataObject, AllowedEffects As Long)\r\nEnd Sub", "OLEDrag", "#9114")]
    public void Deferred_operations_refuse_by_name(string statement, string lines, string events, string member, string issue)
    {
        var run = Run(statement, lines, events: events);
        run.Errors.Should().ContainSingle().Which.Should().BeAssignableTo<NotImplementedException>()
            .Which.Message.Should().Contain(member).And.Contain(issue);
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    private sealed record FormRun(List<string> Printed, List<Exception> Errors);

    private static FormRun Run(string main, string lines = "", string root = "Form", string events = "", bool child = false)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        if (child)
            AddForm("MDIForm1", "MDIForm", "", "");
        AddForm("Form1", root, lines, events);
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode($"Option Explicit\r\nSub Main()\r\n{main}\r\nEnd Sub\r\n".ReplaceLineEndings("\r\n"));
        project.AddModule(module);

        var run = new FormRun([], []);
        void Faulted(VBWindowContext _, Exception e) => run.Errors.Add(e);
        void RuntimeError(VBWindowContext _, VBRunTimeException e) => run.Errors.Add(e);
        void CompileError(VBWindowContext _, VBCompileErrorException e) => run.Errors.Add(e);
        VBDebugConsole.Output += run.Printed.Add;
        VBWindowContext.Faulted += Faulted;
        VBWindowContext.RunTimeError += RuntimeError;
        VBWindowContext.CompileError += CompileError;
        using var cancellation = new CancellationTokenSource();
        try
        {
            var task = VBLoader.RunMadeProgram(project, cancellation.Token, out _, null, commandLine: null, waitForForms: false);
            Dispatcher.UIThread.RunJobs();
            task.IsCompleted.Should().BeTrue("the dispatcher has completed the fixture's run");
            task.GetAwaiter().GetResult();
        }
        catch (Exception error) when (error is NotImplementedException or VBCompileErrorException)
        {
            run.Errors.Add(error);
        }
        finally
        {
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            VBDebugConsole.Output -= run.Printed.Add;
            VBWindowContext.Faulted -= Faulted;
            VBWindowContext.RunTimeError -= RuntimeError;
            VBWindowContext.CompileError -= CompileError;
        }
        return run;

        void AddForm(string name, string kind, string properties, string code)
        {
            var source = $"""
                VERSION 5.00
                Begin VB.{kind} {name}
                   Caption = "{name}"
                   ClientWidth = 3000
                   ClientHeight = 2000
                {properties}
                End
                Attribute VB_Name = "{name}"
                {code}
                """;
            var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new Sink());
            form.Should().NotBeNull();
            project.AddForm(form!);
        }
    }
}
