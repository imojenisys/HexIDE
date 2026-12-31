using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

public class UdtObjectFieldTests : BaseVBTestFixture
{
    // Library fields: VB6 SP6 native and p-code, 2026-12-31, https://github.com/hexide-io/HexIDE/issues/3924.
    [Theory]
    [InlineData("ADODB.Connection")]
    [InlineData("ADODB.Recordset")]
    // The same rule for other libraries' classes, not measured one by one.
    [InlineData("Excel.Application")]
    [InlineData("DAO.Database")]
    [InlineData("MSXML2.DOMDocument")]
    public async Task An_unread_library_field_starts_as_Nothing(string type)
    {
        await Run($"Private Type T\nObj As {type}\nEnd Type\nDim u As T\nDebug.Print u.Obj Is Nothing\n");
        AssertDebugLog([true]);
    }

    // An Enum of such a library is told by its name, as for an Optional parameter (#8198).
    [Theory]
    [InlineData("ADODB.CursorTypeEnum")]
    [InlineData("Lib.ArrangeConstants")]
    public async Task A_field_As_an_unread_librarys_Enum_is_a_Long(string type)
    {
        await Run($"Private Type T\nn As Long\ne As {type}\nEnd Type\nDim u As T, w As T\nDebug.Print u.e\nu.e = 3\nw = u\nDebug.Print w.e + 1\n");
        AssertDebugLog([new Vb6Value(0L), new Vb6Value(4L)]);
    }

    // With no hint in its name it stops where it's used, and says no wrong number.
    [Fact]
    public async Task A_field_that_may_be_an_unread_Enum_gives_no_wrong_number()
    {
        await Run("Private Type T\nd As Excel.XlDirection\nEnd Type\nDim u As T, n\nOn Error Resume Next\nn = u.d\nDebug.Print Err.Number\nErr.Clear\nu.d = 3\nDebug.Print Err.Number\n");
        AssertDebugLog([new Vb6Value(91L), new Vb6Value(91L)]);
    }

    [Fact]
    public async Task An_unread_library_field_and_variable_refuse_creation_in_the_same_words()
    {
        const string declarations = "Private Type T\nf As ADODB.Recordset\nEnd Type\nDim u As T\n";
        var variable = () => Run("Dim rs As ADODB.Recordset\nSet rs = New ADODB.Recordset\n");
        var field = () => Run(declarations + "Set u.f = New ADODB.Recordset\n");

        // The measured slot is available; constructing its object is still HexIDE's unread-library refusal (#7120).
        var refusal = await variable.Should().ThrowAsync<NotImplementedException>().WithMessage("*#7120*");
        (await field.Should().ThrowAsync<NotImplementedException>()).Which.Message.Should().Be(refusal.Which.Message);
    }

    [Fact]
    public async Task An_unread_library_field_has_the_Nothing_paths_of_an_object_slot()
    {
        // #3924, 2026-12-31: fresh member reads, With, Empty, copying and clearing. No ADODB object is made here.
        await Run("""
            Private Type T
                f As ADODB.Recordset
                a(1 To 2) As ADODB.Recordset
                d() As ADODB.Recordset
            End Type
            Dim t1 As T, t2 As T, items(1) As T, emptyValue As Variant
            On Error Resume Next
            Debug.Print t1.f.BOF
            Debug.Print Err.Number
            Err.Clear
            With t1.f
                Debug.Print .BOF
                Debug.Print Err.Number
            End With
            Err.Clear
            With t1
                Set .f = Nothing
            End With
            Debug.Print Err.Number
            Set t1.f = emptyValue
            Debug.Print Err.Number, t1.f Is Nothing
            Err.Clear
            Set t1.f = New Collection
            Debug.Print Err.Number, t1.f Is Nothing
            Err.Clear
            Set t1.a(1) = New Collection
            Debug.Print Err.Number, t1.a(1) Is Nothing
            On Error GoTo 0
            ReDim t1.d(1)
            ReDim Preserve t1.d(3)
            t2 = t1
            Erase t1.a
            Debug.Print t1.a(1) Is Nothing, t2.d(3) Is Nothing, items(1).f Is Nothing
            t2 = CopyRecord(t1)
            Debug.Print t2.f Is Nothing

            Private Function CopyRecord(source As T) As T
                CopyRecord = source
            End Function

            """);
        AssertDebugLog([new Vb6Value(91L), new Vb6Value(91L), new Vb6Value(0L), new Vb6Value(424L), true,
            new Vb6Value(13L), true, new Vb6Value(13L), true, true, true, true, true]);
    }

    [Fact]
    public async Task A_fresh_Recordset_field_rejects_Let_with_a_compile_error()
    {
        // #3924, 2026-12-31, Let without Set. The measurement gives the error category.
        var run = () => Run("Private Type T\nf As ADODB.Recordset\nEnd Type\nDim u As T, x As Object\nu.f = x\n");
        await run.Should().ThrowAsync<VBCompileErrorException>();
    }

