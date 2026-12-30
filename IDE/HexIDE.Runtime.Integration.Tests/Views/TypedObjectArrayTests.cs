using System;
using System.Collections.Generic;
using System.Threading;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code: https://github.com/hexide-io/HexIDE/issues/9129.
public class TypedObjectArrayTests
{
    public static TheoryData<string, string, string> StoreRows
    {
        get
        {
            var rows = new TheoryData<string, string, string>();
            foreach (var type in new[] { "TextBox", "CommandButton", "Form", "Form1", "MDIForm", "VB.TextBox" })
            foreach (var declaration in new[] { "local", "module", "Public", "Static", "two dimensions", "dynamic", "Preserve", "ReDim As" })
            foreach (var source in new[] { "Object", "Variant" })
                rows.Add(type, declaration, source);
            foreach (var source in new[] { "Object", "Variant" })
                rows.Add("MDIForm", "scalar", source);
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(StoreRows))]
    public void Set_checks_the_object_and_preserves_the_reference_on_error(string type, string declaration, string source)
    {
        var (module, setup, target) = declaration switch
        {
            "module" => ($"Dim slots(2) As {type}", "", "slots(1)"),
            "Public" => ($"Public slots(2) As {type}", "", "Module1.slots(1)"),
            "Static" => ("", $"Static slots(2) As {type}", "slots(1)"),
            "two dimensions" => ("", $"Dim slots(2, 2) As {type}", "slots(1, 1)"),
            "dynamic" or "Preserve" => ("", $"Dim slots() As {type}\nReDim slots(2)", "slots(1)"),
            "ReDim As" => ("", $"ReDim slots(2) As {type}", "slots(1)"),
            "scalar" => ("", $"Dim slots As {type}", "slots"),
            _ => ("", $"Dim slots(2) As {type}", "slots(1)"),
        };
        var valid = type switch
        {
            "TextBox" or "VB.TextBox" => "Form1.Text1",
            "CommandButton" => "Form1.Command1",
            "MDIForm" => "MDIForm1",
            _ => "Form1",
        };
        var statements = new List<string>();
        var expected = new List<string> { "True", "True" };
        foreach (var candidate in new[] { "Form1.Text1", "Form1.Command1", "Form1", "Form2", "MDIForm1", "New Class1", "New Collection", "Nothing" })
        {
            var accepted = candidate == valid || candidate == "Nothing"
                || type == "Form" && candidate is "Form2" or "MDIForm1";
            var held = accepted ? "incoming" : valid;
            statements.Add($"""
                Set {target} = {valid}
                Set incoming = {candidate}
                Err.Clear
                Set {target} = incoming
                Debug.Print Err.Number & "|" & ({target} Is {held})
                """);
            expected.Add(accepted ? "0|True" : "13|True");
        }

        Run($"""
            {setup}
            Dim incoming As {source}
            Debug.Print {target} Is Nothing
            Set {target} = {valid}
            {(declaration == "Preserve" ? "ReDim Preserve slots(3)" : "")}
            Debug.Print {target} Is {valid}
            On Error Resume Next
            {string.Join('\n', statements)}
            """, module).Should().Equal(expected);
    }

    [AvaloniaTheory]
    [InlineData("TextBox", "Form1.Text1")]
    [InlineData("CommandButton", "Form1.Command1")]
    [InlineData("Form", "Form2")]
    [InlineData("Form1", "Form1")]
    [InlineData("MDIForm", "MDIForm1")]
    [InlineData("Control", "Form1.Text1")]
    [InlineData("Object", "Form1.Text1")]
    [InlineData("Class1", "New Class1")]
    [InlineData("Collection", "New Collection")]
    public void For_Each_visits_the_set_and_unset_elements(string type, string instance)
    {
        Run($"""
            Dim slots(1) As {type}, item, original As Object
            Set original = {instance}
            Set slots(0) = original
            For Each item In slots
                Debug.Print (item Is original) & "|" & (item Is Nothing)
            Next
            """).Should().Equal("True|False", "False|True");
    }

