using System.Collections.Generic;
using Avalonia.Headless.XUnit;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/8536
// and https://github.com/hexide-io/HexIDE/issues/8218.
public class DeclaredObjectStoreTests
{
    private const string Variable = "variable", ArrayElement = "array element", TypeField = "Type field";
    private const string Given = "parameter given Nothing", Omitted = "parameter left out";

    public static TheoryData<string, string, string, string, string, int> StoreRows
    {
        get
        {
            var rows = new TheoryData<string, string, string, string, string, int>();
            foreach (var source in new[] { "Object", "Variant" })
            {
                foreach (var (type, original) in new[]
                {
                    ("Class1", "New Class1"), ("Form", "Form2"), ("Form1", "Form1"),
                    ("MDIForm", "MDIForm1"), ("CommandButton", "Form1.Command1"), ("TextBox", "Form1.Text1"),
                })
                foreach (var candidate in new[] { "Err", "App", "Screen", "Printer", "Forms", "Form1.Text1.Font", "Nothing" })
                {
                    Add(type, original, candidate, candidate == "Nothing" ? 0 : 13, Variable, ArrayElement, Given, Omitted);
                    if (type != "MDIForm")
                        Add(type, original, candidate, candidate == "Nothing" ? 0 : 13, TypeField);
                }

                foreach (var candidate in new[] { "New Class1", "Form1", "Form1.Command1", "New Collection" })
                    Add("MDIForm", "MDIForm1", candidate, 13, Variable, ArrayElement, Given, Omitted);
                Add("Form", "Form2", "New Class1", 13, Variable, ArrayElement, TypeField, Given, Omitted);

                foreach (var (type, original) in new[]
                {
                    ("Control", "Form1.Text1"), ("StdFont", "Form1.Text1.Font"),
                    ("TextBox", "Form1.Text1"), ("Form", "Form2"),
                })
                {
                    Add(type, original, "New Collection", 13, Variable, ArrayElement, TypeField);
                    Add(type, original, "New StdFont", type == "StdFont" ? 0 : 13, Variable, ArrayElement, TypeField);
                    Add(type, "Nothing", "New Collection", 13, Given, Omitted);
                    Add(type, "Nothing", "New StdFont", type == "StdFont" ? 0 : 13, Given, Omitted);
                }

                Add("StdFont", "New StdFont", "Form1.Text1.Font", 0, Variable, ArrayElement, TypeField);
                Add("StdFont", "New StdFont", "Printer.Font", 0, Variable, ArrayElement, TypeField);
                foreach (var candidate in new[] { "App", "Screen", "Printer" })
                    Add("Control", "Form1.Text1", candidate, 0, Variable, ArrayElement, TypeField, Given, Omitted);
                Add("Form", "Form2", "MDIForm1", 0, Variable, ArrayElement, Given, Omitted);
                foreach (var candidate in new[] { "Err", "App", "Screen", "Printer", "Forms", "Form1.Text1.Font", "Nothing" })
                    foreach (var type in new[] { "Object", "Variant" })
                        Add(type, "Nothing", candidate, 0, Variable, ArrayElement, TypeField, Given, Omitted);

                void Add(string type, string original, string candidate, int error, params string[] destinations)
                {
                    foreach (var destination in destinations)
                        rows.Add(type, destination, source, original, candidate, error);
                }
            }
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(StoreRows))]
    public void Set_reports_the_error_and_keeps_the_correct_reference(
        string type, string destination, string source, string original, string candidate, int error)
    {
        var target = destination switch { ArrayElement => "slot(0)", TypeField => "record.slot", _ => "slot" };
        var seed = (destination is Given or Omitted) && original == "Nothing" && type != "Variant"
            ? "" : $"Set {target} = held";
        var setup = destination switch
        {
            Variable => $"Dim slot As {type}",
            ArrayElement => $"Dim slot(0) As {type}",
            TypeField => "Dim record As Holder",
            _ => "",
        };
        var store = $"""
            {setup}
            Dim held As Object
            Set held = {original}
            {seed}
            Debug.Print {target} Is held
            On Error Resume Next
            Err.Clear
            Set {target} = incoming
            Debug.Print Err.Number & "|" & ({target} Is {(error == 0 ? "incoming" : "held")})
            """;
        var input = $"Set incoming = {candidate}";

        if (destination is Given or Omitted)
        {
            var parameter = type == "Variant" ? "Optional slot As Variant" : $"Optional slot As {type}";
            TypedObjectArrayTests.Run(input + "\n" + (destination == Given ? "Probe Nothing" : "Probe"),
                $"Private incoming As {source}", $"""
                Private Sub Probe({parameter})
                    {store}
                End Sub
                """).Should().Equal("True", $"{error}|True");
        }
        else
        {
            var fields = destination == TypeField ? $"Private Type Holder\nslot As {type}\nEnd Type" : "";
            TypedObjectArrayTests.Run($"Dim incoming As {source}\n{input}\n{store}", fields).Should().Equal("True", $"{error}|True");
        }
    }

