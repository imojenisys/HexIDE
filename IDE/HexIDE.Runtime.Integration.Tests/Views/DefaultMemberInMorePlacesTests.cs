using System;
using System.Collections.Generic;
using System.Threading;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class DefaultMemberInMorePlacesTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    // #9233, SP6 native and p-code. Text measurement and positioning take a typed argument (#9227, row a).
    [AvaloniaTheory]
    [InlineData("Object", "Form1.TextWidth(a) > 0", "", "Form1.TextWidth(5) > 0", 0)]
    [InlineData("Variant", "Form1.TextWidth(a)", "", "Form1.TextWidth(5)", 13)]
    [InlineData("Object", "Me.TextHeight(a)", "", "Me.TextHeight(5)", 0)]
    [InlineData("Variant", "Me.TextHeight(a)", "", "Me.TextHeight(5)", 13)]
    [InlineData("Object", "TextWidth(a)", "", "TextWidth(5)", 0)]
    [InlineData("Object", "Picture1.TextWidth(Str:=a)", "", "Picture1.TextWidth(5)", 0)]
    [InlineData("Variant", "Picture1.TextWidth(a)", "", "Picture1.TextWidth(5)", 13)]
    [InlineData("Object", "Picture1.TextHeight(a)", "", "Picture1.TextHeight(5)", 0)]
    [InlineData("Variant", "Picture1.TextHeight(a)", "", "Picture1.TextHeight(5)", 13)]
    [InlineData("Object", "CurrentX", "Print Tab(a); 1;", "CurrentX", 0)]
    [InlineData("Variant", "CurrentX", "Print Tab(a); 1;", "CurrentX", 13)]
    [InlineData("Object", "Picture1.CurrentX", "Picture1.Print Spc(a); 1;", "Picture1.CurrentX", 0)]
    [InlineData("Variant", "Picture1.CurrentX", "Picture1.Print Spc(a); 1;", "Picture1.CurrentX", 13)]
    public void Form_and_picture_box_arguments_read_with_the_typed_limit(string holder, string expression,
        string statement, string scalarExpression, int error)
    {
        var printed = Run($"""
            Dim leaf As New Amount, middle As New Amount, outer As New Amount, a As {holder}
            Dim r As Variant, expected As Variant, e As Long
            leaf.Given = 5
            Set middle.Given = leaf: Set outer.Given = middle: Set a = outer
            {statement.Replace("(a)", "(5)")}
            expected = {scalarExpression}
            CurrentX = 0: Picture1.CurrentX = 0
            On Error Resume Next
            {statement}
            r = {expression}
            e = Err.Number
            Debug.Print CStr(e) & ":" & CStr(outer.Reads + middle.Reads + leaf.Reads) & ":" & CStr(r = expected)
            """);

        printed.Should().ContainSingle().Which.Trim().Should().Be(error == 0 ? "0:3:True" : "13:2:False");
    }

    [AvaloniaFact]
    public void A_forms_TextWidth_reads_the_measured_value()
    {
        var printed = Run("""
            Dim a As New Amount
            a.Given = 5
            Debug.Print CStr(Form1.TextWidth(a) > 0) & ":" & CStr(a.Reads)
            """);

        printed.Should().ContainSingle().Which.Trim().Should().Be("True:1");
    }

    // #8112 and #9233. A TextBox index supplies a String key, and the existing scalar conversions still work.
    [AvaloniaFact]
    public void Array_and_Collection_calls_still_read_a_TextBox()
    {
        var printed = Run("""
            Dim c As New Collection
            c.Add 4, "k": c.Add 9
            Text1.Text = "k"
            Debug.Print CStr(c(Text1)) & ":" & CStr(c("k")) & ":" & CStr(c(2))
            Text1.Text = "5"
            Debug.Print Join(Array(Text1, 1)) & ":" & Format$(7, Text1)
            """);

        printed.ConvertAll(value => value.Trim()).Should().Equal("4:4:9", "5 1:5");
    }

    private static List<string> Run(string code)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var amount = new ModuleDefinition(project, "Amount", ModuleKind.ClassModule);
        amount.UpdateCode("""
            Public Given As Variant
            Public Reads As Long
            Public Property Get Value() As Variant
            Attribute Value.VB_UserMemId = 0
                Reads = Reads + 1
                If IsObject(Given) Then Set Value = Given Else Value = Given
            End Property
            """);
        project.AddModule(amount);
        var form = new FormDeserializer().Deserialize(project, $"""
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.PictureBox Picture1
               End
               Begin VB.TextBox Text1
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
            {code}
            End Sub
            """.ReplaceLineEndings("\r\n"), new NullSink())!;
        project.AddForm(form);
        var output = new List<string>();
        var errors = new List<Exception>();
        void OnFault(VBWindowContext _, Exception error) => errors.Add(error);
        void OnRuntimeError(VBWindowContext _, VBRunTimeException error) => errors.Add(error);
        void OnCompileError(VBWindowContext _, VBCompileErrorException error) => errors.Add(error);
        VBDebugConsole.Output += output.Add;
        VBWindowContext.Faulted += OnFault;
        VBWindowContext.RunTimeError += OnRuntimeError;
        VBWindowContext.CompileError += OnCompileError;
        try
        {
            VBLoader.RunForm(form, CancellationToken.None, out var window);
            try { Dispatcher.UIThread.RunJobs(); }
            finally { window.Close(); }
        }
        finally
        {
            VBDebugConsole.Output -= output.Add;
            VBWindowContext.Faulted -= OnFault;
            VBWindowContext.RunTimeError -= OnRuntimeError;
            VBWindowContext.CompileError -= OnCompileError;
        }
        errors.Should().BeEmpty();
        return output;
    }
}
