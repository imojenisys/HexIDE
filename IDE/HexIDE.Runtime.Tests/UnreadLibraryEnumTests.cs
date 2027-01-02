using System.IO;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// #9175 measures the ADO variable, record field and omitted parameter. The other declarations
// use the project's Enum rules (docs/vb6-fidelity-oracle/enums.md and redim-with-an-enum-type.md).
public class UnreadLibraryEnumTests : BaseVBTestFixture
{
    public static IEnumerable<object[]> Declarations()
    {
        foreach (var type in new[] { "ADODB.CursorTypeEnum", "CursorTypeEnum" })
        {
            yield return [type, "Module", "Dim e As {type}\nCheck e"];
            yield return [type, "Local", "Sub Main()\nDim e As {type}\nCheck e\nEnd Sub\nMain"];
            yield return [type, "Static", "Sub Main()\nStatic e As {type}\nCheck e\nEnd Sub\nMain"];
            yield return [type, "Array", "Dim e(1) As {type}\nCheck e(1)"];
            yield return [type, "Dynamic array", "Sub Main()\nDim e() As {type}\nReDim e(1)\nCheck e(1)\nEnd Sub\nMain"];
            yield return [type, "ReDim As", "Sub Main()\nReDim e(1) As {type}\nCheck e(1)\nEnd Sub\nMain"];
            yield return [type, "ReDim Preserve", "Sub Main()\nDim e() As {type}\nReDim e(1) As {type}\ne(1) = 3\nReDim Preserve e(2)\nDebug.Print e(1)\nCheck e(2)\nEnd Sub\nMain"];
            yield return [type, "Field", "Private Type T\nc As {type}\nEnd Type\nDim r As T\nCheck r.c\nr.c = 3\nDebug.Print r.c"];
            yield return [type, "Array field", "Private Type T\nc(1) As {type}\nEnd Type\nDim r As T\nCheck r.c(1)"];
            yield return [type, "Dynamic array field", "Private Type T\nc() As {type}\nEnd Type\nDim r As T\nReDim r.c(1)\nCheck r.c(1)"];
            yield return [type, "Function", "Function F() As {type}\nEnd Function\nCheck F()"];
            yield return [type, "Optional parameter", "Sub Take(Optional e As {type})\nCheck e\nEnd Sub\nTake"];
        }
    }