    [AvaloniaTheory]
    [InlineData("ErrObject", "Err")]
    [InlineData("App", "App")]
    [InlineData("Screen", "Screen")]
    [InlineData("Printer", "Printer")]
    [InlineData("Font", "Form1.Text1.Font")]
    [InlineData("New StdFont", "Form1.Text1.Font")]
    [InlineData("Control", "Form1.Text1")]
    public void Compatible_scalar_stores_keep_object_identity(string type, string expression)
    {
        TypedObjectArrayTests.Run($"""
            Dim slot As {type}, incoming As Object
            Set incoming = {expression}
            On Error Resume Next
            Err.Clear
            Set slot = incoming
            Debug.Print Err.Number & "|" & (slot Is incoming)
            """).Should().Equal("0|True");
    }

    [AvaloniaFact]
    public void Collection_refuses_other_in_box_objects_and_keeps_its_reference()
    {
        // #9294 measures that none of these objects can replace the Collection.
        TypedObjectArrayTests.Run("""
            Dim slot As Collection, incoming As Object, item As Variant
            Dim original As New Collection
            Set slot = original
            On Error Resume Next
            For Each item In Array(Err, App, Screen, Printer, Forms, Form1.Text1.Font)
                Set incoming = item
                Err.Clear
                Set slot = incoming
                Debug.Print Err.Number & "|" & (slot Is original)
            Next
            """).Should().Equal("13|True", "13|True", "13|True", "13|True", "13|True", "13|True");
    }

    private const string ClassField = "class field", ModuleVariable = "module variable", ArrayField = "array in a Type";
    private const string ByValArgument = "ByVal argument", ByRefArgument = "ByRef argument", Result = "Function result";

    // #9294's SP6 native/p-code table, with Clipboard from #8229 (object-parameters-and-wrong-arguments-late-bound.md).
    private static readonly (string Expression, string TypeName, string[] Takes)[] Objects =
    [
        ("New Class1", "Class1", ["Class1"]),
        ("New Disc", "Disc", ["Disc", "IShape"]),
        ("Form1", "Form1", ["Form1", "Form"]),
        ("Form2", "Form2", ["Form"]),
        ("MDIForm1", "MDIForm1", ["MDIForm", "Form"]),
        ("Form1.Text1", "TextBox", ["TextBox", "Control"]),
        ("Form1.Command1", "CommandButton", ["CommandButton", "Control"]),
        ("New Collection", "Collection", ["Collection"]),
        ("App", "App", ["Control"]),
        ("Screen", "Screen", ["Control"]),
        ("Clipboard", "Clipboard", ["Control"]),
        ("Printer", "Printer", ["Control"]),
        ("Err", "ErrObject", ["ErrObject"]),
        ("Forms", "Object", []),
        ("Form1.Controls", "Object", []),
        ("Form1.Text1.Font", "Font", ["StdFont", "Font"]),
        ("LoadPicture()", "Picture", ["StdPicture"]),
        ("Nothing", "Nothing", []),
    ];

