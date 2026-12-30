using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.Interpreter;
using static HexIDE.Runtime.Integration.Tests.Views.MembersOfEveryControlTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code, #9192. The control's Object has its own identity and answers only for the control's members.
public class OcxObjectTests
{
    public static IEnumerable<TheoryDataRow<string, string, bool>> Controls()
    {
        foreach (var (name, member) in new[]
        {
            ("SSTab", "Tab"), ("MSFlexGrid", "Rows"), ("RichTextBox", "Text"), ("CommonDialog", "Filter"),
            ("MaskEdBox", "Text"), ("DTPicker", "Value"), ("MonthView", "Value"), ("UpDown", "Value"),
            ("FlatScrollBar", "Value"), ("Animation", "AutoPlay"), ("Slider", "Value"), ("ProgressBar", "Value"),
            ("TreeView", "Nodes.Count"), ("ListView", "ListItems.Count"), ("Toolbar", "Buttons.Count"),
            ("StatusBar", "Panels.Count"), ("TabStrip", "Tabs.Count"), ("ImageList", "ListImages.Count"),
        })
        foreach (var late in new[] { false, true })
            yield return new(name, member, late);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Controls))]
    public async Task The_same_object_by_name_or_through_an_Object(string name, string member, bool late)
    {
        var x = "Form1.x" + name;
        (await Run(name, $"""
            Dim o As Object, p As Object, c As Control
            Set o = {x}
            Set p = {(late ? "o" : x)}.Object
            Set c = o
            Debug.Print TypeName(p) & (p Is o) & (o Is p) & (p Is Nothing)
            Debug.Print (p Is {x}.Object) & (p Is c.Object) & (p Is o.Object)
            Debug.Print IsObject(p) & (VarType(p) = VarType({x})) & (p.{member} = o.{member})
            Err.Clear
            r = p.Tag
            Debug.Print CStr(Err.Number)
            """)).Should().Equal(name + "FalseFalseFalse", "TrueTrueTrue", "TrueTrueTrue", "438");
    }

    [AvaloniaTheory]
    [InlineData("Slider")]
    [InlineData("ListView")]
    public async Task Object_identity_and_what_can_hold_it(string name)
    {
        var x = "Form1.x" + name;
        (await LibraryTypeNameTests.Run(FormWith(name, []), $"""
            Private Sub TakeObject(p As Object)
                Debug.Print p Is {x}.Object
            End Sub
            Private Sub TakeClass(p As {name})
                Debug.Print "entered class"
            End Sub
            Private Sub TakeControl(p As Control)
                Debug.Print "entered Control"
            End Sub
            Sub Main()
                Dim l As {name}, c As Control, v As Variant, col As New Collection, o As Object
                Load Form1
                Set l = {x}: Set c = l: Set o = c
                Set v = {x}.Object
                col.Add {x}.Object
                Debug.Print ({x}.Object Is {x}) & ({x} Is {x}.Object) & (o Is {x}.Object)
                Debug.Print ({x}.Object Is {x}.Object) & (v Is col(1)) & (col(1) Is {x}.Object)
                Debug.Print (TypeOf {x}.Object Is {name}) & (TypeOf {x}.Object Is Control) & (TypeOf {x}.Object Is Object)
                Debug.Print (Form1.Controls("x{name}").Object Is v)
                For Each c In Form1.Controls
                    Debug.Print c.Object Is v
                Next
                TakeObject {x}.Object
                Set c = l
                On Error Resume Next
                Set l = {x}.Object
                Debug.Print Err.Number & (l Is o): Err.Clear
                Set c = {x}.Object
                Debug.Print Err.Number & (c Is o): Err.Clear
                TakeClass {x}.Object
                Debug.Print CStr(Err.Number): Err.Clear
                TakeControl {x}.Object
                Debug.Print CStr(Err.Number): Err.Clear
                Set {x}.Object = Nothing
                Debug.Print CStr(Err.Number): Err.Clear
                Set o.Object = Nothing
                Debug.Print Err.Number & " " & Err.Description
                Unload Form1
            End Sub
            """)).Should().Equal("FalseFalseFalse", "TrueTrueTrue", "FalseFalseTrue", "True", "True", "True",
                "13True", "13True", "13", "13", "438", "383 'Object' property is read-only");
    }

    [AvaloniaTheory]
    [InlineData("Slider")]
    [InlineData("ListView")]
    public async Task No_form_members_even_to_write_or_call(string name)
    {
        var properties = "Name Tag Parent Object Index Left Top Width Height Visible TabIndex TabStop DragMode DragIcon WhatsThisHelpID ToolTipText Container HelpContextID CausesValidation DataBindings Align Negotiate DataSource DataField DataMember DataFormat".Split(' ');
        var statements = properties.SelectMany(p => new[] { $"r = o.{p}", $"o.{p} = 1" })
            .Concat(["Set o.Container = Nothing", "o.Move 1, 2", "Call o.ZOrder(0)", "o.SetFocus", "o.Drag 0", "o.ShowWhatsThis"]).ToList();
        (await Run(name, $"Dim o As Object\nSet o = Form1.x{name}.Object\n" + string.Concat(statements.Select(s =>
            $"Err.Clear\n{s}\nDebug.Print \"{s} \" & Err.Number\n")))).Should().Equal(statements.Select(s => s + " 438"));
    }

    [AvaloniaTheory]
    [InlineData("xSlider.Object.Value = 4", 4)]
    [InlineData("xSlider.Object = 4", 4)]
    [InlineData("Set o = xSlider.Object: o.Value = 4", 4)]
    [InlineData("Set o = xSlider.Object: o = 4", 4)]
    [InlineData("With xSlider.Object\n.Value = 3\nEnd With", 3)]
    public async Task A_store_reaches_the_slider_and_raises_Change(string store, int expected)
    {
        var (root, _, context, environment) = ContainerRuntimeHarness.Spawn(FormWith("Slider", []));
        var recorder = new ContainerRuntimeHarness.RecordingRoot { Child = root };
        (await ContainerRuntimeHarness.Run(context, environment, $"Dim o As Object\n{store}\nDebug.Print xSlider.Value"))
            .Should().Equal(new Vb6Value((long)expected));
        recorder.Calls.Select(c => c.Name).Should().Equal("xSlider_Change");
    }

    // The slider oracle, in-box-controls-the-slider.md, measures DoClick and the Null store below (#1091).
    [AvaloniaFact]
    public async Task Both_call_forms_reach_the_slider()
    {
        var (root, _, context, environment) = ContainerRuntimeHarness.Spawn(FormWith("Slider", []));
        var recorder = new ContainerRuntimeHarness.RecordingRoot { Child = root };
        await ContainerRuntimeHarness.Run(context, environment, """
            xSlider.Object.DoClick
            Call xSlider.Object.DoClick()
            """);
        recorder.Calls.Select(c => c.Name).Should().Equal("xSlider_Click", "xSlider_Click");
    }

    [AvaloniaFact]
    public async Task Each_element_has_its_own_object_and_Change_index() =>
        (await LibraryTypeNameTests.Run(FormWith("Slider", ["      Index = 0"]) + """
            Private Sub xSlider_Change(Index As Integer)
                Debug.Print "change " & Index
            End Sub
            """, """
            Sub Main()
                Load Form1
                Load Form1.xSlider(1)
                Form1.xSlider(1).Object.Value = 2
                Debug.Print (Form1.xSlider(0).Object Is Form1.xSlider(1).Object)
                Debug.Print Form1.xSlider(0).Value & " " & Form1.xSlider(1).Value
                Unload Form1
            End Sub
            """)).Should().Equal("change 1", "False", "0 2");

    [AvaloniaFact]
    public async Task The_slider_default_and_late_bound_errors() =>
        (await Run("Slider", """
            r = Form1.xSlider.Object
            Debug.Print r & " " & (Form1.xSlider.Object + 1)
            Form1.xSlider.Object.Value = Null
            Debug.Print CStr(Err.Number): Err.Clear
            Set r = CallByName(Form1.xSlider, "Object", VbGet)
            Debug.Print r Is Form1.xSlider.Object
            Form1.xSlider.Value = 4
            Debug.Print CStr(CallByName(Form1.xSlider.Object, "Value", VbGet))
            r = CallByName(Form1.xSlider.Object, "Tag", VbGet)
            Debug.Print CStr(Err.Number)
            """)).Should().Equal("0 1", "13", "True", "4", "438");

    [AvaloniaFact]
    public async Task Unmeasured_CallByName_stores_refuse_by_name()
    {
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(FormWith("Slider", []));
        var store = () => ContainerRuntimeHarness.Run(context, environment, """CallByName xSlider.Object, "Value", VbLet, 4""");
        await store.Should().ThrowAsync<NotImplementedException>().WithMessage("CallByName on this control is not implemented (#7723)");
    }

    [AvaloniaFact]
    public async Task ListItems_are_the_same_and_the_list_has_no_default() =>
        (await Run("ListView", """
            Form1.xListView.Object.ListItems.Add , , "one"
            Debug.Print CStr(Form1.xListView.ListItems.Count)
            Debug.Print Form1.xListView.Object.ListItems(1).Text
            r = Form1.xListView.Object
            Debug.Print CStr(Err.Number): Err.Clear
            r = Form1.xListView.Object + 1
            Debug.Print CStr(Err.Number)
            """)).Should().Equal("1", "one", "438", "438");

    [AvaloniaTheory]
    [InlineData("ProgressBar")]
    [InlineData("FlatScrollBar")]
    [InlineData("UpDown")]
    [InlineData("Slider")]
    public async Task Value_is_shared_both_ways(string name) =>
        (await Run(name, $"""
            Form1.x{name}.Object.Value = 1
            Debug.Print CStr(Form1.x{name}.Value)
            Form1.x{name}.Value = 0
            Debug.Print CStr(Form1.x{name}.Object.Value)
            """)).Should().Equal("1", "0");

    // in-box-controls-the-progressbar.md and in-box-controls-the-msflexgrid.md measure these defaults.
    [AvaloniaTheory]
    [InlineData("ProgressBar", "Value", "1", "Single 1")]
    [InlineData("MSFlexGrid", "Text", "\"via default\"", "String via default")]
    public async Task The_default_reads_the_current_property(string name, string property, string assigned, string expected) =>
        (await Run(name, $"""
            Form1.x{name}.{property} = {assigned}
            r = Form1.x{name}.Object
            Debug.Print T(r)
            """)).Should().Equal(expected);

    [AvaloniaFact]
    public async Task A_dialog_has_a_filter_and_a_write_only_default() =>
        (await Run("CommonDialog", """
            Form1.xCommonDialog.Object.Filter = "a|*.a"
            Debug.Print Form1.xCommonDialog.Filter
            r = Form1.xCommonDialog.Object
            Debug.Print CStr(Err.Number)
            """)).Should().Equal("a|*.a", "394");

    [AvaloniaFact]
    public async Task A_rich_text_box_gives_its_RTF() =>
        (await Run("RichTextBox", """
            Form1.xRichTextBox.Object.Text = "x"
            Debug.Print Form1.xRichTextBox.Text
            r = Form1.xRichTextBox.Object
            Debug.Print r = Form1.xRichTextBox.TextRTF
            """)).Should().Equal("x", "True");

    [AvaloniaFact]
    public async Task A_picker_gives_its_date() =>
        (await Run("DTPicker", """
            r = Form1.xDTPicker.Object
            Debug.Print TypeName(r) & (r = Form1.xDTPicker.Value)
            """)).Should().Equal("DateTrue");

    [AvaloniaFact]
    public async Task Toolbar_has_its_own_HelpContextID() =>
        (await Run("Toolbar", """
            Form1.xToolbar.Object.HelpContextID = 5
            Debug.Print CStr(Form1.xToolbar.HelpContextID)
            """)).Should().Equal("5");

    [AvaloniaTheory]
    [InlineData("MSFlexGrid", "DataSource", "MSFlexGrid.DataSource is not implemented (#1099)")]
    [InlineData("Slider", "hWnd", "Slider hWnd is not implemented (#1091).")]
    public async Task An_unimplemented_member_keeps_its_refusal(string name, string member, string refusal)
    {
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(FormWith(name, []));
        var read = () => ContainerRuntimeHarness.Run(context, environment, $"Debug.Print x{name}.Object.{member}");
        await read.Should().ThrowAsync<NotImplementedException>().WithMessage(refusal);
    }

    [AvaloniaTheory]
    [InlineData("ListView", "SmallIcons")]
    [InlineData("Toolbar", "ImageList")]
    [InlineData("TreeView", "ImageList")]
    public async Task A_populated_ImageList_binds_through_Object(string name, string property)
    {
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(FormWith(name, []));
        var images = ToolbarImageListTests.Images();
        context.AllocVariable(environment, "images", new Vb6Value((Control)images));
        (await ContainerRuntimeHarness.Run(context, environment, $"""
            Set x{name}.{property} = images.Object
            Debug.Print x{name}.{property}.ListImages.Count
            """)).Should().Equal(new Vb6Value(images.Images.Count));
    }

    [AvaloniaFact]
    public async Task An_intrinsic_control_still_has_no_Object() =>
        (await Run("TextBox", "Dim o As Object: Set o = Form1.xTextBox\nr = o.Object\nDebug.Print CStr(Err.Number)")).Should().Equal("438");
}
