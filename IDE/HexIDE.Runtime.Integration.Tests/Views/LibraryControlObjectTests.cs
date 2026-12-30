using System.Globalization;
using Avalonia.Headless.XUnit;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code, #9192, including the 27 December measurements.
public class LibraryControlObjectTests
{
    [AvaloniaTheory]
    [InlineData("SSTab", "Tab")]
    [InlineData("MSFlexGrid", "Rows")]
    [InlineData("RichTextBox", "Text")]
    [InlineData("CommonDialog", "Filter")]
    [InlineData("MaskEdBox", "Text")]
    [InlineData("DTPicker", "Value")]
    [InlineData("MonthView", "Value")]
    [InlineData("UpDown", "Value")]
    [InlineData("FlatScrollBar", "Value")]
    [InlineData("Animation", "AutoPlay")]
    [InlineData("Slider", "Value")]
    [InlineData("ProgressBar", "Value")]
    [InlineData("TreeView", "Nodes.Count")]
    [InlineData("ListView", "ListItems.Count")]
    [InlineData("Toolbar", "HelpContextID")]
    [InlineData("StatusBar", "Panels.Count")]
    [InlineData("TabStrip", "Tabs.Count")]
    [InlineData("ImageList", "ListImages.Count")]
    public async Task Object_is_distinct_and_shares_the_controls_own_members(string name, string member) =>
        (await Run(name, $$"""
            Dim o As Object, x As Object, c As Control
            Set o = F.Ctl.Object
            Set x = F.Ctl
            Set c = F.Ctl
            Debug.Print TypeName(F.Ctl.Object), TypeName(o), IsObject(o), VarType(o) = VarType(x)
            Debug.Print F.Ctl.Object Is F.Ctl, F.Ctl Is F.Ctl.Object, x Is o, o Is Nothing
            Debug.Print F.Ctl.Object Is F.Ctl.Object, o Is x.Object, o Is c.Object
            Debug.Print o.{{member}} = x.{{member}}
            On Error Resume Next
            Debug.Print o.tAg
            Debug.Print Err.Number
            """)).Should().Equal(name, name, true, true, false, false, false, false, true, true, true, true, 438L);

    [AvaloniaTheory]
    [InlineData("Slider")]
    [InlineData("ListView")]
    public async Task Object_flows_through_variants_collections_and_object_parameters(string name) =>
        (await Run(name, $$"""
            Dim o As Object, v As Variant, items As New Collection, c As Control
            Set o = F.Ctl.Object
            Set v = F.Ctl.Object
            items.Add v
            Debug.Print v Is o, items(1) Is o, F.Controls("Ctl").Object Is o
            For Each c In F.Controls
                If c Is F.Ctl Then Debug.Print c.Object Is o
            Next
            TakeObject o, F.Ctl.Object
            TakeObjectByRef F.Ctl.Object, o
            Debug.Print TypeOf F.Ctl.Object Is Object, TypeOf F.Ctl.Object Is Control, TypeOf F.Ctl.Object Is {{name}}
            Debug.Print CallByName(F.Ctl, "Object", VbGet) Is o
            """, moduleCode: """
            Private Sub TakeObject(ByVal actual As Object, ByVal expected As Object)
                Debug.Print actual Is expected
            End Sub
            Private Sub TakeObjectByRef(ByRef actual As Object, ByRef expected As Object)
                Debug.Print actual Is expected
            End Sub
            """)).Should().Equal(true, true, true, true, true, true, true, false, false, true);

    [AvaloniaTheory]
    [InlineData("Slider", "Slider")]
    [InlineData("Slider", "Control")]
    [InlineData("ListView", "ListView")]
    [InlineData("ListView", "Control")]
    public async Task Typed_control_variables_and_parameters_reject_Object(string name, string declaration) =>
        (await Run(name, $$"""
            Dim x As {{declaration}}
            Set x = F.Ctl
            On Error Resume Next
            Set x = F.Ctl.Object
            Debug.Print Err.Number, x Is F.Ctl
            Err.Clear
            TakeControl F.Ctl.Object
            Debug.Print Err.Number
            Err.Clear
            TakeControlByRef F.Ctl.Object
            Debug.Print Err.Number
            """, moduleCode: $$"""
            Private Sub TakeControl(ByVal x As {{declaration}})
                Debug.Print "entered"
            End Sub
            Private Sub TakeControlByRef(ByRef x As {{declaration}})
                Debug.Print "entered"
            End Sub
            """)).Should().Equal(13L, true, 13L, 13L);

