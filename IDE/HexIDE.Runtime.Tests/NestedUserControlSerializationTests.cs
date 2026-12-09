using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HexIDE.IDE;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.Tests.Infrastructure;

namespace HexIDE.Runtime.Tests;

public sealed class NestedUserControlSerializationTests : IDisposable
{
    private readonly string dir = ResolvedTemp.CreateDirectory("hexide-nested-uc-");

    public void Dispose() => Directory.Delete(dir, recursive: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_measured_nested_project_round_trips_byte_for_byte(bool innerFirst)
    {
        var path = NestedUserControlProject.WritePair(dir, innerFirst);
        var project = await Load(path);

        AssertSaveBytes(project, path);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_cycle_keeps_its_back_edge_carried_on_open_and_reread(bool mutual)
    {
        NestedUserControlProject.Write(dir, "A.ctl", NestedUserControlProject.Control("A",
            mutual ? NestedUserControlProject.Placed("B", "B1") : NestedUserControlProject.Placed("A", "A1")));
        if (mutual)
            NestedUserControlProject.Write(dir, "B.ctl", NestedUserControlProject.Control("B", NestedUserControlProject.Placed("A", "A1")));
        var path = NestedUserControlProject.WriteProject(dir, "A", mutual ? ["A", "B"] : ["A"]);
        var project = await Load(path);
        var blocked = project.Modules.Single(m => m.Name == (mutual ? "B" : "A"));

        blocked.FormPart!.UnknownChildSubtreeTexts.Should().ContainSingle().Which.Should().Contain("Begin p6584.A A1");
        AssertSaveBytes(project, path);

        var fresh = new Vb6ProjectFileFormat().ReadDesignerPart(project, File.ReadAllText(blocked.AbsolutePath!),
            null, Substitute.For<IDeserializeErrorSink>());
        fresh!.UnknownChildSubtreeTexts.Should().ContainSingle().Which.Should().Contain("Begin p6584.A A1");
    }

    [Fact]
    public async Task Three_levels_load_the_final_inner_definition_and_round_trip()
    {
        NestedUserControlProject.Write(dir, "A.ctl", NestedUserControlProject.Control("A", NestedUserControlProject.Placed("B", "B1")));
        NestedUserControlProject.Write(dir, "B.ctl", NestedUserControlProject.Control("B", NestedUserControlProject.Placed("C", "C1")));
        NestedUserControlProject.Write(dir, "C.ctl", NestedUserControlProject.Control("C"));
        var path = NestedUserControlProject.WriteProject(dir, "A", ["A", "B", "C"]);
        var project = await Load(path);

        var b = project.Modules.Single(m => m.Name == "B").FormPart!;
        b.Components.Should().Contain(c => c.BaseClass is UserControlComponentClass && c.BaseClass.VBTypeName == "p6584.C");
        var a = project.Modules.Single(m => m.Name == "A").FormPart!;
        var placed = a.Components.Select(c => c.BaseClass).OfType<UserControlComponentClass>().Should().ContainSingle().Which;
        placed.VBTypeName.Should().Be("p6584.B");
        placed.ContainsDefinition("p6584.C", null).Should().BeTrue();
        AssertSaveBytes(project, path);
    }

    private static async Task<ProjectDefinition> Load(string path) =>
        (await new ProjectLoader().LoadAsync(path, Substitute.For<IDeserializeErrorSink>())).Project;

    private static void AssertSaveBytes(ProjectDefinition project, string path)
    {
        var format = new Vb6ProjectFileFormat();
        AssertBytes(path, format.RenderProject(project, path), project.TextEncoding);
        foreach (var module in project.Modules)
            AssertBytes(module.AbsolutePath!, format.RenderModule(module, Path.GetFileName(module.AbsolutePath)!).Text, module.TextEncoding);
        var form = project.Forms.Single();
        AssertBytes(form.AbsolutePath!, format.RenderForm(form, Path.GetFileName(form.AbsolutePath)!).Text, form.TextEncoding);
    }

    private static void AssertBytes(string path, string text, Vb6TextEncoding encoding) =>
        Vb6TextFile.EncodeDocument(path, text, encoding).Should().Equal(File.ReadAllBytes(path), Path.GetFileName(path));
}
