using System.Linq;
using Avalonia;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using HexIDE.Bookmarks;
using HexIDE.Debugging;
using HexIDE.Forms.ViewModels;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Lsp;
using HexIDE.Projects;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.VisualDesigner;

namespace HexIDE.Integration.Tests.Views;

/// <summary>
/// A control is never given a name already on its form: not a control HexIDE keeps only as preserved text, and not a
/// sibling's in another case (#854). vb6.exe compares control names without regard to case when it loads a form, and
/// a form holding two controls of one name and no Index builds without either of them (the oracle's "Two controls of
/// one name"). The designer checked only the controls it models, and mostly case-sensitively.
/// </summary>
public class ControlNameClashTests
{
    // VB.Data has no component class here, so both Data controls are kept as preserved text on the form.
    private const string DataForm = """
        VERSION 5.00
        Begin VB.Form Form1
           Caption         =   "Form1"
           Begin VB.Timer Timer1
           End
           Begin VB.Data Data2
              Caption         =   "Data2"
           End
           Begin VB.Data Data1
              Caption         =   "Data1"
           End
           Begin VB.Data Command1
              Caption         =   "Command1"
           End
           Begin VB.Data Text2
              Caption         =   "Text2"
           End
           Begin VB.TextBox Text1
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private sealed class NullSink : IDeserializeErrorSink { public void LogError(string _) { } }

    private static (FormEditViewModel vm, FormDefinition form) Designer() => Designer(DataForm);

    private static (FormEditViewModel vm, FormDefinition form) Designer(string source)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, source, new NullSink())!;
        project.AddForm(form);
        var toolbox = new ToolBoxToolViewModel(Substitute.For<IDocumentDockService>(),
            InBoxRegistry.Create(), Substitute.For<ILocalizationService>());
        var dialogs = Substitute.For<IWindowManager>();
        dialogs.MessageBox(default!).ReturnsForAnyArgs(MessageBoxResult.No);
        var vm = new FormEditViewModel(toolbox, Substitute.For<IEventBus>(), Substitute.For<IProjectService>(), null!, dialogs,
            Substitute.For<ISettingsService>(), Naming()).Initialize(form);
        return (vm, form);
    }

    [AvaloniaFact]
    public void A_repeated_name_keeps_both_controls_editable_in_the_designer()
    {
        // #8003 keeps both designer blocks so the developer can repair the names.
        var (vm, _) = Designer("""
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.CommandButton Data1
               End
               Begin VB.TextBox DATA1
               End
            End
            Attribute VB_Name = "Form1"
            """);

        var button = vm.AllComponents.Single(c => c.Name == "Data1");
        var textBox = vm.AllComponents.Single(c => c.Name == "DATA1");
        textBox.Instance.SetUntypedProperty(VBProperties.NameProperty, "Text1");
        button.Name.Should().Be("Data1");
        textBox.Name.Should().Be("Text1");
    }

    // #8099: diagnose the saved collision, then run the same form after repairing it in Properties.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Properties_can_repair_a_repeated_control_index(bool rename)
    {
        var (designer, form) = Designer("""
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.CommandButton Command1
                  Index = 0
                  Caption = "First"
               End
               Begin VB.CommandButton Command1
                  Index = 0
                  Caption = "Second"
               End
            End
            Attribute VB_Name = "Form1"
            """);
        using var closeDesigner = designer;
        var dock = Substitute.For<IDocumentDockService>();
        dock.ActiveDocument.Returns(designer);
        var properties = new PropertiesToolViewModel(dock, new EventBus(), Substitute.For<IWindowManager>(), Naming());
        var buttons = designer.Components.Where(c => c.Name == "Command1").OrderBy(c => c.Caption).ToArray();
        buttons.Select(c => c.Caption).Should().Equal("First", "Second");
        designer.SelectedComponent = buttons[1];
        var row = properties.Properties.OfType<PropertyViewModel>().Single(p => p.PropertyClass ==
            (rename ? VBProperties.NameProperty : VBProperties.DesignIndexProperty));

        var run = () => HexIDE.Runtime.VBLoader.SpawnComponents(form, new HexIDE.Runtime.Interpreter.ModuleExecutionContext(),
            new HexIDE.Runtime.Interpreter.ExecutionEnvironment());
        run.Should().Throw<HexIDE.Runtime.Interpreter.VBCompileErrorException>()
            .WithMessage("*Form1.frm*Line 8: Property Index in Command1 could not be set.");

        row.Value = rename ? "Command2" : "1";

        buttons.Select(c => c.AddressedName).Should().Equal("Command1(0)", rename ? "Command2(0)" : "Command1(1)");
        run.Should().NotThrow();
        designer.UndoStack.Undo();
        run.Should().Throw<HexIDE.Runtime.Interpreter.VBCompileErrorException>();
    }

    // #8380 reproduced the failure through PushSetPropertyCommand and Undo on main.
    [AvaloniaTheory]
    [InlineData("DATA1")]
    [InlineData("Data1")]
    public void Undo_and_redo_restore_a_repeated_name_through_the_properties_window(string original)
    {
        var (designer, form) = Designer($"""
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.CommandButton Data1
               End
               Begin VB.TextBox {original}
               End
            End
            Attribute VB_Name = "Form1"
            """);
        using var closeDesigner = designer;
        var bus = new EventBus();
        using var editor = new CodeEditorViewModel(
            Substitute.For<IWindowManager>(), Substitute.For<IEditorService>(), Substitute.For<IProjectService>(),
            bus, Substitute.For<ILspClient>(), Substitute.For<ISettingsService>(), Substitute.For<IStatusBarService>(),
            Substitute.For<IBookmarkService>(), Substitute.For<IBreakpointService>(), Substitute.For<IDebugController>(),
            Substitute.For<IRunScope>(), Naming()).Initialize(form);
        var dock = Substitute.For<IDocumentDockService>();
        dock.ActiveDocument.Returns(designer);
        var properties = new PropertiesToolViewModel(dock, bus, Substitute.For<IWindowManager>(), Naming());
        var button = designer.Components.Single(c => c.Instance.BaseClass == CommandButtonComponentClass.Instance);
        var textBox = designer.Components.Single(c => c.Instance.BaseClass == TextBoxComponentClass.Instance);
        designer.SelectedComponent = textBox;
        var row = properties.Properties.OfType<PropertyViewModel>().Single(p => p.PropertyClass == VBProperties.NameProperty);

        row.Value = "Text1";
        CheckName("Text1");
        editor.SelectedObject = "Text1";
        editor.ProcedureNames.Should().Contain("Change");

        designer.UndoStack.Undo();
        CheckName(original);
        editor.ProcedureNames.Should().NotContain("Change");
        designer.CanUndo.Should().BeFalse();
        designer.CanRedo.Should().BeTrue();

        designer.UndoStack.Redo();
        CheckName("Text1");
        editor.SelectedObject = "Text1";
        editor.ProcedureNames.Should().Contain("Change");

        designer.UndoStack.Undo();
        CheckName(original);

        void CheckName(string expected)
        {
            textBox.Name.Should().Be(expected);
            row.Value.Should().Be(expected);
            properties.ComponentsProxy!.Select(c => c.AddressedName).Should().Contain(expected);
            button.Name.Should().Be("Data1");
            PropertyText.ArrayIndexOf(textBox.Instance).Should().BeNull();
            if (expected == "Text1")
                editor.ObjectNames.Should().Contain("Text1");
            else
                editor.ObjectNames.Should().Contain("Data1").And.NotContain("Text1");
        }
    }

    private static ComponentInstance Named(FormDefinition form, string name) =>
        form.Components.Single(c => c.GetPropertyOrDefault(VBProperties.NameProperty) == name);

    [AvaloniaTheory]
    [InlineData("Data1")]
    [InlineData("data1")]
    [InlineData("DATA2")]
    public void A_control_may_not_take_a_preserved_controls_name_in_any_case(string proposed)
    {
        var (_, form) = Designer();
        var text1 = Named(form, "Text1");

        var rename = () => text1.SetUntypedProperty(VBProperties.NameProperty, proposed);

        rename.Should().Throw<DataValidationException>().WithMessage("Name must be unique in form");
        text1.GetPropertyOrDefault(VBProperties.NameProperty).Should().Be("Text1");
    }

    // The refusal is a localization key now (#629); answer it with the English pack's text.
    private static ILocalizationService Naming()
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString("Str.Naming.Msg.NameNotUniqueInForm").Returns("Name must be unique in form");
        return loc;
    }

    [AvaloniaFact]
    public void A_control_may_not_take_a_siblings_name_in_another_case()
    {
        var (_, form) = Designer();
        var text1 = Named(form, "Text1");

        var rename = () => text1.SetUntypedProperty(VBProperties.NameProperty, "timer1");

        rename.Should().Throw<DataValidationException>().WithMessage("Name must be unique in form");
    }

    [AvaloniaFact]
    public void A_control_may_still_change_the_case_of_its_own_name()
    {
        var (_, form) = Designer();
        var text1 = Named(form, "Text1");

        text1.SetUntypedProperty(VBProperties.NameProperty, "TEXT1");

        text1.GetPropertyOrDefault(VBProperties.NameProperty).Should().Be("TEXT1");
    }

    [AvaloniaFact]
    public void A_control_drawn_from_the_toolbox_passes_over_a_preserved_controls_name()
    {
        var (vm, _) = Designer();

        vm.SpawnControlAt(CommandButtonComponentClass.Instance, new Rect(10, 10, 80, 25));

        vm.SelectedComponent!.Name.Should().Be("Command2", "Command1 is the preserved Data control's name");
    }

    [AvaloniaFact]
    public void A_pasted_control_passes_over_a_preserved_controls_name()
    {
        var (vm, _) = Designer();
        vm.SelectedComponent = vm.AllComponents.Single(c => c.Name == "Text1");
        vm.CopySelectedControls();

        vm.PasteControls();

        var pasted = vm.AllComponents.Last();
        pasted.Name.Should().StartWith("Text").And.NotBe("Text1").And.NotBe("Text2", "Text2 is the preserved Data control's name");
    }

    [AvaloniaFact]
    public void The_names_in_use_include_every_preserved_control_without_regard_to_case()
    {
        var (_, form) = Designer();

        var names = ComponentNaming.NamesInUse(form.Components);

        names.Should().Contain(["Form1", "Timer1", "Text1", "Data1", "Data2", "Command1", "Text2"]);
        names.Contains("DATA1").Should().BeTrue("VB6 compares control names without regard to case");
    }
}
