using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Interpreter.ConditionalCompilation;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Runtime.Tests;

// VB6 SP6 native and p-code measurements (#4924): docs/vb6-fidelity-oracle/what-len-counts-in-a-user-defined-type.md.
// Each row checks both the size and its Variant subtype.
public class UdtLenTests : BaseVBTestFixture
{
    [Theory]
    [InlineData("b As Byte", "", 1)]
    [InlineData("i As Integer", "", 2)]
    [InlineData("b As Boolean", "", 2)]
    [InlineData("l As Long", "", 4)]
    [InlineData("s As Single", "", 4)]
    [InlineData("d As Double", "", 8)]
    [InlineData("c As Currency", "", 8)]
    [InlineData("d As Date", "", 8)]
    [InlineData("s As String", "", 4)]
    [InlineData("s As String", "u.s = \"hello\"", 4)]
    [InlineData("v As Variant", "", 16)]
    [InlineData("v As Variant", "u.v = 5", 16)]
    [InlineData("v As Variant", "u.v = \"hello\"", 16)]
    [InlineData("v As Variant", "u.v = Array(1, 2)", 16)]
    [InlineData("o As Object", "", 4)]
    [InlineData("c As Collection", "", 4)]
    [InlineData("x() As Long", "", 4)]
    [InlineData("x() As Long", "ReDim u.x(2)", 4)]
    [InlineData("x() As String", "", 4)]
    [InlineData("x() As String", "ReDim u.x(2)", 4)]
    [InlineData("x() As Byte", "", 4)]
    [InlineData("x() As Byte", "ReDim u.x(9)", 4)]
    [InlineData("x() As Double", "", 4)]
    [InlineData("x() As Double", "ReDim u.x(2)", 4)]
    [InlineData("x() As Variant", "", 4)]
    [InlineData("x() As Variant", "ReDim u.x(2)", 4)]
    [InlineData("x() As InLB", "", 4)]
    [InlineData("x(2) As Integer", "", 6)]
    [InlineData("x(2) As String", "", 12)]
    [InlineData("x(1) As Variant", "", 32)]
    [InlineData("x(1, 2) As Byte", "", 6)]
    [InlineData("x(1) As Boolean", "", 4)]
    [InlineData("x(1) As Object", "", 8)]
    [InlineData("x(1) As Collection", "", 8)]
    [InlineData("x As E", "", 4)]
    [InlineData("x(2) As E", "", 12)]
    [InlineData("x(1 To 2) As String * 3", "", 6)]
    [InlineData("n As InLB", "", 5)]
    [InlineData("x(1) As InLB", "", 10)]
    [InlineData("a As Byte\nb As Long\nc As Byte", "", 6)]
    [InlineData("a As Double\nb As Byte", "", 9)]
    [InlineData("i As Integer\ns As String", "u.s = \"hello\"", 6)]
    [InlineData("i As Integer\nf As String * 3\ns As String", "", 9)]
    [InlineData("f As String * 3\nv As Variant", "", 19)]
    [InlineData("f As String * 3\nx() As Long", "", 7)]
    [InlineData("n As InFixed\ns As String", "", 7)]
    [InlineData("i As Integer\ns As String * 4", "", 6)]
    [InlineData("b(32766) As Byte", "", 32767)]
    [InlineData("b(32767) As Byte", "", 32768)]
    [InlineData("b(39999) As Byte", "", 40000)]
    [InlineData("s As String * 20000", "", 20000)]
    [InlineData("a As InLarge\nb As InLarge", "", 33600)]
    public async Task Type_length_sums_fields_without_padding(string fields, string assign, int expected)
    {
        await Run($"Enum E\nEA\nEB\nEnd Enum\nType InLB\nl As Long\nb As Byte\nEnd Type\nType InFixed\ns As String * 3\nEnd Type\nType InLarge\nv(1049) As Variant\nEnd Type\nType T\n{fields}\nEnd Type\nDim u As T\n{assign}\nDebug.Print Len(u)\nDebug.Print TypeName(Len(u))");
        AssertDebugLog([expected <= short.MaxValue ? new Vb6Value(expected) : new Vb6Value((long)expected),
            new Vb6Value(expected <= short.MaxValue ? "Integer" : "Long")]);
    }

