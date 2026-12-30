using System;
using Avalonia.Headless.XUnit;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/9254.
public partial class FormInstanceTests
{
    public static TheoryData<string, string, string, string> LoadUnloadErrors()
    {
        const string nothing = "91 Object variable or With block variable not set";
        const string required = "424 Object required";
        const string other = "361 Can't load or unload this object";
        const string outside = "9 Subscript out of range";
        // Error 5's text: docs/vb6-fidelity-oracle/strcomp-strconv-environ-switch-and-error.md.
        const string missing = "5 Invalid procedure call or argument";
        var rows = new TheoryData<string, string, string, string>();
        foreach (var verb in new[] { "Load", "Unload" })
        {
            foreach (var type in new[] { "Form2", "Form", "Object", "Control", "TextBox", "Collection" })
            {
                rows.Add(verb, $"Dim x As {type}", "x", nothing);
                rows.Add(verb, $"Dim x(1) As {type}", "x(1)", nothing);
            }
            rows.Add(verb, "Dim x As Form2: Set x = New Form2: Load x: Unload x: Set x = Nothing", "x", nothing);
            rows.Add(verb, "Dim x As Variant: Set x = Nothing", "x", nothing);
            rows.Add(verb, "", "Nothing", nothing);
            rows.Add(verb, "Dim x As Object", "(x)", nothing);
            rows.Add(verb, "Dim a(1) As Form2, x As Variant: x = a", "x(1)", nothing);
            rows.Add(verb, "Dim x(1) As Variant: Set x(1) = Nothing", "x(1)", nothing);
            rows.Add(verb, "Dim x As New Collection: x.Add Nothing", "x(1)", nothing);
            rows.Add(verb, "", "Me.PickAt(1)", nothing);
            rows.Add(verb, "", "PickAt(1)", nothing);

            rows.Add(verb, "Dim x As Variant", "x", required);
            foreach (var value in new[] { "5", "\"text\"", "\"Form2\"", "Null", "CVErr(5)", "Array(1, 2)" })
                rows.Add(verb, $"Dim x As Variant: x = {value}", "x", required);
            rows.Add(verb, "Dim x(1) As Variant: x(1) = 5", "x(1)", required);
            rows.Add(verb, "Dim x As New Collection: x.Add 5", "x.Item(1)", required);

            rows.Add(verb, "Dim x As New Collection", "x", other);
            rows.Add(verb, "Dim x As New Thing", "x", other);
            rows.Add(verb, "Dim x As New HasDefault", "x", other);
            foreach (var name in new[] { "App", "Screen", "Forms", "Text1.Font", "Text1", "Form2.Box1" })
                rows.Add(verb, "", name, other);
            rows.Add(verb, "Dim x As New Collection: x.Add Text1", "x.Item(1)", other);

            var element = verb == "Load" ? "360 Object already loaded" : "362 Can't unload controls created at design time";
            rows.Add(verb, "", "Form2.Box1(0)", element);
            rows.Add(verb, "Dim c As Object: Set c = Form2.Box1(0)", "c", element);
            rows.Add(verb, "", "Forms(99)", outside);
            rows.Add(verb, "Dim x(1) As Form2", "x(2)", outside);
            rows.Add(verb, "Dim x As Collection: Set x = New Collection", "x(1)", missing);
            rows.Add(verb, "Dim x As New Collection", "x(1)", missing);
        }
        return rows;
    }

    private static Run RunLoadUnload(string body)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var second = FormHeader.Replace("Form1", "Form2").Replace("VB.TextBox Text1", "VB.TextBox Box1\r\n      Index = 0");
        project.AddForm(new FormDeserializer().Deserialize(project, second, new NullSink())!);
        return RunFormIn(project, $"""
            Private Type Record
                n As Long
            End Type
            Public Function PickAt(ByVal i As Integer) As Form2
                Set PickAt = Nothing
            End Function
            Private Sub Form_Load()
                {body}
            End Sub
            """, ("Thing", ModuleKind.ClassModule, ""), ("HasDefault", ModuleKind.ClassModule, """
            Public Property Get Item() As Form2
            Attribute Item.VB_UserMemId = 0
                Debug.Print "read default"
                Set Item = Form2
            End Property
            """));
    }

    [AvaloniaTheory]
    [MemberData(nameof(LoadUnloadErrors))]
    public void LoadUnload_errors_are_trappable(string verb, string setup, string operand, string expected)
    {
        var run = RunLoadUnload($"""
            {setup}
            On Error Resume Next
            {verb} {operand}
            Debug.Print "next " & Err.Number & " " & Err.Description
            On Error GoTo Caught
            {verb} {operand}
            Exit Sub
            Caught:
            Debug.Print "caught " & Err.Number & " " & Err.Description
            """);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("next " + expected, "caught " + expected);
    }

    [AvaloniaTheory]
    [InlineData("Load")]
    [InlineData("Unload")]
    public void LoadUnload_calls_the_function_once_even_when_it_returns_Nothing(string verb)
    {
        var run = RunFormWithAsNewFormArray($"""
            Private calls As Long
            Private Function Pick() As Form2
                calls = calls + 1
                Set Pick = Nothing
            End Function
            Private Sub Form_Load()
                On Error Resume Next
                {verb} Pick()
                Debug.Print calls & " " & Err.Number & " " & Err.Description
            End Sub
            """);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("1 91 Object variable or With block variable not set");
    }

    [AvaloniaTheory]
    [InlineData("Dim x As Form2: Set x = New Form2: Load x: Unload x", "Load", "load|unload|start|load|0")]
    [InlineData("Dim x As Form2: Set x = New Form2: Load x: Unload x", "Unload", "load|unload|start|0")]
    [InlineData("Dim x As Form2: Set x = New Form2", "Unload", "start|0")]
    [InlineData("Dim x As New Form2", "Load", "start|load|0")]
    [InlineData("Dim x As New Form2", "Unload", "start|0")]
    public void LoadUnload_on_a_form_still_held(string setup, string verb, string expected)
    {
        var run = RunFormWithAsNewFormArray($"""
            Private Sub Form_Load()
                {setup}
                Debug.Print "start"
                On Error Resume Next
                {verb} x
                Debug.Print CStr(Err.Number)
            End Sub
            """, """
            Private Sub Form_Load()
                Debug.Print "load"
            End Sub
            Private Sub Form_Unload(Cancel As Integer)
                Debug.Print "unload"
            End Sub
            """);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(expected.Split('|'));
    }

    // Outside the measured rows, keep the existing refusal.
    [AvaloniaTheory]
    [InlineData("Load", "Dim x As Long")]
    [InlineData("Unload", "Dim x As Long")]
    [InlineData("Load", "Dim x As Record")]
    [InlineData("Unload", "Dim x As Record")]
    [InlineData("Load", "Dim x As Object: Set x = Form2.Box1(0): Unload Form2")]
    public void LoadUnload_keeps_the_refusal_outside_the_table(string verb, string setup)
    {
        var run = RunLoadUnload($"{setup}\nOn Error Resume Next\n{verb} x\nDebug.Print \"after\"");

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
            .Which.Message.Should().Be($"{verb} is only supported for control array elements (e.g. {verb} Command1(i))");
        run.Printed.Should().BeEmpty();
    }
}