    [Theory]
    [InlineData("Put", false)]
    [InlineData("Get", false)]
    [InlineData("Get", true)]
    public async Task Binary_file_statements_refuse_a_library_object_field(string statement, bool array)
    {
        // #3924: the same file-record restriction as for a project class, even when the field is Nothing.
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var declaration = array ? "f()" : "f";
        var allocate = array ? "ReDim u.f(1 To 2)\n" : "";
        var vb = new BasicInterpreter(new MockStdLib(debug), context, rootEnv,
            $"Private Type T\n{declaration} As ADODB.Recordset\nEnd Type\nDim u As T\n{allocate}Open \"{path}\" For Binary As #1\n{statement} #1, 1, u\n");
        try
        {
            var run = () => vb.Execute();
            (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().EndWith(VbRecordFormat.ObjectRefused);
            if (array)
            {
                context.TryInspectVariable(rootEnv, "u", out var record).Should().BeTrue();
                record.Value.Should().BeOfType<VbUdt>().Which.TryInspect("f", out var field).Should().BeTrue();
                var held = field.Value.Should().BeOfType<VBArray>().Which;
                held.IsDefined.Should().BeTrue();
                held.LowerBound(1).Should().Be(1);
                held.UpperBound(1).Should().Be(2);
            }
        }
        finally
        {
            vb.BuiltIns.Files.CloseAll();
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("Debug.Print LenB(u)", typeof(NotImplementedException))]
    [InlineData("LSet v = u", typeof(VBRunTimeException))]
    public async Task Library_fields_follow_project_class_fields_for_record_layout(string statement, Type error)
    {
        // #3924 asks these layout paths to keep HexIDE's project-class-field behavior.
        const string target = "Private Type Target\nn As Long\nEnd Type\nDim u As T, v As Target\n";
        var project = () => RunClasses($"Private Type T\nf As Leaf\nEnd Type\n{target}{statement}\n", ("Leaf", "Public Value As Long\n"));
        var library = () => Run($"Private Type T\nf As ADODB.Recordset\nEnd Type\n{target}{statement}\n");
        var refusal = (await project.Should().ThrowAsync<Exception>()).Which;
        refusal.Should().BeOfType(error);
        var libraryRefusal = (await library.Should().ThrowAsync<Exception>()).Which;
        libraryRefusal.Should().BeOfType(error);
        libraryRefusal.Message.Should().Be(refusal.Message);
    }

    [Fact]
    public async Task A_project_class_field_releases_its_objects_beside_a_library_field()
    {
        // #3924's lifetime guard, with the existing project-class release paths from #4596.
        await RunClasses("""
            Private Type T
                f As ADODB.Recordset
                o As Leaf
            End Type
            Exercise
            Debug.Print "after scope"

            Private Sub Exercise()
                Dim local As T, records(1) As T
                Set local.o = New Leaf
                local.o.Name = "replaced"
                Set local.o = New Leaf
                local.o.Name = "scope"
                Set records(0).o = New Leaf
                records(0).o.Name = "erased"
                Erase records
                Debug.Print "before scope exit"
            End Sub

            """, ("Leaf", "Public Name As String\nPrivate Sub Class_Terminate()\nDebug.Print Name\nEnd Sub\n"));
        AssertDebugLog(["replaced", "erased", "before scope exit", "scope", "after scope"]);
    }

    [Theory]
    [InlineData("StdFont")]
    [InlineData("TextBox")]
    public async Task Project_class_fields_keep_the_variables_existing_name_precedence(string name)
    {
        // HexIDE storage regression guard, not a claim about unmeasured VB6 name shadowing.
        await RunClasses($"Private Type T\nObj As {name}\nEnd Type\nDim u As T\nDim original As {name}\nSet original = New {name}\nSet u.Obj = original\n",
            (name, "Public Value As Long\n"));
        context.TryInspectVariable(rootEnv, "original", out var original).Should().BeTrue();
        original.Value.Should().BeOfType<VbObject>();
        context.TryInspectVariable(rootEnv, "u", out var stored).Should().BeTrue();
        stored.Value.Should().BeOfType<VbUdt>().Which.TryGet("Obj", out var field).Should().BeTrue();
        field.Value.Should().BeSameAs(original.Value);
    }

    // vb6.exe SP6 native/p-code, #3924, 2026-11-20, A.
    [Fact]
    public async Task Put_refuses_a_Type_containing_a_font_reference()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.IO.Path.GetRandomFileName());
        try
        {
            var vb = new BasicInterpreter(new MockStdLib(debug), context, rootEnv,
                $"Private Type T\nf As StdFont\nEnd Type\nDim u As T\nOpen \"{path}\" For Binary As #1\nPut #1, 1, u\n");
            try
            {
                var run = () => vb.Execute();
                (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().EndWith(VbRecordFormat.ObjectRefused);
            }
            finally { vb.BuiltIns.Files.CloseAll(); }
        }
        finally { System.IO.File.Delete(path); }
    }

    [Fact]
    public async Task Undeclared_field_type_still_raises_a_compile_error()
    {
        var run = () => Run("Private Type T\nf As Foo\nEnd Type\nDim u As T\n");
        (await run.Should().ThrowAsync<VBCompileErrorException>()).WithMessage("*User-defined type not defined");
    }

    [Theory]
    [InlineData(7, "u")]
    [InlineData(8, "Module1.u")]
    public async Task A_project_class_field_takes_Set_through_a_nested_Type(int n, string target)
    {
        // vb6.exe SP6, native and p-code: chained-writes-qualified-set-and-udt-returning-members.md, B3/B4 (#3924).
        await RunClasses($"""
            Private Type InnerO
                Obj As Leaf
            End Type
            Private Type OuterO
                In1 As InnerO
            End Type
            Dim u As OuterO
            Private Function NewLeaf(ByVal n As Long) As Leaf
                Dim o As Leaf
                Set o = New Leaf
                o.Value = n
                Set NewLeaf = o
            End Function
            Set {target}.In1.Obj = NewLeaf({n})
            Debug.Print u.In1.Obj.Value

            """, ("Leaf", "Public Value As Long\n"));
        AssertDebugLog([new Vb6Value((long)n)]);
    }

    // vb6.exe SP6, native and p-code: #3924 round 2, E1–E7;
    // https://github.com/hexide-io/HexIDE/pull/3955, a-type-field-that-holds-an-object.md.
    [Fact]
    public async Task An_Object_field_takes_Set_and_reads_members()
    {
        await RunClasses("""
            Private Type InnerO
                Obj As Object
            End Type
            Dim u As InnerO
            Dim o As Leaf
            Set o = New Leaf
            o.Value = 7
            Set u.Obj = o
            Debug.Print u.Obj.Value

            """, ("Leaf", "Public Value As Long\n"));
        AssertDebugLog([new Vb6Value(7L)]);
    }

    [Fact]
    public async Task Fresh_object_fields_are_Nothing()
    {
        await RunClasses("""
            Private Type InnerO
                Obj As Object
            End Type
            Private Type T3
                L As Leaf
            End Type
            Private Type T2
                C As Collection
            End Type
            Dim x As InnerO
            Dim y As T3
            Dim z As T2
            Debug.Print x.Obj Is Nothing
            Debug.Print y.L Is Nothing
            Debug.Print z.C Is Nothing

            """, ("Leaf", "Public Value As Long\n"));
        AssertDebugLog([new Vb6Value(true), new Vb6Value(true), new Vb6Value(true)]);
    }

    [Fact]
    public async Task A_Collection_field_takes_a_Collection()
    {
        await Run("""
            Private Type T2
                C As Collection
            End Type
            Dim y As T2
            Set y.C = New Collection
            y.C.Add 5
            Debug.Print y.C.Count
            Debug.Print TypeName(y.C)

            """);
        AssertDebugLog([new Vb6Value(1L), new Vb6Value("Collection")]);
    }

    [Fact]
    public async Task A_copied_Type_shares_its_object_but_owns_its_slot()
    {
        await RunClasses("""
            Private Type T3
                L As Leaf
            End Type
            Dim a As T3
            Dim b As T3
            Set a.L = New Leaf
            a.L.Value = 1
            b = a
            a.L.Value = 2
            Debug.Print b.L.Value
            Set a.L = New Leaf
            a.L.Value = 3
            Debug.Print b.L.Value
            Debug.Print a.L.Value
            Debug.Print a.L Is b.L

            """, ("Leaf", "Public Value As Long\n"));
        AssertDebugLog([new Vb6Value(2L), new Vb6Value(2L), new Vb6Value(3L), new Vb6Value(false)]);
    }

    [Fact]
    public async Task An_unrelated_class_is_13_and_keeps_the_field_Nothing()
    {
        await RunClasses("""
            Private Type T3
                L As Leaf
            End Type
            Dim t As T3
            Dim o As Object
            Set o = New Other
            On Error Resume Next
            Set t.L = o
            Debug.Print Err.Number
            Debug.Print t.L Is Nothing

            """, ("Leaf", "Public Value As Long\n"), ("Other", "Public Value As Long\n"));
        AssertDebugLog([new Vb6Value(13L), new Vb6Value(true)]);
    }

    [Fact]
    public async Task A_member_write_through_a_Nothing_field_is_91()
    {
        await RunClasses("""
            Private Type T3
                L As Leaf
            End Type
            Dim t As T3
            On Error Resume Next
            t.L.Value = 4
            Debug.Print Err.Number

            """, ("Leaf", "Public Value As Long\n"));
        AssertDebugLog([new Vb6Value(91L)]);
    }

    [Fact]
    public async Task Let_into_a_Nothing_object_field_is_91_and_keeps_it_Nothing()
    {
        await RunClasses("""
            Private Type InnerO
                Obj As Object
            End Type
            Dim x As InnerO
            On Error Resume Next
            x.Obj = NewLeaf(9)
            Debug.Print Err.Number
            Debug.Print x.Obj Is Nothing
            Private Function NewLeaf(ByVal n As Long) As Leaf
                Dim o As Leaf
                Set o = New Leaf
                o.Value = n
                Set NewLeaf = o
            End Function

            """, ("Leaf", "Public Value As Long\n"));
        AssertDebugLog([new Vb6Value(91L), new Vb6Value(true)]);
    }

}