    [Theory]
    [InlineData("c As Class1\ni As Integer", 6)]
    [InlineData("c As New Class1\ni As Integer", 6)]
    [InlineData("c(1) As Class1", 8)]
    [InlineData("c() As Class1", 4)]
    public async Task Project_class_reference_counts_four_bytes(string fields, int expected)
    {
        await RunClasses($"Type T\n{fields}\nEnd Type\nDim u As T\nDebug.Print Len(u)\nDebug.Print TypeName(Len(u))", ("Class1", "Public A As Long"));
        AssertDebugLog([new Vb6Value(expected), new Vb6Value("Integer")]);
    }

    [Fact]
    public async Task Private_type_in_class_counts_each_field()
    {
        await RunClasses("Dim c As New Class1\nc.Measure", ("Class1",
            "Private Type T\ni As Integer\nv As Variant\ns As String * 3\nEnd Type\nPrivate u As T\nPublic Sub Measure()\nDebug.Print Len(u)\nDebug.Print TypeName(Len(u))\nEnd Sub"));
        AssertDebugLog([new Vb6Value(21), new Vb6Value("Integer")]);
    }

    [Fact]
    public async Task Type_array_element_counts_its_fields()
    {
        await Run("Type T\nl As Long\nEnd Type\nDim arr(2) As T\nDebug.Print Len(arr(1))\nDebug.Print TypeName(Len(arr(1)))");
        AssertDebugLog([new Vb6Value(4), new Vb6Value("Integer")]);
    }

    [Fact]
    public async Task Declared_scalar_gives_an_Integer()
    {
        // As a Type does. The text of a String or a Variant is counted as a Long (measured, #8138).
        await Run("Dim i As Integer\nDebug.Print Len(i)\nDebug.Print TypeName(Len(i))");
        AssertDebugLog([new Vb6Value(2), new Vb6Value("Integer")]);
    }

    // SP6 measurements in docs/vb6-fidelity-oracle/the-byte-string-functions.md (#1510).
    [Theory]
    [InlineData("a As Integer", "b As Long", 8)]
    [InlineData("a As Byte", "b As Double", 12)]
    public async Task LenB_counts_padding_between_fixed_width_fields(string first, string second, int bytes)
    {
        await Run($"Type T\n{first}\n{second}\nEnd Type\nDim u As T\nDebug.Print LenB(u) = {bytes}");
        AssertDebugLog([true]);
    }

    [Theory]
    [InlineData("Len", "n")]
    [InlineData("LenB", "n")]
    [InlineData("LenB", "n(1)")]
    [InlineData("LenB", "n()")]
    public async Task Unmeasured_layouts_still_refuse(string function, string declaration)
    {
        Compilation = CompilationConstants.ForProject(
            new ProjectDefinition(VBProjectType.EXE, "Test") { VbaBitness = VbaBitness.Bit64 });
        var run = () => Run($"Type T\n{declaration} As LongLong\nEnd Type\nDim u As T\nDebug.Print {function}(u)");
        await run.Should().ThrowAsync<NotImplementedException>().WithMessage("The layout of a Type containing LongLong is unmeasured (#1548)");
    }

