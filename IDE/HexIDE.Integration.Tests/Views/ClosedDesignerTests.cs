using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.VisualDesigner;
using NSubstitute;

namespace HexIDE.Integration.Tests.Views;

/// <summary>A form outlives its designer. A closed one has no more say in what happens to the form.</summary>
public class ClosedDesignerTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    private static FormDefinition Form()
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.CommandButton Command1
               End
               Begin VB.CommandButton Command2
               End
            End
            Attribute VB_Name = "Form1"
            """, new NullSink())!;
        project.AddForm(form);
        return form;
    }

    private static FormEditViewModel Open(FormDefinition form) => new FormEditViewModel(
        null!, new EventBus(), Substitute.For<IProjectService>(), null!, null!, null!, new LocalizationService()).Initialize(form);

    private static ComponentInstance Named(FormDefinition form, string name) =>
        form.Components.Single(c => c.GetPropertyOrDefault(VBProperties.NameProperty) == name);

    [AvaloniaFact]
    public void A_closed_designer_doesnt_refuse_a_name_that_is_free_by_now()
    {
        var form = Form();
        Open(form).Dispose();
        using var designer = Open(form);
        designer.SelectedComponent = designer.AllComponents.Single(c => c.Name == "Command2");
        designer.DeleteSelected();
        form.UpdateComponents(designer.AllComponents.Select(c => c.Instance).ToList());

        var renamed = () => Named(form, "Command1").SetProperty(VBProperties.NameProperty, "Command2");
        renamed.Should().NotThrow();
        designer.AllComponents.Select(c => c.Name).Should().Equal("Form1", "Command2");
    }

    [AvaloniaFact]
    public void A_form_lets_go_of_a_designer_that_was_closed()
    {
        var form = Form();
        var designer = OpenAndClose(form);
        for (var i = 0; i < 5 && designer.IsAlive; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        designer.IsAlive.Should().BeFalse();
        Named(form, "Command1").Should().NotBeNull();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenAndClose(FormDefinition form)
    {
        var designer = Open(form);
        designer.Dispose();
        return new WeakReference(designer);
    }
}