    [Theory]
    [MemberData(nameof(Declarations))]
    public async Task Declaration_starts_as_a_Long(string type, string location, string code)
    {
        await Project(code.Replace("{type}", type) + """

            Sub Check(ByVal value)
                Debug.Print value, TypeName(value)
            End Sub
            """).Execute();

        List<Vb6Value> expected = [new Vb6Value(0L), "Long"];
        if (location == "Field")
            expected.Add(new Vb6Value(3L));
        if (location == "ReDim Preserve")
            expected.Insert(0, new Vb6Value(3L));
        AssertDebugLog(expected);
    }

    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("CursorTypeEnum")]
    public async Task Public_class_field_is_a_Long(string type)
    {
        await Project("""
            Dim o As New Holder
            Debug.Print o.Mode, TypeName(o.Mode)
            o.Mode = 2.6
            Debug.Print o.Mode
            """, [("Holder", $"Public Mode As {type}\n")]).Execute();

        AssertDebugLog([new Vb6Value(0L), "Long", new Vb6Value(3L)]);
    }

    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("CursorTypeEnum")]
    public async Task Property_result_uses_Long_coercion(string type)
    {
        await Project("""
            Dim o As New Holder
            Debug.Print o.Result, TypeName(o.Result)
            """, [("Holder", $"""
                Public Property Get Result() As {type}
                    Result = 3.5
                End Property
                """)]).Execute();

        AssertDebugLog([new Vb6Value(4L), "Long"]);
    }

    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("CursorTypeEnum")]
    public async Task Public_form_field_is_a_Long(string type)
    {
        var vb = new BasicInterpreter(new MockStdLib(debug), context, rootEnv, $"""
            Public Mode As {type}
            Public Sub Report()
                Debug.Print Me.Mode, TypeName(Me.Mode)
            End Sub
            """, primaryName: "Form1", primaryKind: InterpreterModuleKind.Form) { ReferencesOtherLibraries = true };
        var form = vb.NewFormInstance(vb.PrimaryModule);
        await vb.RunFormDeclarations(form);
        await vb.RunProcedure(form.ClassDef, form.ClassDef.PrePass.Procedures["Report"], [],
            form.InstanceEnv, Vb6Value.NewObject(form));

        AssertDebugLog([new Vb6Value(0L), "Long"]);
    }

    [Theory]
    [InlineData("ADODB.CursorTypeEnum", "ByRef", "n", 4L)]
    [InlineData("CursorTypeEnum", "ByRef", "n", 4L)]
    [InlineData("ADODB.CursorTypeEnum", "ByVal", "2.6", 3L)]
    [InlineData("CursorTypeEnum", "ByVal", "2.6", 3L)]
    public async Task Parameter_uses_Long_coercion_and_ByRef_shares_a_Long(string type, string passing, string argument, long afterCall)
    {
        await Project($"""
            Dim n As Long
            n = 3
            Take {argument}
            Debug.Print n
            Sub Take({passing} e As {type})
                Debug.Print e, TypeName(e)
                e = 3.5
                Debug.Print e
            End Sub
            """).Execute();

        AssertDebugLog([new Vb6Value(3L), "Long", new Vb6Value(4L), new Vb6Value(afterCall)]);
    }

    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("CursorTypeEnum")]
    public async Task Event_handler_parameter_is_a_Long(string type)
    {
        await Project("""
            Dim listener As New Listener
            listener.Start
            """,
            [
                ("Source", $"""
                    Public Event Changed(ByVal e As {type})
                    Public Sub Fire()
                        RaiseEvent Changed(2.6)
                    End Sub
                    """),
                ("Listener", $"""
                    Private WithEvents sender As Source
                    Public Sub Start()
                        Set sender = New Source
                        sender.Fire
                    End Sub
                    Private Sub sender_Changed(ByVal e As {type})
                        Debug.Print e, TypeName(e)
                    End Sub
                    """),
            ]).Execute();

        AssertDebugLog([new Vb6Value(3L), "Long"]);
    }

    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("CursorTypeEnum")]
    [InlineData("Unread.ListArrangeConstants")]
    [InlineData("listarrangeconstants")]
    public async Task Stores_round_and_failed_stores_leave_the_value_intact(string type)
    {
        await Project($"""
            Dim e As {type}
            e = 2.5
            Debug.Print e
            On Error Resume Next
            e = 3000000000#
            Debug.Print Err.Number, e
            Err.Clear
            e = "abc"
            Debug.Print Err.Number, e
            """).Execute();

        AssertDebugLog([new Vb6Value(2L), new Vb6Value(6L), new Vb6Value(2L), new Vb6Value(13L), new Vb6Value(2L)]);
    }

    // The record width and file representation follow the Enum/Long rule in
    // docs/vb6-fidelity-oracle/what-len-counts-in-a-user-defined-type.md and random-and-binary-files-get-put-and-len.md.
    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("CursorTypeEnum")]
    public async Task Record_Len_and_Put_Get_use_Long_storage(string type)
    {
        var dir = Directory.CreateTempSubdirectory("hexide-enum-record-");
        var path = Path.Combine(dir.FullName, "record.dat");
        var vb = Project($"""
            Private Type T
                Scalar As {type}
                Items(1 To 1) As {type}
            End Type
            Dim r As T, result As T
            r.Scalar = 3
            r.Items(1) = 4
            Debug.Print Len(r)
            Open "{path}" For Binary As #1
            Put #1, 1, r
            Get #1, 1, result
            Close #1
            Debug.Print result.Scalar, result.Items(1)
            """);
        try
        {
            await vb.Execute();
            File.ReadAllBytes(path).Should().Equal(Convert.FromHexString("0300000004000000"));
            AssertDebugLog([new Vb6Value(8), new Vb6Value(3L), new Vb6Value(4L)]);
        }
        finally
        {
            vb.BuiltIns.Files.CloseAll();
            dir.Delete(true);
        }
    }

    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("CursorTypeEnum")]
    public async Task Set_and_Is_Nothing_match_a_project_Enum(string type)
    {
        await Project($"""
            Private Enum LocalEnum
                First = 1
            End Enum
            Dim e As {type}, local As LocalEnum
            On Error Resume Next
            Set local = Nothing
            savedError = Err.Number
            Err.Clear
            Set e = Nothing
            Debug.Print Err.Number = savedError, (e Is Nothing) = (local Is Nothing)
            """).Execute();

        AssertDebugLog([true, true]);
    }

    [Fact]
    public async Task A_project_class_with_the_suffix_still_has_an_object_slot()
    {
        await Project("""
            Dim e As OrderEnum
            Debug.Print e Is Nothing
            Set e = New OrderEnum
            Debug.Print TypeName(e)
            """, [("OrderEnum", "Public Id As Long\n")]).Execute();

        AssertDebugLog([true, "OrderEnum"]);
    }

    [Fact]
    public async Task An_ADO_connection_field_starts_at_Nothing_and_New_keeps_its_refusal()
    {
        var run = () => Project("""
            Private Type T
                Connection As ADODB.Connection
            End Type
            Dim r As T
            Debug.Print r.Connection Is Nothing
            Set r.Connection = New ADODB.Connection
            """).Execute();

        (await run.Should().ThrowAsync<NotImplementedException>()).WithMessage("*#7120*");
        AssertDebugLog([true]);
    }

    [Fact]
    public async Task The_bare_suffix_requires_an_unread_library_reference()
    {
        var vb = Project("Dim e As CursorTypeEnum\n");
        vb.ReferencesOtherLibraries = false;

        var run = () => vb.Execute();
        (await run.Should().ThrowAsync<VBCompileErrorException>())
            .WithMessage("*User-defined type not defined: CursorTypeEnum*");
    }

    [Theory]
    [InlineData("LocalEnum", "LocalEnum")]
    [InlineData("AlignConstants", "VBRUN.AlignConstants")]
    [InlineData("ScrollingConstants", "MSComctlLib.ScrollingConstants")]
    public async Task Known_enum_types_keep_their_identity(string bareType, string qualifiedType)
    {
        var vb = Project($"""
            Private Enum LocalEnum
                First = 1
            End Enum
            Sub Main()
                Dim e() As {bareType}
                ReDim e(1) As {qualifiedType}
                Debug.Print TypeName(e)
            End Sub
            Main
            """);
        vb.BuiltIns.ControlLibraries = [ControlLibraries.MSComctlLib];
        await vb.Execute();

        AssertDebugLog(["Long()"]);
    }

    [Fact]
    public async Task An_unread_enum_member_keeps_its_unknown_name_error()
    {
        var run = () => Project("Option Explicit\nDebug.Print adOpenStatic\n").Execute();

        (await run.Should().ThrowAsync<VBVariableNotDefinedException>()).WithMessage("*Variable not defined (adOpenStatic)*");
    }

    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("CursorTypeEnum")]
    public async Task Const_As_an_Enum_keeps_its_refusal_pending_a_measurement(string type)
    {
        var run = () => Project($"Const C As {type} = 3\n").Execute();

        (await run.Should().ThrowAsync<NotImplementedException>()).WithMessage($"*Const C As {type} is not supported.*");
    }

    private BasicInterpreter Project(string code, (string Name, string Code)[]? classes = null) =>
        new(new MockStdLib(debug), context, rootEnv, code + "\n", classModules: classes) { ReferencesOtherLibraries = true };
}