    [AvaloniaTheory]
    [InlineData("F.Ctl.Object.Value = 4", 4L)]
    [InlineData("F.Ctl.Object = 4", 4L)]
    [InlineData("Dim o As Object: Set o = F.Ctl.Object: o.Value = 4", 4L)]
    [InlineData("Dim o As Object: Set o = F.Ctl.Object: o = 4", 4L)]
    [InlineData("With F.Ctl.Object\n.Value = 3\nEnd With", 3L)]
    public async Task Slider_writes_reach_the_control_and_raise_Change(string statement, long expected) =>
        (await Run("Slider", $"""
            {statement}
            Debug.Print F.Ctl.Value
            """, formCode: """
            Private Sub Ctl_Change()
                Debug.Print Ctl.Value
            End Sub
            """)).Should().Equal(expected, expected);

    [AvaloniaFact]
    public async Task Slider_array_elements_have_their_own_Object_and_Change_index() =>
        (await Run("Slider", """
            F.Ctl(1).Object.Value = 2
            Debug.Print F.Ctl(1).Value, F.Ctl(0).Value, F.Ctl(0).Object Is F.Ctl(1).Object
            """, formCode: """
            Private Sub Ctl_Change(Index As Integer)
                Debug.Print Index
            End Sub
            """, array: true)).Should().Equal((short)1, 2L, 0L, false);

    [AvaloniaTheory]
    [InlineData("Slider", "Value", "1", "2")]
    [InlineData("ProgressBar", "Value", "1", "2")]
    [InlineData("UpDown", "Value", "1", "2")]
    [InlineData("FlatScrollBar", "Value", "1", "2")]
    [InlineData("CommonDialog", "Filter", "\"a|*.a\"", "\"b|*.b\"")]
    [InlineData("RichTextBox", "Text", "\"x\"", "\"y\"")]
    [InlineData("Toolbar", "HelpContextID", "7", "8")]
    public async Task Named_writes_are_visible_from_both_references(string name, string member, string first, string second) =>
        (await Run(name, $$"""
            F.Ctl.Object.{{member}} = {{first}}
            Debug.Print F.Ctl.{{member}} = {{first}}
            F.Ctl.{{member}} = {{second}}
            Debug.Print F.Ctl.Object.{{member}} = F.Ctl.{{member}}
            """)).Should().Equal(true, true);

    [AvaloniaFact]
    public async Task ListView_Object_can_add_to_the_live_collection() =>
        (await Run("ListView", """
            F.Ctl.Object.ListItems.Add , , "one"
            Debug.Print F.Ctl.ListItems.Count
            """)).Should().Equal(1L);

    // #790 also measures Date addition on the DTPicker's Value.
    [AvaloniaTheory]
    [InlineData("Slider", "0", "1", 0L)]
    [InlineData("ListView", "0", "0", 438L)]
    [InlineData("CommonDialog", "0", "0", 394L)]
    [InlineData("RichTextBox", "F.Ctl.TextRTF", null, 0L)]
    [InlineData("DTPicker", "F.Ctl.Value", "#1/3/2003#", 0L)]
    public async Task Object_reads_the_controls_default_where_a_value_is_needed(string name, string value, string? sum, long error) =>
        (await Run(name, $$"""
            Dim v As Variant
            {{(name == "DTPicker" ? "F.Ctl.Value = #1/2/2003#" : "")}}
            On Error Resume Next
            v = F.Ctl.Object
            Debug.Print Err.Number
            Err.Clear
            Debug.Print {{(error == 0 ? $"v = {value}" : "IsEmpty(v)")}}
            {{(sum is null ? "" : $"v = F.Ctl.Object + 1\nDebug.Print Err.Number\nErr.Clear\nDebug.Print {(error == 0 ? $"v = {sum}" : "IsEmpty(v)")} ")}}
            """)).Should().Equal(sum is null ? [error, true] : [error, true, error, true]);

    [AvaloniaFact]
    public async Task CallByName_gets_the_same_Object_and_its_Value() =>
        (await Run("Slider", """
            Dim o As Object
            Set o = CallByName(F.Ctl, "Object", VbGet)
            F.Ctl.Value = 4
            Debug.Print o Is F.Ctl.Object, CallByName(o, "Value", VbGet)
            On Error Resume Next
            Debug.Print CallByName(o, "Tag", VbGet)
            Debug.Print Err.Number
            """)).Should().Equal(true, 4L, 438L);

    [AvaloniaTheory]
    [InlineData("Slider")]
    [InlineData("ListView")]
    public async Task Setting_the_extenders_Object_property_is_refused(string name) =>
        (await Run(name, """
            Dim o As Object
            Set o = F.Ctl
            On Error Resume Next
            Set F.Ctl.Object = Nothing
            Debug.Print Err.Number
            Err.Clear
            Set o.Object = Nothing
            Debug.Print Err.Number, Err.Description
            """)).Should().Equal(438L, 383L, "'Object' property is read-only");

