using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Tests;

public sealed class ProjectMemberLineOrderTests : IDisposable
{
    private const string FormLine = "Form=Form1.frm\r\n";
    private const string ModuleLine = "Module=First; code\\First.bas\r\n";
    private const string RelatedLine = "RelatedDoc=docs\\notes.txt\r\n";
    private const string Original = "Type=Exe\r\n" + FormLine + ModuleLine + RelatedLine
        + "IconForm=\"Form1\"\r\nStartup=\"(None)\"\r\nHelpFile=\"\"\r\nTitle=\"Probe\"\r\n"
        + "ExeName32=\"Probe.exe\"\r\nCommand32=\"\"\r\nName=\"Probe\"\r\nHelpContextID=\"0\"\r\n"
        + "Description=\"Ordering probe\"\r\nCompatibleMode=\"0\"\r\n";
    private const string ObjectLine = "Object={6B7E6392-850A-101B-AFC0-4210102A8DA7}#1.3#0; COMCTL32.OCX";
    private const string ReferenceLine = @"Reference=*\G{00020430-0000-0000-C000-000000000046}#2.0#0##OLE Automation";

    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("hexide-vbp-order-");

    public void Dispose() => directory.Delete(recursive: true);

    private string PathOf(string path) => Path.Join(directory.FullName, path);

    private async Task<ProjectDefinition> Load(string text)
    {
        Directory.CreateDirectory(PathOf("code"));
        Directory.CreateDirectory(PathOf("docs"));
        File.WriteAllText(PathOf("Form1.frm"), "VERSION 5.00\r\nBegin VB.Form Form1\r\nEnd\r\nAttribute VB_Name = \"Form1\"\r\n");
        File.WriteAllText(PathOf("code/First.bas"), "Attribute VB_Name = \"First\"\r\n");
        File.WriteAllText(PathOf("code/Last.bas"), "Attribute VB_Name = \"Last\"\r\n");
        File.WriteAllText(PathOf("docs/notes.txt"), "Notes");
        File.WriteAllText(PathOf("Probe.vbp"), text);
        return (await new ProjectLoader().LoadAsync(PathOf("Probe.vbp"), new NullSink())).Project;
    }

    private string Save(ProjectDefinition project) => new ProjectSerializer().Serialize(project, PathOf("Probe.vbp"));

    private void AddModule(ProjectDefinition project, string name) =>
        project.AddModule(new ModuleDefinition(project, name, ModuleKind.StandardModule) { AbsolutePath = PathOf(name + ".bas") });

    // The add and remove examples in #8470. The new member's placement when there is no same-kind line
    // remains the default writer's, so replacing the only module puts the new one after Form.
    [Theory]
    [InlineData(false, true, "Module=First; code\\First.bas\r\nModule=NewModule; NewModule.bas\r\n")]
    [InlineData(true, false, "")]
    [InlineData(true, true, "Module=NewModule; NewModule.bas\r\n")]
    public async Task Editing_module_membership_only_changes_the_member_lines(bool remove, bool add, string modules)
    {
        var project = await Load(Original);
        if (remove)
            project.DeleteModule(project.Modules.Single());
        if (add)
            AddModule(project, "NewModule");

        Save(project).Should().Be(Original.Replace(ModuleLine, modules));
    }

    [Fact]
    public async Task Adding_several_members_keeps_the_other_lines_in_read_order()
    {
        var original = Original.Replace("Startup=\"(None)\"", "Startup=\"Form1\"");
        var project = await Load(original);
        project.AddForm(new FormDefinition(project, FormComponentClass.Instance, "Form2") { AbsolutePath = PathOf("Form2.frm") });
        AddModule(project, "Extra");
        AddModule(project, "Another");

        Save(project).Should().Be(original
            .Replace(FormLine, FormLine + "Form=Form2.frm\r\n")
            .Replace(ModuleLine, ModuleLine + "Module=Extra; Extra.bas\r\nModule=Another; Another.bas\r\n"));
    }