    public static TheoryData<string, string> CompatibilityRows
    {
        get
        {
            var rows = new TheoryData<string, string>();
            foreach (var type in new[]
            {
                "Class1", "Disc", "IShape", "Form1", "Form", "MDIForm", "TextBox", "CommandButton",
                "Control", "Collection", "StdFont", "Font", "StdPicture", "ErrObject", "IUnknown", "Object",
            })
            foreach (var destination in new[]
            {
                Variable, ArrayElement, TypeField, ArrayField, ModuleVariable, ClassField, Given, Omitted, ByValArgument, ByRefArgument, Result,
            })
                rows.Add(type, destination);
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(CompatibilityRows))]
    public void The_same_objects_fit_each_declaration(string type, string destination)
    {
        var (target, setup, fields) = destination switch
        {
            Variable => ("slot", $"Dim slot As {type}", ""),
            ArrayElement => ("slot(0)", $"Dim slot(0) As {type}", ""),
            TypeField => ("record.slot", "Dim record As Holder", $"Private Type Holder\nslot As {type}\nEnd Type"),
            ArrayField => ("record.slot(1)", "Dim record As Holder", $"Private Type Holder\nslot(2) As {type}\nEnd Type"),
            ModuleVariable => ("Module1.slot", "", $"Public slot As {type}"),
            ClassField => ("box.slot", "Dim box As New BoxClass", ""),
            Result => ("Probe", "", ""),
            _ => ("slot", "", ""),
        };
        var (seedExpression, seedType, _) = System.Array.Find(Objects, item => System.Array.IndexOf(item.Takes, type) >= 0);
        var seed = seedExpression ?? "New Collection";
        var seedName = seedType ?? "Collection";
        var isArgument = destination is ByValArgument or ByRefArgument;
        var checks = new List<string>();
        var expected = new List<string>();
        if (!isArgument)
        {
            checks.Add($"Debug.Print TypeName({target})");
            expected.Add("Nothing");
        }

        foreach (var (expression, typeName, takes) in Objects)
        {
            var accepted = type is "Object" or "IUnknown" || expression == "Nothing" || System.Array.IndexOf(takes, type) >= 0;
            // The only TypeName values this issue pins for populated IUnknown slots are Forms and Controls.
            var inspectType = type != "IUnknown" || typeName is "Nothing" or "Object";
            var typeRead = inspectType ? $" & \"|\" & TypeName({target})" : "";
            var storedType = type == "IUnknown" && typeName == "Object" ? "Unknown" : accepted ? typeName : seedName;
            if (isArgument)
            {
                checks.Add($"""
                    Set incoming = {expression}
                    checkType = {inspectType}
                    Err.Clear
                    Probe incoming
                    Debug.Print CStr(Err.Number)
                    """);
                if (accepted)
                    expected.Add(inspectType ? $"True|{storedType}" : "True");
                expected.Add(accepted ? "0" : "13");
                continue;
            }
            checks.Add($"""
                Set original = {seed}
                Set {target} = original
                Set incoming = {expression}
                Err.Clear
                Set {target} = incoming
                Debug.Print Err.Number & "|" & ({target} Is {(accepted ? "incoming" : "original")}){typeRead}
                """);
            expected.Add((accepted ? "0|True" : "13|True") + (inspectType ? $"|{storedType}" : ""));
        }

        var stores = $"""
            {setup}
            Dim original As Object
            On Error Resume Next
            {string.Join('\n', checks)}
            """;
        var (body, procedures) = destination switch
        {
            Given or Omitted => (destination == Given ? "Probe Nothing" : "Probe", $"""
                Private Sub Probe(Optional slot As {type})
                    {stores}
                End Sub
                """),
            ByValArgument or ByRefArgument => (stores, $"""
                Private Sub Probe({(destination == ByValArgument ? "ByVal" : "ByRef")} slot As {type})
                    If checkType Then
                        Debug.Print (slot Is incoming) & "|" & TypeName(slot)
                    Else
                        Debug.Print slot Is incoming
                    End If
                End Sub
                """),
            Result => ("Set incoming = Probe()", $"""
                Private Function Probe() As {type}
                    {stores}
                End Function
                """),
            _ => (stores, ""),
        };

        TypedObjectArrayTests.Run(body, $"Private incoming As Object\nPrivate checkType As Boolean\n{fields}", procedures, project =>
        {
            AddClass(project, "IShape", "Public Sub Draw()\nEnd Sub");
            AddClass(project, "Disc", "Implements IShape\nPrivate Sub IShape_Draw()\nEnd Sub");
            if (destination == ClassField)
                AddClass(project, "BoxClass", $"Public slot As {type}");
        }).Should().Equal(expected);
    }

