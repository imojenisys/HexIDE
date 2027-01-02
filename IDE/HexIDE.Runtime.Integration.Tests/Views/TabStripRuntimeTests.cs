using System;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using HexIDE.IDE;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class TabStripRuntimeTests
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight = 3015
           ClientWidth = 4560
           Begin MSComctlLib.TabStrip TabStrip1
              Left = 120
              Top = 120
              Width = 5000
              Height = 3000
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private static async Task<string[]> Run(string code)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var values = await ContainerRuntimeHarness.Run(ctx, env, "On Error Resume Next\n" + code + "\n");
        return values.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? "").ToArray();
    }

    // #9282, Places: client coordinates in container units while Form_Load runs.
    [AvaloniaFact]
    public void Form_Load_can_move_a_frame_to_the_clients_measured_rectangle()
    {
        var source = AddControl(Form, """
               Begin VB.Frame Frame1
                  Width = 1000
                  Height = 1000
               End
            """);
        using var run = OptionTabStopTests.Start(source + """

            Private Sub Form_Load()
                Debug.Print TypeName(TabStrip1.ClientLeft); "|"; TypeName(TabStrip1.ClientTop); "|"; TypeName(TabStrip1.ClientWidth); "|"; TypeName(TabStrip1.ClientHeight)
                Debug.Print Round(TabStrip1.ClientLeft, 3); "|"; Round(TabStrip1.ClientTop, 3); "|"; Round(TabStrip1.ClientWidth, 3); "|"; Round(TabStrip1.ClientHeight, 3)
                Frame1.Move TabStrip1.ClientLeft, TabStrip1.ClientTop, TabStrip1.ClientWidth, TabStrip1.ClientHeight
                Debug.Print Frame1.Left; "|"; Frame1.Top; "|"; Frame1.Width; "|"; Frame1.Height
            End Sub
            """);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().HaveCount(3);
        run.Printed[0].Should().Be("Single|Single|Single|Single");
        NumbersIn(run.Printed[1]).Should().Equal(180.283f, 450.142f, 4875.024f, 2610.142f);
        NumbersIn(run.Printed[2]).Should().Equal(180f, 450f, 4875f, 2610f);
    }

    [AvaloniaTheory]
    [InlineData("pixels", 12.0189f, 30.00945f, 325.0016f, 174.00946f)]
    [InlineData("picture", 12.0189f, 30.00945f, 325.0016f, 174.00946f)]
    [InlineData("frame", 180.2835f, 450.1418f, 4875.024f, 2610.142f)]
    [InlineData("user", 12.0189f + 10, 30.00945f + 20, 325.0016f, 174.00946f)]
    [InlineData("hidden", 180.2835f, 450.1418f, 4875.024f, 2610.142f)]
    [InlineData("rounded edges", 60.09449f, 450.1418f, 4889.764f, 2610.142f)]
    [InlineData("buttons", 180.2835f, 494.9291f, 4875.024f, 2564.787f)]
    [InlineData("empty", 180.2835f, 180.2835f, 4875.024f, 2880f)]
    [InlineData("tiny", 180.2835f, 450.1418f, 44.7874f, 315.2126f)]
    public async Task Client_coordinates_follow_the_strip_and_its_container(string setup, float left, float top, float width, float height)
    {
        var source = setup switch
        {
            "pixels" => Form.Replace("ClientWidth = 4560", "ClientWidth = 4560\n   ScaleMode = 3"),
            "picture" => Form.Replace("Begin MSComctlLib.TabStrip TabStrip1",
                "Begin VB.PictureBox Picture1\n      ScaleMode = 3\n      Width = 6000\n      Height = 3200\n      Begin MSComctlLib.TabStrip TabStrip1")
                .Replace("\nEnd", "\n   End\nEnd"),
            "frame" => Form.Replace("Begin MSComctlLib.TabStrip TabStrip1",
                "ScaleMode = 3\n   Begin VB.Frame Frame1\n      Width = 6000\n      Height = 3200\n      Begin MSComctlLib.TabStrip TabStrip1")
                .Replace("\nEnd", "\n   End\nEnd"),
            "rounded edges" => Form.Replace("Left = 120", "Left = 7"),
            "tiny" => Form.Replace("Width = 5000", "Width = 75").Replace("Height = 3000", "Height = 75"),
            _ => Form,
        };
        var code = setup switch
        {
            "hidden" => "TabStrip1.Visible = False",
            "buttons" => "TabStrip1.Style = 1",
            "empty" => "TabStrip1.Tabs.Clear",
            _ => "",
        };
        if (setup == "user")
        {
            // Scale is a form operation, so use the running form's own canvas and event environment.
            using var run = OptionTabStopTests.Start(source + """

                Private Sub Form_Load()
                    Scale (10, 20)-(314, 221)
                    Debug.Print TabStrip1.ClientLeft; "|"; TabStrip1.ClientTop; "|"; TabStrip1.ClientWidth; "|"; TabStrip1.ClientHeight
                End Sub
                """);
            run.Errors.Should().BeEmpty();
            Compare(NumbersIn(run.Printed.Single()));
            return;
        }
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source.ReplaceLineEndings("\r\n"));
        var printed = await ContainerRuntimeHarness.Run(ctx, env, code + "\nDebug.Print TabStrip1.ClientLeft, TabStrip1.ClientTop, TabStrip1.ClientWidth, TabStrip1.ClientHeight");
        Compare(printed.Select(v => v.Value.Should().BeOfType<float>().Which).ToArray());

        void Compare(float[] values)
        {
            values.Should().HaveCount(4);
            values[0].Should().BeApproximately(left, .001f);
            values[1].Should().BeApproximately(top, .001f);
            values[2].Should().BeApproximately(width, .001f);
            values[3].Should().BeApproximately(height, .001f);
        }
    }

    [AvaloniaTheory]
    [InlineData("0", 0f, 12, "0")]
    [InlineData("100", 99.77953f, 12, "0")]
    [InlineData("600", 599.811f, 40, "0")]
    [InlineData("1500", 1500.095f, 100, "0")]
    [InlineData("-1", 566.9291f, 38, "380")]
    [InlineData("True", 566.9291f, 38, "380")]
    [InlineData("\"abc\"", 566.9291f, 38, "13")]
    [InlineData("Null", 566.9291f, 38, "94")]
    public async Task Minimum_width_keeps_its_Single_value_and_sets_the_measured_pixel_floor(
        string assignment, float stored, int pixels, string error)
    {
        var printed = await Run($"""
            TabStrip1.TabMinWidth = {assignment}
            Debug.Print Err.Number, TabStrip1.TabMinWidth
            Debug.Print Round(TabStrip1.Tabs(1).Width / 15)
            """);
        printed.Should().HaveCount(3);
        printed[0].Should().Be(error);
        float.Parse(printed[1], CultureInfo.InvariantCulture).Should().BeApproximately(stored, .001f);
        printed[2].Should().Be(pixels.ToString(CultureInfo.InvariantCulture));
    }

    // The oracle's default tab is at 150.2362, 150.2362, in the form's coordinates.
    [AvaloniaFact]
    public async Task Tab_places_use_the_form_origin_and_count_only_the_shown_caption()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Debug.Print TabStrip1.Tabs(1).Left, TabStrip1.Tabs(1).Top
            TabStrip1.TabMinWidth = 0
            TabStrip1.Tabs(1).Caption = "&File"
            TabStrip1.Tabs.Add , , "File"
            TabStrip1.Tabs.Add , , "&&File"
            Debug.Print TabStrip1.Tabs(1).Width = TabStrip1.Tabs(2).Width
            Debug.Print TabStrip1.Tabs(3).Width > TabStrip1.Tabs(2).Width
            """);
        values.Should().HaveCount(4);
        values[0].Value.Should().BeOfType<float>().Which.Should().BeApproximately(150.2362f, .001f);
        values[1].Value.Should().BeOfType<float>().Which.Should().BeApproximately(150.2362f, .001f);
        values.Skip(2).Select(v => v.Value).Should().Equal(true, true);
    }

    [AvaloniaFact]
    public async Task A_removed_tabs_geometry_refuses_as_its_Index_does()
    {
        var read = () => Run("""
            Dim t As Object
            Set t = TabStrip1.Tabs(1)
            TabStrip1.Tabs.Clear
            Debug.Print t.Left
            """);
        await read.Should().ThrowAsync<NotImplementedException>().WithMessage("*Reading a removed Tab*");
    }

    [AvaloniaTheory]
    [InlineData("Placement = 1")]
    [InlineData("MultiRow = True")]
    [InlineData("TabWidthStyle = 2")]
    [InlineData("TabFixedWidth = 1500")]
    [InlineData("TabFixedHeight = 1500")]
    [InlineData("TabStyle = 1")]
    public async Task Members_name_the_unsupported_layout_instead_of_returning_another_layouts_coordinates(string assignment)
    {
        var readClient = () => Run($"TabStrip1.{assignment}\nDebug.Print TabStrip1.ClientLeft");
        var readTab = () => Run($"TabStrip1.{assignment}\nDebug.Print TabStrip1.Tabs(1).Left");
        await readClient.Should().ThrowAsync<NotImplementedException>().WithMessage("*ClientLeft*drawing*");
        await readTab.Should().ThrowAsync<NotImplementedException>().WithMessage("*Tab.Left*drawing*");
    }

    private static float[] NumbersIn(string line) =>
        line.Split('|').Select(value => float.Parse(value, CultureInfo.CurrentCulture)).ToArray();

    private static string AddControl(string form, string block) =>
        form.ReplaceLineEndings("\n").Replace("\nEnd\n", "\n" + block + "\nEnd\n");

    [AvaloniaFact]
    public void Every_saved_TabStrip_opens_for_the_designer()
    {
        var directory = RepoTree.Root();
        var paths = Directory.GetFiles(Path.Join(directory,
            "corpus", "inbox-controls", "saved", "tabstrip"), "*.frm");
        paths.Should().NotBeEmpty();
        foreach (var path in paths)
        {
            var source = Vb6TextFile.ReadAllText(path);
            var project = new ProjectDefinition(VBProjectType.EXE, "P");
            var form = new FormDeserializer().Deserialize(project, source, new Sink())!;
            foreach (var instance in form.Components.Where(c => c.BaseClass is TabStripComponentClass))
            {
                var component = (TabStripComponentClass)instance.BaseClass;
                component.InstantiateForDesigner(instance).Should().BeOfType<VBTabStrip>();
            }
        }
    }

    [AvaloniaFact]
    public void An_incomplete_saved_font_is_carried_in_the_designer_and_refuses_at_run_time()
    {
        const string property = "      BeginProperty Font\n         Name = \"Arial\"\n         Size = 12\n      EndProperty";
        var source = Form.Replace("   End", property + "\n   End", StringComparison.Ordinal);
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, source, new Sink())!;
        var instance = form.Components.Single(c => c.BaseClass is TabStripComponentClass);
        TabStripComponentClass.Instance.InstantiateForDesigner(instance).Should().BeOfType<VBTabStrip>();
        Action run = () => TabStripComponentClass.Instance.Instantiate(instance);
        run.Should().Throw<NotImplementedException>();
    }

    // The measured file has both image selector types, and its ImageList comes after the strip.
    [AvaloniaFact]
    public async Task The_measured_saved_font_and_images_load_and_the_file_round_trips()
    {
        var path = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "saved", "tabstrip", "Form1.frm");
        var source = Vb6TextFile.ReadAllText(path);
        var originalCompanion = File.ReadAllBytes(Path.ChangeExtension(path, ".frx"));
        var blobs = FrxDeserializer.Read(originalCompanion, source);
        var (root, _, ctx, env) = ContainerRuntimeHarness.Spawn(source, blobs);
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Debug.Print TypeName(TabStrip1.ImageList), TabStrip1.Tabs(1).Image, TypeName(TabStrip1.Tabs(1).Image), TabStrip1.Tabs(2).Image
            """);
        values.Select(v => v.Value).Should().Equal("ImageList", 1, "Integer", "blue");
        var strip = root.GetLogicalDescendants().OfType<VBTabStrip>().Single(t => VBProps.GetName(t) == "TabStrip1");
        var font = AttachedProperties.GetFont(strip);
        font.Should().NotBeNull();
        font.GetValueOrDefault().FontFamilyName.Should().Be("Arial");
        font.GetValueOrDefault().Size.Should().Be(9.75);
        font.GetValueOrDefault().Weight.Should().Be(700);

        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source, new Sink(), blobs)!;
        var (text, companion) = new FormSerializer().Serialize(form, "Form1.frm");
        text.ReplaceLineEndings("\n").Should().Be(source.ReplaceLineEndings("\n"));
        companion.Should().Equal(originalCompanion);
    }

    [AvaloniaFact]
    public async Task A_missing_saved_ImageList_name_loads_and_reports_430_on_read()
    {
        var source = Form.Replace("Width = 5000", "Width = 5000\n      ImageList = \"ImageList1\"");
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source.ReplaceLineEndings("\r\n"));
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            On Error Resume Next
            Debug.Print TabStrip1.ImageList
            Debug.Print Err.Number
            """);
        values.Select(v => v.Value).Should().Equal(430L);
    }

    // #9167, VB6 SP6's saved strip. The control's tip is separate from a Tab's Object.ToolTipText.
    [AvaloniaFact]
    public async Task A_saved_control_tip_loads_for_editing_and_reads_back_at_run_time()
    {
        var source = Form.Replace("   End", "      _ExtentX = 8820\n      _ExtentY = 5292\n      ToolTipText = \"saved\"\n   End", StringComparison.Ordinal);
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, source, new Sink())!;
        form.CanSaveFaithfully.Should().BeTrue();
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source);
        var values = await ContainerRuntimeHarness.Run(ctx, env, "Debug.Print TabStrip1.ToolTipText");
        values.Single().Value.Should().Be("saved");
    }

    // #9167. Extender types: in-box-controls-the-progressbar.md and in-box-controls-the-toolbar.md.
    [AvaloniaFact]
    public async Task A_program_reads_the_saved_settings_even_with_both_pictures()
    {
        var source = Form.Replace("   End", """
                  CausesValidation=   0   'False
                  DragIcon        =   "Form1.frx":0000
                  DragMode        =   1  'Automatic
                  HelpContextID   =   1
                  TabStop         =   0   'False
                  ToolTipText     =   "s"
                  WhatsThisHelpID =   1
                  _ExtentX        =   8820
                  _ExtentY        =   5292
                  Enabled         =   0   'False
                  MouseIcon       =   "Form1.frx":0000
               End
            """, StringComparison.Ordinal);
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source, FrxDeserializer.Read([1, 2, 3, 4], source));
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Debug.Print TabStrip1.ToolTipText, TabStrip1.Enabled, TabStrip1.TabStop
            Debug.Print TabStrip1.HelpContextID, TabStrip1.WhatsThisHelpID
            Debug.Print TabStrip1.CausesValidation, TabStrip1.DragMode
            """);
        values.Select(v => v.Value).Should().Equal("s", false, false, 1L, 1L, false, 1);
    }

    // docs/vb6-fidelity-oracle/in-box-controls-the-tabstrip.md, Defaults.
    [AvaloniaFact]
    public async Task A_strip_without_a_TabStop_line_reads_True()
    {
        (await Run("Debug.Print TabStrip1.TabStop")).Should().Equal("True");
    }

    // #9167 measures the pictures' file positions, not the objects a program would read.
    [AvaloniaTheory]
    [InlineData("DragIcon")]
    [InlineData("MouseIcon")]
    public async Task Only_reading_the_picture_refuses(string name)
    {
        var source = Form.Replace("   End", $"      {name} = \"Form1.frx\":0000\n   End", StringComparison.Ordinal);
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source, FrxDeserializer.Read([1, 2, 3, 4], source));
        Func<Task> read = () => ContainerRuntimeHarness.Run(ctx, env, $"Debug.Print TabStrip1.{name}");
        await read.Should().ThrowAsync<NotImplementedException>().WithMessage($"*{name}*");
    }

    [AvaloniaFact]
    public async Task A_form_runs_and_can_add_and_select_tabs_from_code()
    {
        var printed = await Run("""
            Debug.Print TypeName(TabStrip1), TabStrip1.Tabs.Count, TabStrip1.SelectedItem.Caption
            Dim t As Object
            Set t = TabStrip1.Tabs.Add(, "second", "Second")
            Set TabStrip1.SelectedItem = t
            Debug.Print TabStrip1.SelectedItem.Caption, t.Selected
            TabStrip1.Tabs(1).Selected = True
            Debug.Print TabStrip1.SelectedItem.Index
            """);
        printed.Should().Equal("TabStrip", "1", "", "Second", "True", "1");
    }

    // #9434, Ts.SelectedItem.
    [AvaloniaTheory]
    [InlineData("o.SelectedItem = Nothing")]
    [InlineData("o.SelectedItem = n")]
    [InlineData("o.SelectedItem = w")]
    [InlineData("Set o.SelectedItem = Nothing")]
    [InlineData("Set o.SelectedItem = n")]
    [InlineData("Set o.SelectedItem = w")]
    public async Task Late_bound_Nothing_clears_the_selection(string statement)
    {
        (await Run($$"""
            Dim o As Object, n As Object, w As Variant
            Set o = TabStrip1
            Set w = Nothing
            Set TabStrip1.SelectedItem = TabStrip1.Tabs(1)
            Debug.Print TabStrip1.SelectedItem Is Nothing
            {{statement}}
            Debug.Print Err.Number, TabStrip1.SelectedItem Is Nothing
            """)).Should().Equal("False", "0", "True");
    }

    [AvaloniaFact]
    public async Task Keys_indexes_and_collection_mutations_keep_the_measured_rules()
    {
        var printed = await Run("""
            TabStrip1.Tabs.Clear
            TabStrip1.Tabs.Add , "k", "First"
            TabStrip1.Tabs.Add , "K", "Second"
            TabStrip1.Tabs.Add , , "Third"
            Debug.Print TabStrip1.Tabs("K").Caption, TabStrip1.Tabs(1.5).Caption, TabStrip1.Tabs(2.5).Caption
            TabStrip1.Tabs(2).Selected = True
            TabStrip1.Tabs.Add 2, , "Inserted"
            Debug.Print TabStrip1.SelectedItem.Caption
            TabStrip1.Tabs.Remove 4
            Debug.Print TabStrip1.SelectedItem.Caption
            Dim tab As Object
            For Each tab In TabStrip1.Tabs
                Debug.Print tab.Caption
            Next
            TabStrip1.Tabs.Clear
            Debug.Print TabStrip1.SelectedItem Is Nothing
            """);
        printed.Should().Equal("Second", "Second", "Second", "Inserted", "First", "First", "Inserted", "Second", "True");
    }

    [AvaloniaFact]
    public async Task Code_selection_raises_events_in_order_and_Cancel_still_clicks()
    {
        var printed = await Run("""
            TabStrip1.Tabs.Add , , "Second"
            Set TabStrip1.SelectedItem = TabStrip1.Tabs(2)
            Debug.Print TabStrip1.SelectedItem.Index
            Set TabStrip1.SelectedItem = Nothing
            Set TabStrip1.SelectedItem = TabStrip1.Tabs(2)
            TabStrip1.Tabs(2).Selected = False
            Sub TabStrip1_BeforeClick(Cancel As Integer)
                Debug.Print "Before", TabStrip1.SelectedItem.Index
                Cancel = 1
            End Sub
            Sub TabStrip1_Click()
                Debug.Print "Click", TabStrip1.SelectedItem.Index
            End Sub
            """);
        printed.Should().Equal("Before", "1", "Click", "1", "1", "Click", "2", "Before", "2", "Click", "2");
    }

    [AvaloniaFact]
    public async Task Tab_properties_default_Caption_and_no_Set_selection_are_bound()
    {
        var printed = await Run("""
            TabStrip1.Tabs.Add , "k", "Second"
            TabStrip1.Tabs(2).Key = "renamed"
            TabStrip1.Tabs(2).Caption = "&Mnemonic"
            TabStrip1.Tabs(2).ToolTipText = "Tip"
            TabStrip1.Tabs(2).HighLighted = True
            TabStrip1.Tabs(2).Tag = 42
            TabStrip1.SelectedItem = TabStrip1.Tabs("renamed")
            Dim v
            v = TabStrip1.Tabs(2)
            Debug.Print v, TabStrip1.SelectedItem.ToolTipText, TabStrip1.SelectedItem.HighLighted
            Debug.Print TabStrip1.SelectedItem.Tag, TypeName(TabStrip1.SelectedItem.Tag)
            TabStrip1.Tabs(1) = "Renamed"
            Debug.Print TabStrip1.Tabs(1).Caption
            v = TabStrip1
            Debug.Print Err.Number
            """);
        printed.Should().Equal("&Mnemonic", "Tip", "True", "42", "Integer", "Renamed", "438");
    }

    private static string WithImageLists(string form)
    {
        var path = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "saved", "tabstrip", "Form1.frm");
        var saved = Vb6TextFile.ReadAllText(path).ReplaceLineEndings("\n");
        var list = saved[saved.IndexOf("   Begin MSComctlLib.ImageList ImageList1", StringComparison.Ordinal)
            ..saved.IndexOf("\nEnd\n", StringComparison.Ordinal)];
        return AddControl(form, list + "\n" + list.Replace("ImageList1", "ImageList2")).ReplaceLineEndings("\r\n");
    }

    private static async Task<string[]> RunWithImages(string code)
    {
        var path = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "saved", "tabstrip", "Form1.frm");
        var source = WithImageLists(Form);
        var blobs = FrxDeserializer.Read(File.ReadAllBytes(Path.ChangeExtension(path, ".frx")), source);
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source, blobs);
        var values = await ContainerRuntimeHarness.Run(ctx, env, "On Error Resume Next\n" + code + "\n");
        return values.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? "").ToArray();
    }

    // #9282, Pictures: the same selector rules apply to the setter and the fourth argument of Add.
    [AvaloniaTheory]
    [InlineData(false, "0", "0", "0")]
    [InlineData(false, "Empty", "0", "0")]
    [InlineData(false, "1", "35613", "0")]
    [InlineData(false, "-1", "35613", "0")]
    [InlineData(false, "Null", "35613", "0")]
    [InlineData(false, "\"missing\"", "35613", "0")]
    [InlineData(false, "\"\"", "35613", "0")]
    [InlineData(false, "ImageList1", "35613", "0")]
    [InlineData(true, "0", "0", "0")]
    [InlineData(true, "Empty", "0", "0")]
    [InlineData(true, "1", "0", "1")]
    [InlineData(true, "1.5", "0", "1.5")]
    [InlineData(true, "\"blue\"", "0", "blue")]
    [InlineData(true, "99", "35600", "1")]
    [InlineData(true, "-1", "35600", "1")]
    [InlineData(true, "\"missing\"", "35601", "1")]
    [InlineData(true, "Null", "35603", "1")]
    [InlineData(true, "\"\"", "35603", "1")]
    [InlineData(true, "ImageList1", "35603", "1")]
    public async Task Pictures_validate_before_mutating_the_image_or_adding_a_tab(
        bool bound, string selector, string error, string kept)
    {
        var values = await RunWithImages($"""
            Debug.Print TypeName(TabStrip1.Tabs(1).Image)
            {(bound ? "Set TabStrip1.ImageList = ImageList1: TabStrip1.Tabs(1).Image = 1" : "")}
            TabStrip1.Tabs(1).Image = {selector}
            Debug.Print Err.Number, TabStrip1.Tabs(1).Image
            Err.Clear
            Dim t As Object
            Set t = TabStrip1.Tabs.Add(, , , {selector})
            Debug.Print Err.Number, TabStrip1.Tabs.Count
            If Err.Number = 0 Then Debug.Print t.Image
            """);
        if (error == "0")
            values.Should().Equal("Integer", error, kept, error, "2", kept);
        else
            values.Should().Equal("Integer", error, kept, error, "1");
    }

    [AvaloniaTheory]
    [InlineData("Null", "424")]
    [InlineData("27", "13")]
    [InlineData("\"ImageList1\"", "13")]
    [InlineData("TabStrip1", "35610")]
    [InlineData("New Collection", "35610")]
    public async Task Invalid_ImageList_assignments_keep_the_old_binding(string value, string error)
    {
        var values = await RunWithImages($"""
            Set TabStrip1.ImageList = ImageList1
            TabStrip1.ImageList = {value}
            Debug.Print Err.Number, TabStrip1.ImageList Is ImageList1
            """);
        values.Should().Equal(error, "True");
    }

    [AvaloniaFact]
    public async Task Binding_with_Let_and_Set_keeps_the_images_until_the_list_changes()
    {
        var values = await RunWithImages("""
            TabStrip1.ImageList = ImageList1
            Debug.Print TabStrip1.ImageList Is ImageList1
            TabStrip1.Tabs(1).Image = 1.5
            TabStrip1.Tabs.Add , , , "blue"
            Set TabStrip1.ImageList = ImageList1
            Debug.Print TabStrip1.Tabs(1).Image, TypeName(TabStrip1.Tabs(1).Image), TabStrip1.Tabs(2).Image
            ImageList1.ListImages.Remove 1
            Debug.Print Err.Number, ImageList1.ListImages.Count
            Err.Clear
            ImageList1.ListImages.Clear
            Debug.Print Err.Number, ImageList1.ListImages.Count
            Set TabStrip1.ImageList = ImageList2
            Debug.Print TabStrip1.Tabs(1).Image, TabStrip1.Tabs(2).Image
            ImageList1.ListImages.Clear
            Debug.Print ImageList1.ListImages.Count
            TabStrip1.Tabs(1).Image = 1
            Set TabStrip1.ImageList = Nothing
            Debug.Print TabStrip1.ImageList Is Nothing, TabStrip1.Tabs(1).Image
            ImageList2.ListImages.Clear
            Debug.Print ImageList2.ListImages.Count
            """);
        values.Should().Equal("True", "1.5", "Double", "blue", "35617", "3", "35617", "3", "0", "0", "0", "True", "0", "0");
    }

    [AvaloniaTheory]
    [InlineData(0, 16, 19)]
    [InlineData(0, 32, 35)]
    [InlineData(1, 16, 22)]
    [InlineData(1, 32, 38)]
    public async Task Binding_changes_row_and_client_height_before_a_tab_uses_an_image(int style, int size, int row)
    {
        var source = AddControl(Form, """
               Begin MSComctlLib.ImageList ImageList1
                  ImageWidth = 16
                  ImageHeight = 16
                  _ExtentX = 1005
                  _ExtentY = 1005
                  _Version = 393216
               End
            """);
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source.ReplaceLineEndings("\r\n"));
        var printed = await ContainerRuntimeHarness.Run(ctx, env, $"""
            TabStrip1.Style = {style}
            ImageList1.ImageWidth = {size}
            ImageList1.ImageHeight = {size}
            ImageList1.ListImages.Add , , {PictureThroughAFormTests.PictureFile("x.ico")}
            Set TabStrip1.ImageList = ImageList1
            Debug.Print Round(TabStrip1.Tabs(1).Height / 15), TabStrip1.Tabs(1).Image
            Debug.Print Round(TabStrip1.ClientTop / 15), Round(TabStrip1.ClientHeight / 15)
            """);
        printed.Select(v => Convert.ToInt32(v.Value)).Should().Equal(row, 0, 12 + row, 192 - row);
    }

    // 2 pixels are 53 hundredths of a millimetre, in every Style (measured in 46 rows, #9282). The strip stands at 0.
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task The_first_tab_stands_two_pixels_in_whatever_the_Style(int style)
    {
        var values = await RunWithImages($"""
            TabStrip1.Left = 0
            TabStrip1.Style = {style}
            Debug.Print Round(TabStrip1.Tabs(1).Left, 3)
            """);
        values.Should().Equal("30.047");
    }

    // VB6's own widths in pixels, SP6 at 96 DPI (#9282): the caption's in MS Sans Serif, and 12.
    [AvaloniaTheory]
    [InlineData("Tab 1", 40)]
    [InlineData("WWWWWWWW", 100)]
    [InlineData("&Tab 1", 40)]
    [InlineData("i", 38)]
    public async Task A_tab_is_as_wide_as_VB6_has_its_caption(string caption, int width)
    {
        var values = await RunWithImages($"""
            TabStrip1.Tabs(1).Caption = "{caption}"
            Debug.Print Round(TabStrip1.Tabs(1).Width / 15)
            """);
        values.Should().Equal(width.ToString(CultureInfo.InvariantCulture));
    }

    [AvaloniaFact]
    public async Task A_saved_form_may_name_a_list_without_a_picture()
    {
        const string strip = "Begin MSComctlLib.TabStrip TabStrip1";
        var source = AddControl(Form.ReplaceLineEndings("\n").Replace(strip, strip + "\n      ImageList = \"ImageList1\""), """
               Begin MSComctlLib.ImageList ImageList1
                  ImageWidth = 16
                  ImageHeight = 16
                  _ExtentX = 1005
                  _ExtentY = 1005
                  _Version = 393216
               End
            """);
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source.ReplaceLineEndings("\r\n"));
        var printed = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Debug.Print TabStrip1.ImageList Is ImageList1
            ImageList1.ListImages.Add , , {PictureThroughAFormTests.PictureFile("x.ico")}
            TabStrip1.Tabs(1).Image = 1
            Debug.Print TabStrip1.Tabs(1).Image
            """);
        printed.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)).Should().Equal("True", "1");
    }

    // An empty list is refused and the one before stays. A bound one takes a picture at its end only (measured).
    [AvaloniaFact]
    public async Task A_bound_list_grows_only_at_its_end_and_an_empty_one_is_not_bound()
    {
        var values = await RunWithImages("""
            ImageList2.ListImages.Clear
            Set TabStrip1.ImageList = ImageList2
            Debug.Print Err.Number, TabStrip1.ImageList Is Nothing
            Err.Clear
            Set TabStrip1.ImageList = ImageList1
            Set TabStrip1.ImageList = ImageList2
            Debug.Print Err.Number, TabStrip1.ImageList Is ImageList1
            Err.Clear
            ImageList1.ListImages.Add 1, , ImageList1.ListImages(1).Picture
            Debug.Print Err.Number, ImageList1.ListImages.Count
            Err.Clear
            ImageList1.ListImages.Add , , ImageList1.ListImages(1).Picture
            Debug.Print Err.Number, ImageList1.ListImages.Count
            """);
        values.Should().Equal("35613", "True", "35613", "True", "35617", "3", "0", "4");
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) { }
    }

    [AvaloniaTheory]
    [InlineData("Style", "2", "2")]
    [InlineData("TabWidthStyle", "2", "2")]
    [InlineData("TabStyle", "1", "1")]
    [InlineData("Placement", "3", "3")]
    [InlineData("OLEDropMode", "1", "1")]
    [InlineData("MousePointer", "99", "99")]
    [InlineData("TabFixedWidth", "1500", "1500")]
    [InlineData("MultiRow", "True", "True")]
    [InlineData("MultiSelect", "True", "True")]
    [InlineData("Separators", "True", "True")]
    [InlineData("Enabled", "False", "False")]
    [InlineData("TabStop", "False", "False")] // tabindex-and-tabstop-at-run-time.md, Common Controls
    public async Task Measured_strip_properties_can_be_read_and_written(string property, string value, string expected)
    {
        (await Run($"TabStrip1.{property} = {value}\nDebug.Print TabStrip1.{property}")).Should().Equal(expected);
    }

    [AvaloniaTheory]
    [InlineData("TabStrip1.Tabs.Add 0", "35600")]
    [InlineData("TabStrip1.Tabs.Add , \"k\"\nTabStrip1.Tabs.Add , \"k\"", "35602")]
    [InlineData("TabStrip1.Tabs.Add , , , 1", "35613")]
    [InlineData("TabStrip1.Tabs(1).Image = 1", "35613")]
    [InlineData("Set TabStrip1.Tabs(1).Tag = TabStrip1", "35700")]
    [InlineData("Set TabStrip1.Tabs(1).Tag = TabStrip1.Tabs", "35700")]
    [InlineData("Set TabStrip1.Tabs(1).Tag = TabStrip1.Tabs(1)", "35700")]
    [InlineData("TabStrip1.HotTracking = True", "383")]
    [InlineData("TabStrip1.ShowTips = False", "383")]
    [InlineData("TabStrip1.TabFixedHeight = 40000", "6")]
    [InlineData("TabStrip1.Tabs(1).Left = 0", "383")]
    [InlineData("TabStrip1.TabWidthStyle = -1", "380")]
    [InlineData("TabStrip1.Placement = 4", "380")]
    [InlineData("TabStrip1.TabStyle = 3", "380")]
    [InlineData("TabStrip1.OLEDropMode = 3", "380")]
    [InlineData("TabStrip1.TabFixedWidth = -1", "380")]
    [InlineData("TabStrip1.TabFixedHeight = -1", "380")]
    [InlineData("TabStrip1.MousePointer = -1", "380")]
    [InlineData("TabStrip1.ImageList = \"ImageList1\"", "13")]
    [InlineData("TabStrip1.Tabs.Add , \"7\"", "35603")]
    [InlineData("Debug.Print TabStrip1.Tabs(\"3\").Caption", "35601")]
    [InlineData("TabStrip1.Tabs.Count = 3", "383")]
    [InlineData("TabStrip1.Tabs(1).Index = 3", "383")]
    [InlineData("TabStrip1.SelectedItem = 2", "13")]
    [InlineData("TabStrip1.Style = 99", "380")]
    [InlineData("TabStrip1.TabFixedWidth = 40000", "6")]
    [InlineData("TabStrip1.ClientLeft = 0", "383")]
    public async Task Measured_errors_are_trappable(string code, string number)
    {
        (await Run(code + "\nDebug.Print Err.Number")).Should().Equal(number);
    }

    [AvaloniaFact]
    public async Task Strip_properties_and_sticky_MultiRow_are_reachable()
    {
        var printed = await Run("""
            Debug.Print TabStrip1.Style, TypeName(TabStrip1.Style), TabStrip1.MultiRow, TabStrip1.ShowTips
            Debug.Print TabStrip1.TabFixedHeight, TypeName(TabStrip1.TabFixedHeight), TabStrip1.TabMinWidth, TabStrip1.ImageList Is Nothing
            TabStrip1.Placement = 2
            TabStrip1.Placement = 0
            Debug.Print TabStrip1.MultiRow
            TabStrip1.Style = 1
            TabStrip1.MultiSelect = True
            TabStrip1.DeselectAll
            Debug.Print TabStrip1.SelectedItem Is Nothing
            """);
        printed.Should().Equal("0", "Long", "False", "True", "0", "Integer", "566.9291", "True", "True", "True");
    }
}
