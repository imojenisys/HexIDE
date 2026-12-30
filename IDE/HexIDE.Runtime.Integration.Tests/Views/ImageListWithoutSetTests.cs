using HexIDE.Integration.Tests;
using HexIDE.Runtime.Components.InBox;
using static HexIDE.Runtime.Integration.Tests.Views.PictureThroughAFormTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code, #8176. For BuddyControl's String readback see
// docs/vb6-fidelity-oracle/in-box-controls-the-updown.md, "The buddy".
public class ImageListWithoutSetTests
{
    private static readonly (string Control, string Member)[] Lists =
    [
        ("Toolbar", "ImageList"), ("Toolbar", "HotImageList"), ("Toolbar", "DisabledImageList"),
        ("ListView", "Icons"), ("ListView", "SmallIcons"), ("ListView", "ColumnHeaderIcons"),
        ("TabStrip", "ImageList"), ("TreeView", "ImageList"),
    ];

    public static TheoryData<string, string, string, string, bool> ReceiverSpellings()
    {
        var rows = new TheoryData<string, string, string, string, bool>();
        foreach (var (control, member) in Lists.Append(("UpDown", "BuddyControl")))
        {
            foreach (var target in new[] { "X", "Me.X", "Form1.X", "f.X", "Me!X", "Me.Controls(\"X\")" })
                rows.Add(control, member, $"{target}.{member} = RHS", "X", true);
            rows.Add(control, member, $"Let Me.X.{member} = RHS", "X", true);
            rows.Add(control, member, $"With X\n.{member} = RHS\nEnd With", "X", true);
            rows.Add(control, member, $"With Me.X\n.{member} = RHS\nEnd With", "X", true);
            rows.Add(control, member, $"With Me\n.X.{member} = RHS\nEnd With", "X", true);
            foreach (var view in new[] { "Object", "Control", control, "Variant" })
                rows.Add(control, member, $"Dim o As {view}\nSet o = X\no.{member} = RHS", "X", true);
            foreach (var target in new[] { "f.X", "f!X", "f.Controls(\"X\")" })
                rows.Add(control, member, $"{target}.{member} = RHS", "f.X", false);
            rows.Add(control, member, $"With f.X\n.{member} = RHS\nEnd With", "f.X", false);
            rows.Add(control, member, $"With f\n.X.{member} = RHS\nEnd With", "f.X", false);
            rows.Add(control, member, $"Dim g As Object\nSet g = f\ng.X.{member} = RHS", "f.X", false);
            // Saved UpDown arrays cannot start in HexIDE (#1093).
            if (control != "UpDown")
            {
                rows.Add(control, member, $"XA(1).{member} = RHS", "XA(1)", true);
                rows.Add(control, member, $"Me.XA(1).{member} = RHS", "XA(1)", true);
                rows.Add(control, member, $"f.XA(1).{member} = RHS", "f.XA(1)", false);
                rows.Add(control, member, $"Dim o As Control\nFor Each o In XA\no.{member} = RHS\nNext", "XA(1)", true);
            }
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ReceiverSpellings))]
    public void The_member_takes_the_reference_without_Set(string control, string member, string statement, string read, bool inForm)
    {
        var owner = inForm ? "" : "f.";
        var buddy = control == "UpDown";
        var operand = owner + (buddy ? "Text1" : "ImageList1");
        var check = buddy ? $"{read}.{member}" : $"({read}.{member} Is {operand})";
        Check(control, $"""
            {statement.Replace("RHS", operand)}
            Debug.Print ">" & {check}
            """, buddy ? ">Text1" : ">True", inForm, read.Contains("XA", StringComparison.Ordinal));
    }

    public static TheoryData<string, string, bool> ForeignObjects()
    {
        var rows = new TheoryData<string, string, bool>();
        foreach (var row in ReceiverSpellings())
        {
            var (control, _, statement, _, inForm) = row.Data;
            if (control != "UpDown")
                rows.Add(control, statement, inForm);
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ForeignObjects))]
    public void An_object_of_another_class_reaches_the_setter(string control, string statement, bool inForm)
    {
        var owner = inForm ? "" : "f.";
        Check(control, $"""
            On Error Resume Next
            {statement.Replace("RHS", owner + "Text1")}
            Debug.Print ">" & Err.Number
            """, ">35610", inForm, statement.Contains("XA", StringComparison.Ordinal));
    }

    public static TheoryData<string, string> ImageListMembers()
    {
        var rows = new TheoryData<string, string>();
        foreach (var (control, member) in Lists)
            rows.Add(control, member);
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ImageListMembers))]
    public void Both_typed_and_Object_variables_apply_the_measured_scalar_errors(string control, string member)
    {
        Check(control, $"""
            Dim typed As {control}, late As Object, v As Variant, i As Integer
            Set typed = X
            Set late = X
            On Error Resume Next
            For i = 1 To 4
                Select Case i
                    Case 1: v = "wrong"
                    Case 2: v = 5
                    Case 3: v = Null
                    Case 4: v = Empty
                End Select
                Err.Clear
                typed.{member} = v
                Debug.Print ">" & Err.Number
                Err.Clear
                late.{member} = v
                Debug.Print ">" & Err.Number
            Next
            """, [">424", ">13", ">424", ">13", ">424", ">13", ">424", ">13"]);
    }

    [AvaloniaTheory]
    [MemberData(nameof(ImageListMembers))]
    public void Parentheses_read_the_lists_default_member_and_do_not_bind_it(string control, string member)
    {
        Check(control, $"""
            On Error Resume Next
            X.{member} = (ImageList1)
            Debug.Print ">" & Err.Number & "|" & (X.{member} Is Nothing)
            """, ">438|True");
    }

    [AvaloniaTheory]
    [MemberData(nameof(ImageListMembers))]
    public void An_object_variable_holding_Nothing_unbinds_the_list(string control, string member)
    {
        Check(control, $"""
            Dim v As Object
            Set X.{member} = ImageList1
            Me.X.{member} = v
            Debug.Print ">" & (X.{member} Is Nothing)
            """, ">True");
    }

    // Bare common-control assignments already accepted a literal Nothing. Keep those existing HexIDE paths.
    [AvaloniaTheory]
    [InlineData("ListView", "Icons")]
    [InlineData("ListView", "SmallIcons")]
    [InlineData("ListView", "ColumnHeaderIcons")]
    [InlineData("TabStrip", "ImageList")]
    [InlineData("TreeView", "ImageList")]
    public void Bare_Let_still_accepts_a_literal_Nothing(string control, string member)
    {
        Check(control, $"""
            Set X.{member} = ImageList1
            X.{member} = Nothing
            Debug.Print ">" & (X.{member} Is Nothing)
            """, ">True");
    }

    [AvaloniaTheory]
    [MemberData(nameof(ImageListMembers))]
    public void A_qualified_Let_still_rejects_an_empty_list(string control, string member)
    {
        Check(control, $"""
            ImageList1.ListImages.Clear
            On Error Resume Next
            Me.X.{member} = ImageList1
            Debug.Print ">" & Err.Number
            """, ">35613");
    }

    [AvaloniaTheory]
    [MemberData(nameof(ImageListMembers))]
    public void CallByName_with_VbLet_passes_the_list(string control, string member)
    {
        Check(control, $"""
            CallByName X, "{member}", VbLet, ImageList1
            Debug.Print ">" & (X.{member} Is ImageList1)
            """, ">True");
    }

    [AvaloniaTheory]
    [InlineData("Object")]
    [InlineData("ImageList")]
    [InlineData("Variant")]
    public void A_list_from_a_variable_is_taken(string view)
    {
        Check("Toolbar", $"""
            Dim v As {view}
            Set v = ImageList1
            Me.X.ImageList = v
            Debug.Print ">" & (X.ImageList Is ImageList1)
            """, ">True");
    }

    [AvaloniaTheory]
    [InlineData("Frame1")]
    [InlineData("New Collection")]
    public void An_early_bound_list_property_rejects_the_other_measured_objects(string given)
    {
        Check("ListView", $"""
            On Error Resume Next
            Me.X.SmallIcons = {given}
            Debug.Print ">" & Err.Number
            """, ">35610");
    }

    [AvaloniaTheory]
    [InlineData("v = \"wrong\"", 380)]
    [InlineData("v = Null", 380)]
    [InlineData("Set v = Text1", 380)]
    [InlineData("Set v = Frame1", 380)]
    [InlineData("Set v = Nothing", 380)]
    public void Early_bound_BuddyControl_rejects_the_measured_wrong_values(string initialize, int error)
    {
        Check("UpDown", $"""
            Dim v As Variant
            {initialize}
            On Error Resume Next
            Me.X.BuddyControl = v
            Debug.Print ">" & Err.Number
            """, $">{error}");
    }

    [AvaloniaTheory]
    [InlineData("X.BuddyControl = RHS", true)]
    [InlineData("Me.X.BuddyControl = RHS", true)]
    [InlineData("Form1.X.BuddyControl = RHS", true)]
    [InlineData("f.X.BuddyControl = RHS", true)]
    [InlineData("Let Me.X.BuddyControl = RHS", true)]
    [InlineData("With X\n.BuddyControl = RHS\nEnd With", true)]
    [InlineData("With Me.X\n.BuddyControl = RHS\nEnd With", true)]
    [InlineData("With Me\n.X.BuddyControl = RHS\nEnd With", true)]
    [InlineData("Dim o As UpDown\nSet o = X\no.BuddyControl = RHS", true)]
    [InlineData("f.X.BuddyControl = RHS", false)]
    [InlineData("With f.X\n.BuddyControl = RHS\nEnd With", false)]
    [InlineData("With f\n.X.BuddyControl = RHS\nEnd With", false)]
    public void An_early_bound_UpDown_rejects_a_Frame_in_each_spelling(string statement, bool inForm)
    {
        Check("UpDown", $"""
            On Error Resume Next
            {statement.Replace("RHS", inForm ? "Frame1" : "f.Frame1")}
            Debug.Print ">" & Err.Number
            """, ">380", inForm);
    }

    [AvaloniaFact]
    public void A_function_in_front_of_the_control_runs_once()
    {
        Check("Toolbar", """
            FF().X.ImageList = ImageList1
            Debug.Print ">" & calls & "|" & (X.ImageList Is ImageList1)
            """, [">1|True"], form: """
            Private calls As Integer
            Private Function FF() As Form1
                calls = calls + 1
                Set FF = Me
            End Function
            """);
    }

    [AvaloniaFact]
    public void BuddyControl_with_Set_reads_the_buddys_name()
    {
        Check("UpDown", """
            Set X.BuddyControl = Text1
            Debug.Print ">" & TypeName(X.BuddyControl) & "|" & X.BuddyControl
            """, ">String|Text1");
    }

    private static void Check(string control, string statements, string expected, bool inForm = true, bool array = false) =>
        Check(control, statements, [expected], inForm, array);

    private static void Check(string control, string statements, string[] expected, bool inForm = true, bool array = false,
        string form = "")
    {
        var library = control == "UpDown" ? ControlLibraries.MSComCtl2 : ControlLibraries.MSComctlLib;
        var block = $$"""
            Begin {{library.Name}}.{{control}} {{(array ? "XA" : "X")}}
               {{(array ? "Index = 1" : "")}}
               {{(control == "Toolbar" ? "Align = 1" : "")}}
               Height = 420
               Width = {{(control == "UpDown" ? 240 : 1500)}}
               Top = 1000
            End
            """;
        const string otherControls = """
            Begin MSComctlLib.ImageList ImageList1
            End
            Begin VB.TextBox Text1
               Width = 600
               Height = 285
            End
            Begin VB.Frame Frame1
               Width = 600
               Height = 400
            End
            """;
        var owner = inForm ? "" : "f.";
        var body = $"""
            {owner}ImageList1.ImageWidth = 16
            {owner}ImageList1.ImageHeight = 16
            {owner}ImageList1.ListImages.Add , , {PictureFile("x.ico")}
            {statements}
            """;
        var main = "Dim f As Form1\nSet f = Form1\nLoad Form1\n" + (inForm ? "Form1.Go" : body);
        var events = form + (inForm ? $"\nPublic Sub Go()\nDim f As Form1\nSet f = Me\n{body}\nEnd Sub" : "");
        var project = MDIChildRuntimeTests.CreateProject(main, block + "\n" + otherControls, ordinaryForm: true, form1Events: events);
        AddLibrary(ControlLibraries.MSComctlLib);
        if (control == "UpDown")
            AddLibrary(library);
        var run = MDIChildRuntimeTests.RunProject(project, ordinaryForm: true);

        run.Errors.Should().BeEmpty();
        Printed(run).Should().Equal(expected);

        void AddLibrary(RuntimeLibrary reference) => project.AddObjectLine($"Object = \"{reference.Guid}#{reference.Version}#0\"; \"{reference.File}\"");
    }
}