    private static void AddClass(ProjectDefinition project, string name, string code)
    {
        var module = new ModuleDefinition(project, name, ModuleKind.ClassModule);
        module.UpdateCode(code.ReplaceLineEndings("\r\n"));
        project.AddModule(module);
    }

    [AvaloniaFact]
    public void An_unread_library_type_keeps_its_existing_store()
    {
        // #9294 preserves HexIDE's permissive store for a declaration from an unread library.
        TypedObjectArrayTests.Run("""
            Dim slot As ADODB.Connection, incoming As Object
            Set incoming = New Collection
            Set slot = incoming
            Debug.Print slot Is incoming
            """).Should().Equal("True");
    }

    [AvaloniaFact]
    public void Automatic_instantiation_and_IUnknown_enumerators_still_work()
    {
        // vb6-fidelity-oracle/collection.md, #435 and #4679.
        TypedObjectArrayTests.Run("""
            Dim items As New Collection, old As Collection, iterator As IUnknown
            Set old = items
            Set items = Nothing
            Debug.Print items Is old
            Set iterator = items.[_NewEnum]
            Debug.Print TypeName(iterator)
            """).Should().Equal("False", "Unknown");
    }

    [AvaloniaFact]
    public void A_WithEvents_slot_still_accepts_its_designer_control()
    {
        // #8018 checks the class of the listener's target. #9294 leaves WithEvents and designer slots intact.
        TypedObjectArrayTests.Run("Load Form1", "", "", project => project.Forms[0].UpdateCode("""
            Private WithEvents listening As TextBox
            Private Sub Form_Load()
                Set listening = Text1
                Debug.Print listening Is Text1
            End Sub
            """.ReplaceLineEndings("\r\n"))).Should().Equal("True");
    }

    [AvaloniaFact]
    public void An_MDI_child_still_fits_Form_and_its_own_class()
    {
        // #9294 preserves the distinction between an MDI parent and a child form.
        TypedObjectArrayTests.Run("""
            Dim generic As Form, named As Form2, parent As MDIForm, incoming As Object
            Set incoming = Form2
            Set generic = incoming
            Set named = incoming
            Set parent = MDIForm1
            On Error Resume Next
            Set parent = incoming
            Debug.Print Err.Number & "|" & (generic Is incoming) & "|" & (named Is incoming) & "|" & (parent Is MDIForm1)
            """, "", "", project => project.Forms[1].Components[0].UnknownRawProperties.Add(new("MDIChild", ["MDIChild = -1"])))
            .Should().Equal("13|True|True|True");
    }

    [AvaloniaTheory]
    [InlineData("Form1")]
    [InlineData("New Class1")]
    public void Control_parameter_keeps_the_existing_result_for_forms_and_classes(string expression)
    {
        // The #8536 brief leaves these stores at their existing result. The #8229 oracle
        // (object-parameters-and-wrong-arguments-late-bound.md) also measures 13 at argument binding.
        TypedObjectArrayTests.Run($"""
            Dim incoming As Object
            Set incoming = {expression}
            Probe incoming
            """, procedures: """
            Private Sub Probe(ByVal incoming As Object, Optional slot As Control)
                Set slot = Form1.Text1
                On Error Resume Next
                Err.Clear
                Set slot = incoming
                Debug.Print Err.Number & "|" & (slot Is Form1.Text1)
            End Sub
            """).Should().Equal("13|True");
    }
}