    [AvaloniaTheory]
    [InlineData("TextBox", "Form1.Text1", "Form1.Command1")]
    [InlineData("CommandButton", "Form1.Command1", "Form1.Text1")]
    [InlineData("Form", "Form1", "Form1.Text1")]
    [InlineData("Form1", "Form1", "Form2")]
    [InlineData("MDIForm", "MDIForm1", "Form1")]
    public void A_Variant_copy_takes_another_class_without_changing_the_original(string type, string valid, string wrong)
    {
        Run($"""
            Dim slots(1) As {type}, copy As Variant
            Set slots(1) = {valid}
            copy = slots
            Debug.Print copy(1) Is {valid}
            On Error Resume Next
            Set copy(1) = {wrong}
            Debug.Print Err.Number & "|" & (copy(1) Is {wrong}) & "|" & (slots(1) Is {valid})
            Err.Clear
            Set slots(1) = {wrong}
            Debug.Print Err.Number & "|" & (slots(1) Is {valid})
            """).Should().Equal("True", "0|True|True", "13|True");
    }

    // Whichever Variant the array is in, its elements take any object, and the first array keeps its own (measured, native and p-code, 558 rows).
    [AvaloniaTheory]
    [InlineData("TextBox", "Form1.Text1", "Form1.Command1")]
    [InlineData("Form1", "Form1", "Form2")]
    [InlineData("Control", "Form1.Text1", "New Collection")]
    [InlineData("Class1", "New Class1", "New Collection")]
    [InlineData("Collection", "New Collection", "New Class1")]
    public void An_array_in_any_Variant_takes_any_object(string type, string valid, string other)
    {
        var ways = new (string Copy, string Element)[]
        {
            ("Dim v As Variant: v = slots", "v(1)"),
            ("Dim r As Holder: r.V = slots", "r.V(1)"),
            ("Dim r(1) As Holder: r(1).V = slots", "r(1).V(1)"),
            ("Dim r As Holder: r.W(1) = slots", "r.W(1)(1)"),
            ("Dim w(1) As Variant: w(0) = slots", "w(0)(1)"),
            ("Dim v As Variant: v = Array(slots)", "v(0)(1)"),
            ("Dim v As Variant, w As Variant: v = slots: w = v", "w(1)"),
        };
        foreach (var (copy, element) in ways)
            Run($"""
                Dim slots(1) As {type}, o As Object, kept As Object
                Set slots(1) = {valid}
                Set kept = slots(1)
                {copy}
                Set o = {other}
                On Error Resume Next
                Set {element} = o
                Debug.Print Err.Number & "|" & ({element} Is o) & "|" & (slots(1) Is kept)
                """, "Public Type Holder\nV As Variant\nW(1) As Variant\nEnd Type").Should().Equal(["0|True|True"], copy);
    }

    // A ByRef Variant parameter shares the caller's array, so that has the other object afterwards. One declared x() As TextBox stays typed.
    [AvaloniaTheory]
    [InlineData("ByVal x As Variant", "0|True")]
    [InlineData("x As Variant", "0|False")]
    [InlineData("x() As TextBox", "13|True")]
    public void A_parameter_takes_another_object_only_where_it_is_a_Variant(string parameter, string expected)
    {
        Run("""
            Dim slots(1) As TextBox
            Set slots(1) = Form1.Text1
            Take slots
            Debug.Print Number & "|" & (slots(1) Is Form1.Text1)
            """, procedures: $"""
            Sub Take({parameter})
                Dim o As Object
                Set o = Form1.Command1
                On Error Resume Next
                Set x(1) = o
                Number = Err.Number
            End Sub
            """, moduleDeclarations: "Private Number As Long").Should().Equal(expected);
    }

    [AvaloniaFact]
    public void A_typed_array_takes_the_array_back_with_what_is_in_it()
    {
        Run("""
            Dim slots(1) As TextBox, again() As TextBox, v As Variant
            v = slots
            Set v(1) = New Collection
            again = v
            Debug.Print TypeName(again(1)) & UBound(again)
            """).Should().Equal("Collection1");
    }

    [AvaloniaFact]
    public void An_unset_TextBox_element_raises_91_on_member_access()
    {
        Run("""
            Dim slots(1) As TextBox
            On Error Resume Next
            Debug.Print slots(0).Text
            Debug.Print CStr(Err.Number)
            """).Should().Equal("91");
    }

