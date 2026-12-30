using Avalonia.Headless.XUnit;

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
    public void Collection_still_holds_the_unmeasured_in_box_objects()
    {
        TypedObjectArrayTests.Run("""
            Dim slot As Collection, incoming As Object, item As Variant
            For Each item In Array(Err, App, Screen, Printer, Forms, Form1.Text1.Font)
                Set incoming = item
                Err.Clear
                Set slot = incoming
                Debug.Print Err.Number & "|" & (slot Is incoming)
            Next
            """).Should().Equal("0|True", "0|True", "0|True", "0|True", "0|True", "0|True");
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