    [Fact]
    public async Task Removing_all_forms_and_modules_keeps_the_kept_lines_in_order()
    {
        var project = await Load(Original);
        project.DeleteForm(project.Forms.Single());
        project.DeleteModule(project.Modules.Single());

        Save(project).Should().Be(Original.Replace(FormLine + ModuleLine, ""));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_surviving_module_keeps_its_own_slot_after_the_first_is_removed(bool replace)
    {
        const string last = "Module=Last; code\\Last.bas\r\n";
        var original = Original.Replace(ModuleLine, ModuleLine + ObjectLine + "\r\n" + last);
        var project = await Load(original);
        project.DeleteModule(project.Modules[0]);
        if (replace)
            AddModule(project, "Extra");

        var expected = original.Replace(ModuleLine, "");
        if (replace)
            expected = expected.Replace(last, last + "Module=Extra; Extra.bas\r\n");
        Save(project).Should().Be(expected);
    }

    // #855 measured a renamed form remaining before Reference. An unrelated save keeps its read order (#2274).
    [Fact]
    public async Task Renaming_a_form_keeps_its_line_before_the_reference()
    {
        var original = Original.Replace(FormLine, FormLine + ReferenceLine + "\r\n");
        var project = await Load(original);
        project.Forms.Single().AbsolutePath = PathOf("Renamed.frm");

        Save(project).Should().Be(original.Replace(FormLine, "Form=Renamed.frm\r\n"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Adding_a_reference_or_component_keeps_other_lines_in_place(bool component)
    {
        var original = Original.Replace(FormLine, FormLine + ReferenceLine + "\r\n");
        var project = await Load(original);
        if (component)
            project.AddObjectLine(ObjectLine);
        else
            project.AddReference(new VbReference("{11111111-0000-0000-0000-000000000001}", "1.0", 0, "", "Extra library"));

        var expected = component
            ? original.Replace(FormLine, FormLine + ObjectLine + "\r\n")
            : original.Replace(ReferenceLine + "\r\n", ReferenceLine + "\r\n"
                + @"Reference=*\G{11111111-0000-0000-0000-000000000001}#1.0#0##Extra library" + "\r\n");
        Save(project).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n")]
    public async Task An_unedited_file_keeps_duplicate_lines_blank_lines_and_its_final_terminator(string terminator)
    {
        var original = "Type=Exe\r\nName=\"Earlier\"\r\n\r\n" + FormLine + ObjectLine + "\r\n" + ModuleLine
            + ReferenceLine + "\r\nStartup=\"(None)\"\r\n" + ReferenceLine + "\r\n\r\nName=\"Probe\"" + terminator;
        var project = await Load(original);
        project.Name.Should().Be("Probe");

        Save(project).Should().Be(original);
    }

    [Fact]
    public async Task An_unedited_file_keeps_the_spacing_before_its_extension_section()
    {
        var original = Original.Replace("CompatibleMode=\"0\"\r\n", "CompatibleMode=\"0\"  \r\n")
            + "\r\n\r\n[Other]\r\nKept=value  ";

        Save(await Load(original)).Should().Be(original);
    }

    [Fact]
    public async Task An_unedited_file_keeps_its_unterminated_final_library_reference()
    {
        const string original = Original + ReferenceLine;

        Save(await Load(original)).Should().Be(original);
    }

    [Fact]
    public async Task An_unreadable_final_reference_still_gets_a_terminator()
    {
        const string original = Original + ReferenceLine + "\r\nReference=#unexpected-format";

        Save(await Load(original)).Should().Be(original + "\r\n");
    }

    [Fact]
    public async Task An_unterminated_final_item_still_gets_its_required_terminator()
    {
        var original = Original.Replace(ModuleLine, "") + ModuleLine.TrimEnd('\r', '\n');

        Save(await Load(original)).Should().Be(original + "\r\n");
    }

    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string error) { }
    }
}
