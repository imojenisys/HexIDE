using System.Reflection;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Desktop.Server;
using HexIDE.Forms.ViewModels;
using HexIDE.IDE;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.Tests.Infrastructure;

namespace HexIDE.Integration.Tests.Views;

public class LocalDeclarationRunFaultTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    public static TheoryData<string, string, string, bool> Faults()
    {
        var cases = new TheoryData<string, string, string, bool>();
        foreach (var (body, message) in new[]
        {
            ("Dim a As Nowhere", "User-defined type not defined: Nowhere"),
            ("Const A = B + 1\nConst B = 2", "Constant expression required"),
            ("Dim a(5 To 1) As Integer", "Range has no values"),
            ("Static a As Nowhere", "User-defined type not defined: Nowhere"),
            ("Dim a(3) As Byte\nReDim a(10)", "Array already dimensioned")
        })
        foreach (var site in new[] { "Main", "Inner", "Form_Load" })
            cases.Add(body, message, site, true);
        return cases;
    }

    // See vb6-fidelity-oracle/a-compile-error-met-while-a-program-runs.md, #8233's IDE and /make rows, and #894 for the forward Const.
    [AvaloniaTheory]
    [MemberData(nameof(Faults))]
    [InlineData("Dim a As Nowhere", "User-defined type not defined: Nowhere", "Main", false)]
    public async Task F5_reports_the_faults_own_location(string body, string message, string procedure, bool loaded)
    {
        await using var owned = new RealComposition();
        var c = owned.Composition;
        var root = c.Root;
        c.LocalizationService.Apply("en");
        var formEvent = procedure == "Form_Load";
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = !formEvent };
        var module = formEvent ? "Form1" : procedure == "Main" ? "Module1" : "Module2";
        var redim = message == "Array already dimensioned";
        var code = $"Sub {procedure}()\nDebug.Print 2\n{body}\nEnd Sub\n";
        // The form's designer header and the module's Attribute both count in the code window.
        var line = (redim ? 4 : 3) + (formEvent ? 5 : 1);
        if (formEvent)
        {
            var header = "VERSION 5.00\r\nBegin VB.Form Form1\r\n   Caption = \"LocalDeclarationRunFaultTests\"\r\nEnd\r\nAttribute VB_Name = \"Form1\"\r\n";
            project.AddForm(new FormDeserializer().Deserialize(project,
                header + code.ReplaceLineEndings("\r\n"), new NullSink())!);
        }
        else
        {
            var faulty = new ModuleDefinition(project, module, ModuleKind.StandardModule);
            faulty.UpdateCode(code);
            project.AddModule(faulty);
            if (procedure == "Inner")
            {
                var startup = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
                startup.UpdateCode("Sub Main()\nModule2.Inner\nEnd Sub\n");
                project.AddModule(startup);
            }
        }
        if (loaded)
            c.ProjectManager.AddProject(project);
        else
            c.ProjectManager.StartupProject = project;

        using var context = new IdeContext(c.ProjectManager, c.DocumentDockService, c.LspClient, c.EditorService,
            c.ProjectRunnerService, null!, null!, null!, null!, null!, root, null!, null!, null!, null!, null!, null!,
            c.LocalizationService, null!);
        var view = new MainView { DataContext = root, Focusable = true };
        var window = new Window { Content = view, Width = 1000, Height = 700 };
        var desktop = Substitute.For<IClassicDesktopStyleApplicationLifetime>();
        desktop.MainWindow.Returns(window);
        desktop.Windows.Returns([window]);
        var app = Application.Current!;
        var lifetime = typeof(Application).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(IApplicationLifetime));
        var previousLifetime = lifetime.GetValue(app);
        var locator = new ViewLocator();
        app.DataTemplates.Add(locator);
        try
        {
            lifetime.SetValue(app, desktop);
            window.Show();
            view.Focus().Should().BeTrue();
            window.KeyPress(Key.F5, RawInputModifiers.None, PhysicalKey.F5, null);
            window.KeyRelease(Key.F5, RawInputModifiers.None, PhysicalKey.F5, null);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            var result = await new HexIdeTools(context).GetLastRuntimeErrorAsync(TestContext.Current.CancellationToken);
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(result, ReplyJson.Options));
            using var assertions = new AwesomeAssertions.Execution.AssertionScope();
            var dialog = window.OwnedWindows.Select(w => w.DataContext).OfType<RuntimeErrorViewModel>().Should().ContainSingle().Which;
            dialog.ErrorText.Should().Contain(message);
            result.Module.Should().Be(module);
            result.Line.Should().Be(line);
            if (!redim)
            {
                (json.RootElement.TryGetProperty("procedure", out var name) ? name.GetString() : null).Should().Be(procedure);
                var editor = root.ActiveCodeDocument;
                if (loaded)
                {
                    (editor?.Identity.Name).Should().Be(module);
                    (editor?.Document.GetLineByOffset(editor.CaretOffset).LineNumber).Should().Be(line);
                }
                else
                {
                    editor.Should().BeNull();
                    dialog.ErrorText.Should().Contain($"in {module}.{procedure}, line {line}");
                }
            }
        }
        finally
        {
            if (c.ProjectRunnerService.IsRunning)
                c.ProjectRunnerService.EndProject();
            foreach (var dialog in window.OwnedWindows.ToArray()) dialog.Close();
            window.Close();
            app.DataTemplates.Remove(locator);
            lifetime.SetValue(app, previousLifetime);
            c.ProjectManager.UnloadAllProjects();
            c.ProjectManager.StartupProject = null;
        }
    }
}
