using System.Collections.Generic;
using System.Threading.Tasks;
using HexIDE.Runtime;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class ProjectQualifiedFormStoreTests
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form F
           Caption = "one"
           ClientHeight = 2000
           ClientWidth = 4000
           ClientLeft = 120
           Begin VB.TextBox Text1
              Left = 120
              Text = "first"
           End
           Begin VB.PictureBox P1
              Left = 120
           End
           Begin VB.Image Im
              Index = 1
              Left = 120
           End
        """;

    // VB6 SP6 p-code, #9356. The explicit Let has the same destination as the unadorned assignment.
    // The numeric TextBox row is from a-control-where-a-value-is-wanted-is-its-default-member.md (#8114).
    [AvaloniaTheory]
    [InlineData("Shop.F.Caption = \"two\"", "Shop.F.Caption", "F.Caption", "two")]
    [InlineData("Let Shop.F.Caption = \"two\"", "Shop.F.Caption", "F.Caption", "two")]
    [InlineData("Shop.F.Text1.Text = \"x\"", "Shop.F.Text1.Text", "F.Text1.Text", "x")]
    [InlineData("Shop.F.Text1 = \"y\"", "Shop.F.Text1.Text", "F.Text1.Text", "y")]
    [InlineData("Shop.F.Text1 = 5", "Shop.F.Text1.Text", "F.Text1.Text", "5")]
    [InlineData("Shop.F.P1.Left = 45", "Shop.F.P1.Left", "F.P1.Left", "45")]
    [InlineData("Shop.F.Im(1).Left = 75", "Shop.F.Im(1).Left", "F.Im(1).Left", "75")]
    [InlineData("Shop.F.Tag2 = 5", "Shop.F.Tag2", "F.Tag2", "5")]
    [InlineData("Shop.F!Text1.Text = \"z\"", "Shop.F!Text1.Text", "F!Text1.Text", "z")]
    [InlineData("Set Shop.F.Obj = App", "Shop.F.Obj Is App", "F.Obj Is App", "True")]
    [InlineData("With Shop.F: .Caption = \"three\": End With", "Shop.F.Caption", "F.Caption", "three")]
    [InlineData("s = Shop.F.Caption", "s", "F.Caption", "one")]
    [InlineData("Shop.F.Move 0", "Shop.F.Left", "F.Left", "0")]
    public async Task Form_member_rows(string statement, string qualified, string bare, string expected)
    {
        var printed = await Run($$"""
            Sub Main()
                Dim s As String
                On Error Resume Next
                {{statement}}
                Debug.Print CStr(Err.Number)
                On Error GoTo 0
                Debug.Print CStr({{qualified}})
                Debug.Print CStr({{bare}})
                Unload F
            End Sub
            """);
        printed.Should().Equal("0", expected, expected);
    }

    // A local can shadow the qualifier in members-qualified-by-the-projects-name.md (#6866).
    // #9356 asks that the existing parameter and module-variable lookups keep the same precedence.
    [AvaloniaTheory]
    [InlineData("", "Dim Shop As New Holder", "Private Sub Probe()", "Probe")]
    [InlineData("", "", "Private Sub Probe(ByVal Shop As Holder)", "Dim h As New Holder: Probe h")]
    [InlineData("Private Shop As New Holder", "", "Private Sub Probe()", "Probe")]
    public async Task A_variable_named_like_the_project_wins(string moduleDeclaration, string localDeclaration,
        string procedure, string call)
    {
        var printed = await Run($$"""
            {{moduleDeclaration}}
            {{procedure}}
                {{localDeclaration}}
                Set Shop.F = New F
                Shop.Caption = "its own caption"
                Shop.F.Caption = "other instance"
                Set Shop.F.Obj = App
                Debug.Print Shop.Caption
                Debug.Print Shop.F.Caption
                Debug.Print CStr(Shop.F.Obj Is App)
                Debug.Print F.Caption
                Unload Shop.F
                Unload F
            End Sub
            Sub Main()
                {{call}}
            End Sub
            """, classCode: "Public Caption As String\nPublic F As F");
        printed.Should().Equal("its own caption", "other instance", "True", "one");
    }

    // #9356 preserves the bare statement's evaluation order. The form lifecycle oracle (#822) separates making
    // the instance from loading it when the program reaches a built-in member such as Caption.
    [AvaloniaTheory]
    [InlineData("F")]
    [InlineData("Shop.F")]
    public async Task Caption_assignment_evaluates_the_right_side_then_loads_once(string receiver)
    {
        var printed = await Run($$"""
            Private Function NextCaption(ByVal caption As String) As String
                Debug.Print "right side: " & caption
                NextCaption = caption
            End Function
            Sub Main()
                {{receiver}}.Caption = NextCaption("two")
                Debug.Print "after write: " & Shop.F.Caption & "/" & F.Caption
                {{receiver}}.Caption = NextCaption("three")
                Debug.Print "after write: " & Shop.F.Caption & "/" & F.Caption
                Unload F
            End Sub
            """, """
            Private Sub Form_Initialize()
                Debug.Print "initialize"
            End Sub
            Private Sub Form_Load()
                Debug.Print "load: " & Caption
            End Sub
            """);
        printed.Should().Equal("right side: two", "initialize", "load: one", "after write: two/two",
            "right side: three", "after write: three/three");
    }

    // Reaching a Public field initializes the instance without loading the window (form lifecycle oracle, #822).
    [AvaloniaTheory]
    [InlineData("F")]
    [InlineData("Shop.F")]
    public async Task Object_field_assignment_evaluates_the_right_side_then_initializes_without_loading(string receiver)
    {
        var printed = await Run($$"""
            Private Function RightSide() As Object
                Debug.Print "right side"
                Set RightSide = App
            End Function
            Sub Main()
                Set {{receiver}}.Obj = RightSide()
                Debug.Print CStr(Shop.F.Obj Is App)
                Debug.Print CStr(F.Obj Is App)
            End Sub
            """, """
            Private Sub Form_Initialize()
                Debug.Print "initialize"
            End Sub
            Private Sub Form_Load()
                Debug.Print "load"
            End Sub
            """);
        printed.Should().Equal("right side", "initialize", "True", "True");
    }

    // The predeclared instance is measured in #2555. #9356 extends the already working qualified read to writes.
    [AvaloniaTheory]
    [InlineData("Shop.Holder.Score = 5", "CStr(Shop.Holder.Score)", "CStr(Holder.Score)", "0", "5")]
    [InlineData("Set Shop.Holder.Ref = App", "CStr(Shop.Holder.Ref Is App)", "CStr(Holder.Ref Is App)", "False", "True")]
    public async Task Project_qualified_predeclared_class_keeps_its_instance(string statement, string qualified, string bare,
        string initial, string expected)
    {
        var printed = await Run($$"""
            Sub Main()
                Debug.Print {{qualified}}
                {{statement}}
                Debug.Print {{qualified}}
                Debug.Print {{bare}}
            End Sub
            """, classCode: "Attribute VB_PredeclaredId = True\nPublic Score As Long\nPublic Ref As Object");
        printed.Should().Equal(initial, expected, expected);
    }

    // A placed UserControl's public property is writable (#6555). #9356 extends the already working qualified read.
    [AvaloniaFact]
    public async Task Project_qualified_form_reaches_a_placed_user_controls_public_property()
    {
        var printed = await Run("""
            Sub Main()
                Debug.Print CStr(Shop.F.Dial1.Shade)
                Shop.F.Dial1.Shade = 5
                Debug.Print CStr(Shop.F.Dial1.Shade)
                Debug.Print CStr(F.Dial1.Shade)
                Unload F
            End Sub
            """, placeControl: true);
        printed.Should().Equal("0", "5", "5");
    }

    private static async Task<List<string>> Run(string code, string formCode = "", string? classCode = null, bool placeControl = false)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "Shop");
        var deserializer = new FormDeserializer();
        var sink = new UserControlKeyTests.Sink();
        var components = new Dictionary<string, ComponentBaseClass>();
        if (placeControl)
        {
            var control = new ModuleDefinition(project, "Dial", ModuleKind.UserControl);
            control.UpdateFormPart(deserializer.Deserialize(project, """
                VERSION 5.00
                Begin VB.UserControl Dial
                   ClientWidth = 1200
                   ClientHeight = 600
                End
                Attribute VB_Name = "Dial"
                """.ReplaceLineEndings("\r\n"), sink)!);
            control.UpdateCode("""
                Private currentShade As Long
                Public Property Get Shade() As Long
                    Shade = currentShade
                End Property
                Public Property Let Shade(ByVal value As Long)
                    currentShade = value
                End Property
                """);
            project.AddModule(control);
            components.Add("Shop.Dial", UserControlComponentClass.ForModule("Shop.Dial", control.FormPart!, components));
        }
        var placed = placeControl ? UserControlKeyTests.Block("Shop.Dial", "Dial1", 0) : "";
        var form = deserializer.Deserialize(project, (Form + "\n" + placed + """
            End
            Attribute VB_Name = "F"
            Public Tag2 As Long
            Public Obj As Object

            """ + formCode).ReplaceLineEndings("\r\n"), sink, extraComponents: components)!;
        project.AddForm(form);
        if (classCode is not null)
        {
            var cls = new ModuleDefinition(project, "Holder", ModuleKind.ClassModule);
            cls.UpdateCode(classCode);
            project.AddModule(cls);
        }
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode(code);
        project.AddModule(module);
        var library = new UserControlKeyTests.Library();
        var program = new VBProgram(project, new VBWindowContext(library), null, VBLoader.OpenWindow);
        await VBLoader.RunSubMain(program, TestContext.Current.CancellationToken);
        return library.Printed.ConvertAll(value => (string)value.Value!);
    }
}