    public static TheoryData<string, string> ExtenderNames => new(
        from control in new[] { "Slider", "ListView" }
        from member in ("Name Tag Parent Object Index Left Top Width Height Visible TabIndex TabStop DragMode DragIcon "
            + "WhatsThisHelpID ToolTipText Container HelpContextID CausesValidation DataBindings Align Negotiate DataSource "
            + "DataField DataMember DataFormat Move ZOrder SetFocus Drag ShowWhatsThis").Split(' ')
        select (control, member));

    [AvaloniaTheory]
    [MemberData(nameof(ExtenderNames))]
    public async Task Object_has_no_form_owned_members(string name, string member) =>
        (await Run(name, $$"""
            Dim o As Object
            Set o = F.Ctl.Object
            On Error Resume Next
            Debug.Print o.{{member}}
            Debug.Print Err.Number
            Err.Clear
            o.{{member}} = 1
            Debug.Print Err.Number
            Err.Clear
            Set o.{{member}} = Nothing
            Debug.Print Err.Number
            Err.Clear
            Call o.{{member}}()
            Debug.Print Err.Number
            Err.Clear
            o.{{member}}
            Debug.Print Err.Number
            """)).Should().Equal(438L, 438L, 438L, 438L, 438L);

    [AvaloniaTheory]
    [InlineData("ListView", "SmallIcons")]
    [InlineData("Toolbar", "ImageList")]
    [InlineData("TreeView", "ImageList")]
    [InlineData("ListView", "Icons")]
    [InlineData("TabStrip", "ImageList")]
    public void Set_binds_an_ImageLists_Object_to_a_control(string name, string member)
    {
        var picture = PictureThroughAFormTests.PictureFile("x.ico");
        var run = PictureThroughAFormTests.Run($"""
            ImageList1.ListImages.Add , "one", {picture}
            Set X.{member} = ImageList1.Object
            Debug.Print ">" & X.{member}.ListImages.Count
            """, inForm: true, more: $"""
            Begin MSComctlLib.{name} X
               Height = 1500
               Width = 1500
            End
            Begin MSComctlLib.ImageList ImageList1
            End
            """);
        run.Errors.Should().BeEmpty();
        PictureThroughAFormTests.Printed(run).Should().Equal(">1");
    }

    [AvaloniaFact]
    public async Task Intrinsic_controls_still_have_no_Object_member() =>
        (await Run("Slider", """
            Dim o As Object, result As Object
            Set o = F.Text1
            On Error Resume Next
            Set result = o.Object
            Debug.Print Err.Number
            """)).Should().Equal(438L);

    [AvaloniaFact]
    public async Task FlexGrid_Object_keeps_the_grids_DataSource_refusal()
    {
        Func<Task> run = () => Run("MSFlexGrid", "Dim data As Object\nSet data = F.Ctl.Object.DataSource");
        (await run.Should().ThrowAsync<NotImplementedException>()).WithMessage("MSFlexGrid.DataSource is not implemented (#1099)");
    }

    private static async Task<List<object?>> Run(string name, string code, string formCode = "", string moduleCode = "", bool array = false)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        var (library, _, reference) = LibraryTypeNameTests.Controls.Single(row => row.Data.Item2 == name).Data;
        string Control(string index, int top) => $$"""
               Begin {{library}}.{{name}} Ctl
                  {{(name == "CommonDialog" ? "" : "Height = 375")}}
                  Left = 240
                  Top = {{top}}
                  {{(name == "CommonDialog" ? "" : "Width = 2655")}}
                  {{index}}
               End
            """;
        var form = $$"""
            VERSION 5.00
            Object = {{reference}}
            Begin VB.Form Form1
               ClientHeight = 3015
               ClientWidth = 4560
               {{Control(array ? "Index = 0" : "", 240)}}
               {{(array ? Control("Index = 1", 720) : "")}}
               Begin VB.TextBox Text1
                  Height = 375
                  Left = 240
                  Top = 1920
                  Width = 1200
               End
            End
            Attribute VB_Name = "Form1"
            {{formCode}}
            """;
        var values = await ContainerRuntimeHarness.RunSubMain(form.ReplaceLineEndings("\r\n"), $$"""
            Sub Main()
                Dim F As Form1
                Set F = New Form1
                {{code}}
                Unload F
            End Sub
            {{moduleCode}}
            """.ReplaceLineEndings("\r\n"));
        return values.ConvertAll(value => value.Value);
    }
}
