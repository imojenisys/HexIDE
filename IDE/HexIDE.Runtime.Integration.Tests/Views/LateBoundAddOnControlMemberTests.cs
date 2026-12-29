using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9231, VB6 SP6 native and p-code: docs/vb6-fidelity-oracle/the-names-an-add-on-control-has-and-every-other-is-438.md.
public class LateBoundAddOnControlMemberTests
{
    private static readonly string[] Probed =
    [
        "SSTab", "CommonDialog", "DTPicker", "MonthView", "UpDown", "FlatScrollBar", "Animation", "Slider",
        "ProgressBar", "ListView", "Toolbar", "StatusBar", "TabStrip", "MSFlexGrid", "RichTextBox", "TreeView", "ImageList",
    ];

    private static (ModuleExecutionContext, ExecutionEnvironment) Spawn(string type)
    {
        var ctx = new ModuleExecutionContext();
        var env = new ExecutionEnvironment();
        // An ImageCombo's model runs, though its form still refuses at F5 (#1092).
        if (type == "ImageCombo")
        {
            var combo = new VBImageCombo(new EventPump(), () => Task.CompletedTask);
            ctx.AllocNamedControl(env, "xImageCombo", new Vb6Value((Control)combo));
        }
        else
        {
            var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"),
                MembersOfEveryControlTests.FormWith(type, []), Substitute.For<IDeserializeErrorSink>())!;
            VBLoader.SpawnComponents(form, ctx, env, Substitute.For<IBasicStandardLibrary>());
        }
        return (ctx, env);
    }

    private static Task<List<Vb6Value>> Run(string type, string code)
    {
        var (ctx, env) = Spawn(type);
        return ContainerRuntimeHarness.Run(ctx, env, code, appInfo: new AppInfo(ControlLibraries: ControlLibraries.Registered));
    }

    public static IEnumerable<object[]> MissingNames() =>
        from type in Probed
        from declaration in new[] { "Object", "Control", "Variant" }
        from statement in new[] { "v = o.Nonsense", "v = o.Nonsense(1)", "o.Nonsense", "o.Nonsense 1", "o.Nonsense = 1" }
        select new object[] { type, declaration, statement };

    [AvaloniaTheory]
    [MemberData(nameof(MissingNames))]
    public async Task Nonsense_is_438_in_all_five_statements(string type, string declaration, string statement)
    {
        var printed = await Run(type, $"Dim o As {declaration}, v\nSet o = x{type}\nOn Error Resume Next\n{statement}\nDebug.Print Err.Number");

        printed.Single().Value.Should().Be(438L);
    }

    // Include the names of the ordinary controls and the three that answer for themselves, and hidden members, but no events.
    private static IEnumerable<(string Type, string Name)> Inventory()
    {
        var folder = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "typelib");
        foreach (var file in Directory.GetFiles(folder, "*-members.jsonl"))
        {
            foreach (var line in File.ReadLines(file))
            {
                using var row = JsonDocument.Parse(line);
                var entry = row.RootElement;
                if (entry.GetProperty("kind").GetString() == "MEMBER")
                    yield return (entry.GetProperty("class").GetString()!, entry.GetProperty("name").GetString()!);
            }
        }
    }

    private static readonly ILookup<string, string> Members = Inventory().ToLookup(m => m.Type, m => m.Name);

    private static HashSet<string> FromForm(string type)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Name", "Index", "Tag", "Parent", "Object", "Left", "Top" };
        if (type is "ImageList" or "CommonDialog") return names;
        names.UnionWith(["Width", "Height", "Visible", "Container", "TabIndex", "ToolTipText", "WhatsThisHelpID", "DragMode", "DragIcon",
            "Move", "ZOrder", "Drag", "ShowWhatsThis"]);
        if (type is "ProgressBar" or "StatusBar" or "Toolbar")
            names.UnionWith(["Align", "Negotiate"]);
        else if (type != "FlatScrollBar")
            names.UnionWith(["TabStop", "CausesValidation", "HelpContextID", "SetFocus"]);
        if (type is "RichTextBox" or "MaskEdBox" or "DTPicker" or "MonthView" or "ImageCombo")
            names.UnionWith(["DataBindings", "DataField", "DataMember", "DataSource", "DataChanged"]);
        else if (type is "SSTab" or "MSFlexGrid" or "Slider" or "Toolbar" or "TabStrip")
            names.Add("DataBindings");
        return names;
    }

    public static TheoryData<string> Controls => new(Probed.Append("MaskEdBox").Append("ImageCombo"));

    // A name starting with an underscore is a designer key in the grammar. Putting brackets around it would ask for a different name.
    [AvaloniaTheory]
    [MemberData(nameof(Controls))]
    public void Hidden_names_and_the_names_the_form_adds_are_checked_at_dispatch(string type)
    {
        var (ctx, env) = Spawn(type);
        ctx.TryGetVariable(env, "x" + type, out var control).Should().BeTrue();
        var receiver = control.ViewedAs("Object");
        var declared = FromForm(type);
        declared.UnionWith(Members[type]);
        foreach (var name in declared.Append("[Name]"))
            VB6ControlMembers.RefuseUnlisted(receiver, name, VB6ControlMembers.Access.Read);
        foreach (var name in Members.SelectMany(list => list).Except(declared, StringComparer.OrdinalIgnoreCase).Where(n => n.StartsWith('_')))
        {
            var read = () => VB6ControlMembers.RefuseUnlisted(receiver, name, VB6ControlMembers.Access.Read);
            read.Should().Throw<VBRunTimeException>(name).Which.Error.ErrNo.Should().Be(438);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Controls))]
    public async Task A_name_off_the_controls_list_is_438(string type)
    {
        string[] statements = ["Line", "Circle", "PSet", "Print", "Scale"];
        var names = Members.SelectMany(list => list).Concat(["DataBindings", "Negotiate"])
            .Except(Members[type].Concat(FromForm(type)).Concat(statements), StringComparer.OrdinalIgnoreCase)
            .Where(name => !name.StartsWith('_')).Order(StringComparer.Ordinal).ToArray();
        names.Should().HaveCountGreaterThan(400);
        var code = $"Dim o As Object, v, r, w\nSet o = x{type}\nOn Error Resume Next\n" + string.Concat(names.Select(name =>
            $"Err.Clear: v = o.{name}: r = Err.Number\nErr.Clear: o.{name} = 1: w = Err.Number\nErr.Clear: o.{name}\n"
            + $"Debug.Print \"{name} \" & r & \" \" & w & \" \" & Err.Number\n"));

        var printed = (await Run(type, code)).Select(value => value.Value?.ToString());

        printed.Should().Equal(names.Select(name => name + " 438 438 438"));
    }

    // A TabStrip's table includes its events. They have no MEMBER row.
    [AvaloniaTheory]
    [InlineData("TabStrip", "v = o.Click")]
    [InlineData("TabStrip", "o.Click = 1")]
    [InlineData("TabStrip", "o.Click")]
    [InlineData("Slider", "Set o.Nonsense = o")]
    [InlineData("TreeView", "Set o.Nonsense(1) = o")]
    [InlineData("TreeView", "o.Nonsense(1) = 1")]
    [InlineData("MSFlexGrid", "o.Nonsense(1) = 1")]
    public async Task Event_names_Set_and_indexed_stores_raise_438(string type, string statement)
    {
        var printed = await Run(type, $"Dim o As Object, v\nSet o = x{type}\nOn Error Resume Next\n{statement}\nDebug.Print Err.Number");

        printed.Single().Value.Should().Be(438L);
    }

    [AvaloniaTheory]
    [InlineData("v = xSlider.Nonsense")]
    [InlineData("Dim s As Slider\nSet s = xSlider\nv = s.Nonsense")]
    public async Task Early_bound_a_missing_name_is_a_compile_error(string statement)
    {
        var act = () => Run("Slider", $"On Error Resume Next\nDim v\n{statement}");

        await act.Should().ThrowAsync<VBMethodOrDataMemberNotFoundException>().WithMessage("*Method or data member not found (Nonsense)");
    }

    [AvaloniaTheory]
    [InlineData("v = o.hWnd", "Slider hWnd is not implemented (#1091).")]
    [InlineData("v = CallByName(o, \"Nonsense\", VbGet)", "CallByName on this control is not implemented (#7723)")]
    public async Task A_known_gap_still_stops_the_program(string statement, string message)
    {
        var act = () => Run("Slider", $"Dim o As Object, v\nSet o = xSlider\nOn Error Resume Next\n{statement}");

        await act.Should().ThrowAsync<NotImplementedException>().WithMessage(message);
    }

    [AvaloniaTheory]
    [InlineData("ImageList")]
    [InlineData("CommonDialog")]
    public async Task Left_and_Top_are_design_time_only(string type)
    {
        var printed = await Run(type, $"""
            Dim o As Object, v
            Set o = x{type}
            On Error Resume Next
            v = o.Left
            Debug.Print Err.Number: Err.Clear
            o.Left = 1
            Debug.Print Err.Number: Err.Clear
            v = o.Top
            Debug.Print Err.Number: Err.Clear
            o.Top = 1
            Debug.Print Err.Number
            """);

        printed.Select(value => value.Value).Should().Equal(393L, 382L, 393L, 382L);
    }
}