    [AvaloniaTheory]
    [InlineData("parameter", "Take slots", """
        Sub Take(x() As TextBox)
            Debug.Print x(0) Is Form1.Text1
        End Sub
        """)]
    [InlineData("return", "Dim result As Variant\nresult = Build()\nDebug.Print result(0) Is Form1.Text1", """
        Function Build() As TextBox()
            Dim local(1) As TextBox
            Set local(0) = Form1.Text1
            Build = local
        End Function
        """)]
    [InlineData("whole assignment", "Dim other() As TextBox\nother = slots\nDebug.Print other(0) Is Form1.Text1", "")]
    public void Probe_array_boundaries(string operation, string body, string procedures)
    {
        Run($"""
            Dim slots(1) As TextBox
            Set slots(0) = Form1.Text1
            On Error Resume Next
            {body}
            Debug.Print "{operation}|" & Err.Number
            """, procedures: procedures).Should().Equal("True", $"{operation}|0");
    }

    [AvaloniaTheory]
    [InlineData("Control", "Form1.Text1", "Form1", "13")]
    [InlineData("Class1", "New Class1", "Form1.Command1", "13")]
    [InlineData("Collection", "New Collection", "New Class1", "13")]
    [InlineData("Object", "Form1.Text1", "Form1.Command1", "0")]
    [InlineData("TextBox field", "Form1.Text1", "Form1.Command1", "13")]
    public void Existing_object_array_declarations_keep_their_Set_rules(string type, string valid, string other, string expected)
    {
        var field = type == "TextBox field";
        var target = field ? "udt.slots(1)" : "slots(1)";
        Run($"""
            {(field ? "Dim udt As Holder" : $"Dim slots(2) As {type}")}
            Dim original As Object, incoming As Variant
            Set original = {valid}
            Set {target} = original
            Set incoming = {other}
            On Error Resume Next
            Set {target} = incoming
            Debug.Print Err.Number & "|" & ({target} Is {(expected == "0" ? "incoming" : "original")})
            """, field ? "Private Type Holder\nslots(2) As TextBox\nEnd Type" : "").Should().Equal($"{expected}|True");
    }

    internal static List<string> Run(string body, string moduleDeclarations = "", string procedures = "")
        => Run(body, moduleDeclarations, procedures, _ => { });

    internal static List<string> Run(string body, string moduleDeclarations, string procedures, Action<ProjectDefinition> configure)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        AddForm("Form1", "Form", """
            Begin VB.TextBox Text1
                Left = 0
            End
            Begin VB.CommandButton Command1
                Left = 0
            End
            """);
        AddForm("Form2", "Form");
        AddForm("MDIForm1", "MDIForm");
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode($"""
            Option Explicit
            {moduleDeclarations}
            Sub Main()
            {body}
            End Sub
            {procedures}
            """.ReplaceLineEndings("\r\n"));
        project.AddModule(module);
        var cls = new ModuleDefinition(project, "Class1", ModuleKind.ClassModule);
        cls.UpdateCode("Public N As Integer\r\n");
        project.AddModule(cls);
        configure(project);

        var printed = new List<string>();
        var errors = new List<Exception>();
        void Faulted(VBWindowContext _, Exception error) => errors.Add(error);
        void RuntimeError(VBWindowContext _, VBRunTimeException error) => errors.Add(error);
        void CompileError(VBWindowContext _, VBCompileErrorException error) => errors.Add(error);
        VBDebugConsole.Output += printed.Add;
        VBWindowContext.Faulted += Faulted;
        VBWindowContext.RunTimeError += RuntimeError;
        VBWindowContext.CompileError += CompileError;
        using var cancellation = new CancellationTokenSource();
        try
        {
            var run = VBLoader.RunMadeProgram(project, cancellation.Token, out _, null, commandLine: null, waitForForms: false);
            Dispatcher.UIThread.RunJobs();
            run.IsCompleted.Should().BeTrue("Sub Main completed on the dispatcher");
            run.GetAwaiter().GetResult();
            errors.Should().BeEmpty();
            return printed;
        }
        finally
        {
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            VBDebugConsole.Output -= printed.Add;
            VBWindowContext.Faulted -= Faulted;
            VBWindowContext.RunTimeError -= RuntimeError;
            VBWindowContext.CompileError -= CompileError;
        }

        void AddForm(string name, string kind, string controls = "")
        {
            var source = $"""
                VERSION 5.00
                Begin VB.{kind} {name}
                {controls}
                End
                Attribute VB_Name = "{name}"
                """;
            project.AddForm(new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new ErrorSink())!);
        }
    }

    private sealed class ErrorSink : IDeserializeErrorSink
    {
        public void LogError(string error) => throw new InvalidOperationException(error);
    }
}
