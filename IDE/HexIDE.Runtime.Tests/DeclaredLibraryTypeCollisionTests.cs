using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// #8266, VB6 SP6 native and p-code: docs/vb6-fidelity-oracle/enums.md, "A class or a form with the name of a library's Enum".
public class DeclaredLibraryTypeCollisionTests : BaseVBTestFixture
{
    public static TheoryData<string, string, string?> Declarations()
    {
        var cases = new TheoryData<string, string, string?>();
        foreach (var (type, className) in new (string, string?)[]
        {
            ("VbMsgBoxResult", "VbMsgBoxResult"), ("pRoBe.vBmSgBoXrEsUlT", "VbMsgBoxResult"),
            ("VbCompareMethod", "VbCompareMethod"), ("Probe.VbCompareMethod", "VbCompareMethod"),
            ("OLE_COLOR", "OLE_COLOR"), ("Probe.OLE_COLOR", "OLE_COLOR"),
            ("VBA.VbMsgBoxResult", null), ("VBA.VbCompareMethod", null), ("StDoLe.Ole_Color", null),
            ("Colours", null), ("Probe.Colours", null), ("VbDayOfWeek", null),
        })
            foreach (var declaration in new[] { "Local", "Static", "Module", "Fixed array", "ReDim", "Type field" })
                cases.Add(declaration, type, className);
        return cases;
    }

    [Theory]
    [MemberData(nameof(Declarations))]
    public async Task The_declaration_selects_the_project_object_or_library_scalar(string declaration, string type, string? className)
    {
        var (module, local, read) = declaration switch
        {
            "Local" => ("", $"Dim x As {type}", "x"),
            "Static" => ("", $"Static x As {type}", "x"),
            "Module" => ($"Private x As {type}", "", "x"),
            "Fixed array" => ("", $"Dim x(1) As {type}", "x(0)"),
            "ReDim" => ("", $"Dim x() As {type}\nReDim x(1) As {type}", "x(0)"),
            "Type field" => ($"Private Type Record\n    Item As {type}\nEnd Type", "Dim x As Record", "x.Item"),
            _ => throw new ArgumentOutOfRangeException(nameof(declaration)),
        };
        var checks = className switch
        {
            null => $"Debug.Print {read}",
            "VbCompareMethod" => $"Debug.Print {read} Is Nothing\nSet {read} = Nothing\nDebug.Print TypeName({read})",
            _ => $"Debug.Print {read} Is Nothing\nSet {read} = New {className}\nDebug.Print TypeName({read})",
        };
        var expected = className switch
        {
            null => new List<Vb6Value> { "Long", new Vb6Value(0L) },
            "VbCompareMethod" => ["Nothing", true, "Nothing"],
            _ => ["Nothing", true, className],
        };
        if (declaration == "Fixed array")
        {
            // The fixed array keeps its bounds and resets objects to Nothing (#1482).
            checks += $"\nErase x\nDebug.Print TypeName({read})";
            expected.Add(className is null ? "Long" : "Nothing");
        }

        await RunProbe($"""
            Private Enum Colours
                Red = 1
            End Enum
            {module}

            Sub ProbeTypes()
                {local}
                Debug.Print TypeName({read})
                {checks}
            End Sub
            ProbeTypes

            """);
        AssertDebugLog(expected);
    }

    [Theory]
    [InlineData("VbMsgBoxResult")]
    [InlineData("Probe.VbMsgBoxResult")]
    public async Task One_Dim_can_declare_an_object_and_an_As_New_object(string type)
    {
        await RunProbe($"""
            Sub ProbeTypes()
                Dim a As {type}, b As New {type}
                Debug.Print a Is Nothing
                Set a = b
                Debug.Print TypeName(a)
                Debug.Print a Is b
            End Sub
            ProbeTypes

            """);
        AssertDebugLog([true, "VbMsgBoxResult", true]);
    }

    [Theory]
    [InlineData("VbMsgBoxResult", "Nothing", false)]
    [InlineData("Probe.VbCompareMethod", "Nothing", false)]
    [InlineData("Probe.VbCompareMethod", "Nothing", true)]
    [InlineData("stdole.OLE_COLOR", "Long", false)]
    public async Task ReDim_can_itself_declare_the_array(string type, string element, bool formNameOnly)
    {
        await RunProbe($"""
            Sub ProbeTypes()
                ReDim x(1) As {type}
                Debug.Print TypeName(x(0))
                Erase x
                ReDim x(1) As {type}
                Debug.Print TypeName(x(0))
            End Sub
            ProbeTypes

            """, formNameOnly);
        AssertDebugLog([element, element]);
    }

    [Theory]
    [InlineData("VbMsgBoxResult")]
    [InlineData("Probe.VbMsgBoxResult")]
    public async Task A_project_UserControl_also_shadows_the_library_Enum(string type)
    {
        await new BasicInterpreter(new MockStdLib(debug), context, rootEnv, $"""
            Dim x As {type}
            Debug.Print TypeName(x)
            Debug.Print x Is Nothing

            """, "Module1", additionalModules: null, classModules: null, InterpreterModuleKind.Standard,
            formModules: null, compilationConstants: null, hostedControls: [("VbMsgBoxResult", "")]) { ProjectName = "Probe" }.Execute();
        AssertDebugLog(["Nothing", true]);
    }

    private Task RunProbe(string code, bool formNameOnly = false) => new BasicInterpreter(new MockStdLib(debug), context, rootEnv, code,
        classModules: [("VbMsgBoxResult", ""), ("OLE_COLOR", "")], formModules: formNameOnly ? null : [("VbCompareMethod", "")])
    {
        ProjectName = "Probe",
        ProjectFormNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "VbCompareMethod" },
    }.Execute();
}