    // VB6 SP6 native and p-code, #8965 and docs/vb6-fidelity-oracle/len-and-lenb-of-numbers-and-of-a-type.md.
    [Theory]
    [InlineData("n As Long", "", 4, 4)]
    [InlineData("n As Byte", "", 1, 1)]
    [InlineData("n As Integer", "", 2, 2)]
    [InlineData("n As Boolean", "", 2, 2)]
    [InlineData("n As Single", "", 4, 4)]
    [InlineData("n As Double", "", 8, 8)]
    [InlineData("n As Currency", "", 8, 8)]
    [InlineData("n As Date", "", 8, 8)]
    [InlineData("n As E", "", 4, 4)]
    [InlineData("b As Byte\nn As OLE_COLOR", "", 5, 8)]
    [InlineData("s As String * 5", "", 5, 10)]
    [InlineData("s As String", "u.s = \"hello\"", 4, 4)]
    [InlineData("v As Variant", "u.v = Array(1, 2)", 16, 16)]
    [InlineData("a(3) As Long", "", 16, 16)]
    [InlineData("b(4) As Byte", "", 5, 5)]
    [InlineData("a(1, 2) As Byte", "", 6, 6)]
    [InlineData("a(1 To 2) As String * 3", "", 6, 12)]
    [InlineData("n As Inner", "", 5, 8)]
    [InlineData("a(1) As Inner", "", 10, 16)]
    [InlineData("b As Byte\ni As Integer", "", 3, 4)]
    [InlineData("b As Byte\nd As Double", "", 9, 12)]
    [InlineData("b As Byte\ns As String * 1", "", 2, 3)]
    [InlineData("b As Byte\nn As Inner", "", 6, 12)]
    [InlineData("a() As Long\nb As Byte", "", 5, 8)]
    [InlineData("a() As Long\nb As Byte", "ReDim u.a(9)", 5, 8)]
    [InlineData("o As Object\nb As Byte", "", 5, 8)]
    public async Task Type_lengths_use_the_declared_fields(string fields, string assign, int len, int lenB)
    {
        await Run($"""
            Private Enum E
                Zero
            End Enum
            Private Type Inner
                n As Long
                b As Byte
            End Type
            Private Type T
                {fields}
            End Type
            Dim u As T
            {assign}
            Debug.Print Len(u), TypeName(Len(u))
            Debug.Print LenB(u), TypeName(LenB(u))
            """);
        AssertDebugLog([new Vb6Value(len), "Integer", new Vb6Value(lenB), "Integer"]);
    }

    // #4925 and #8965 measure the alias size.
    [Fact]
    public async Task A_type_of_one_scalar_alias_has_its_measured_size()
    {
        await Run("Private Type Rec\nn As OLE_COLOR\nEnd Type\nDim r As Rec\nDebug.Print Len(r), CLng(LenB(r))");
        AssertDebugLog([new Vb6Value(4), new Vb6Value(4L)]);
    }

    // #8965: an As New field counts the reference even before the object exists.
    [Fact]
    public async Task Sizing_an_As_New_field_does_not_create_the_object()
    {
        await RunClasses("""
            Private Type Rec
                o As New Class1
                n As Integer
            End Type
            Public starts As Long
            Dim r As Rec
            Debug.Print Len(r), TypeName(Len(r)), LenB(r), TypeName(LenB(r)), starts
            """, ("Class1", "Private Sub Class_Initialize()\nstarts = starts + 1\nEnd Sub"));
        AssertDebugLog([new Vb6Value(6), "Integer", new Vb6Value(8), "Integer", new Vb6Value(0L)]);
    }

    // #8965: every path to the same Type has the same lengths.
    [Theory]
    [InlineData("r")]
    [InlineData("(r)")]
    [InlineData("kept")]
    [InlineData("g")]
    [InlineData("Module2.g")]
    [InlineData("fixedRows(1)")]
    [InlineData("dynamicRows(1)")]
    [InlineData("outer.row")]
    [InlineData("outerRows(1).row")]
    [InlineData("outer.rows(2)")]
    [InlineData(".row")]
    public async Task Type_lengths_are_independent_of_how_it_is_reached(string operand)
    {
        await RunModules($"""
            Main
            Sub Main()
                Dim r As Rec, fixedRows(2) As Rec, dynamicRows() As Rec
                Dim outer As Holder, outerRows(2) As Holder
                Static kept As Rec
                ReDim dynamicRows(2)
                With outer
                    Debug.Print Len({operand}), TypeName(Len({operand}))
                    Debug.Print LenB({operand}), TypeName(LenB({operand}))
                End With
            End Sub
            """, ("Module2", """
            Public Type Rec
                n As Long
                b As Byte
            End Type
            Public Type Holder
                row As Rec
                rows(2) As Rec
            End Type
            Public g As Rec
            """));
        AssertDebugLog([new Vb6Value(5), "Integer", new Vb6Value(8), "Integer"]);
    }

    // ByRef and With over a Type, including the multiple-plain-field control rows of #8965.
    [Theory]
    [InlineData("Long", 4)]
    [InlineData("Single", 4)]
    [InlineData("Double", 8)]
    [InlineData("Currency", 8)]
    [InlineData("Date", 8)]
    public async Task A_ByRef_Type_sizes_the_same_inside_and_outside_With(string type, int bytes)
    {
        await Run($"""
            Private Type Rec
                b As Byte
                n As {type}
            End Type
            Dim r As Rec
            Measure r
            Private Sub Measure(ByRef x As Rec)
                Debug.Print Len(x), TypeName(Len(x)), LenB(x), TypeName(LenB(x))
                With x
                    Debug.Print Len(x), TypeName(Len(x)), LenB(x), TypeName(LenB(x))
                End With
            End Sub
            """);
        AssertDebugLog([new Vb6Value(1 + bytes), "Integer", new Vb6Value(4 + bytes), "Integer",
            new Vb6Value(1 + bytes), "Integer", new Vb6Value(4 + bytes), "Integer"]);
    }

    [Fact]
    public async Task A_Type_length_evaluates_its_subscript_once()
    {
        await Run("""
            Private Type Rec
                b As Byte
                n As Long
            End Type
            Private calls As Long
            Dim u(1) As Rec
            Debug.Print LenB(u(NextIndex())), calls
            Debug.Print Len(u(NextIndex())), calls
            Private Function NextIndex() As Long
                calls = calls + 1
                NextIndex = 1
            End Function
            """);
        AssertDebugLog([new Vb6Value(8), new Vb6Value(1L), new Vb6Value(5), new Vb6Value(2L)]);
    }

    // #8965's fixed-array rule, exercised repeatedly so enumerating the elements is expensive.
    [Fact(Timeout = 60_000)]
    public async Task Fixed_array_length_is_computed_from_the_bounds()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await Run("""
            Private Type Rec
                a(8190) As Long
            End Type
            Dim r As Rec, i As Long, n As Variant
            For i = 1 To 10000
                n = LenB(r)
            Next
            Debug.Print n, TypeName(n), Len(r), TypeName(Len(r))
            """);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30));
        AssertDebugLog([new Vb6Value(32764), "Integer", new Vb6Value(32764), "Integer"]);
    }

    // Each by its own count: 16,384 characters are 32,768 bytes (measured, #8965).
    [Theory]
    [InlineData("b(32766) As Byte", 32767, "Integer", 32767, "Integer")]
    [InlineData("b(32767) As Byte", 32768, "Long", 32768, "Long")]
    [InlineData("b(39999) As Byte\nn As Long", 40004, "Long", 40004, "Long")]
    [InlineData("s As String * 16384", 16384, "Integer", 32768, "Long")]
    public async Task A_size_is_an_Integer_up_to_32767_and_a_Long_above(string fields, long len, string lenType, long lenB, string lenBType)
    {
        await Run($"Private Type Rec\n{fields}\nEnd Type\nDim r As Rec\nDebug.Print CLng(Len(r)), TypeName(Len(r)), CLng(LenB(r)), TypeName(LenB(r))");
        AssertDebugLog([new Vb6Value(len), lenType, new Vb6Value(lenB), lenBType]);
    }
}
