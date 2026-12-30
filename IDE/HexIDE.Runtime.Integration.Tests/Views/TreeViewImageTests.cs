using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.IDE;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code, #9285 and docs/vb6-fidelity-oracle/in-box-controls-the-treeview.md (Images).
public class TreeViewImageTests
{
    public static TheoryData<string, string, bool, int, string> Selectors()
    {
        TheoryData<string, string, bool, int, string> rows = new();
        foreach (var member in new[] { "Image", "SelectedImage", "ExpandedImage", "AddImage", "AddSelectedImage" })
        {
            Add("1", 0);
            Add("2&", 0);
            Add("1.5#", 0);
            Add("2.5#", 0);
            Add("\"k1\"", 0);
            Add("0", 0, 0);
            Add("Empty", 0, 0);
            Add("False", 0, 0);
            Add("0.4#", 0, 0);
            Add("4", 35600, description: "Index out of bounds");
            Add("-1", 35600, description: "Index out of bounds");
            Add("True", 35600, description: "Index out of bounds");
            Add("\"missing\"", 35601, description: "Element not found");
            Add("\"K1\"", 35601, description: "Element not found");
            Add("\"2\"", 35601, description: "Element not found");
            Add("\"\"", 35603, description: "Invalid key");
            Add("Null", 35603, description: "Invalid key");
            Add("New Collection", 35603, description: "Invalid key");
            Add("1E+10", 35603, description: "Invalid key");

            void Add(string operand, int withList, int withoutList = 35613, string description = "")
            {
                rows.Add(member, operand, true, withList, description);
                rows.Add(member, operand, false, withoutList,
                    withoutList == 0 ? "" : "ImageList must be initialized before it can be used");
            }
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Selectors))]
    public async Task Selectors_keep_the_original_variant_and_refuse_atomically(
        string member, string operand, bool bound, int error, string description)
    {
        var (context, environment) = RuntimeTree();
        var add = member.StartsWith("Add", StringComparison.Ordinal);
        var property = add ? member[3..] : member;
        var target = operand == "New Collection" ? "TreeView1.Nodes(1)" : "n";
        var assignment = add ? $"Set candidate = TreeView1.Nodes.Add({property}:=v)" : $"{target}.{property} = v";
        var expression = operand == "New Collection" ? $"Set v = {operand}" : $"v = {operand}";
        var receiver = add && error == 0 ? "candidate" : "n";
        var previous = bound ? "\"k1\"" : "Empty";
        var printed = await ContainerRuntimeHarness.Run(context, environment, $$"""
            Dim n As Object, candidate As Object, v As Variant, expected As Variant
            {{(bound ? "Set TreeView1.ImageList = ImageList1" : "")}}
            Set n = TreeView1.Nodes.Add(, , "root")
            {{(bound ? $"n.{property} = {previous}" : "")}}
            {{expression}}
            On Error Resume Next
            {{assignment}}
            Debug.Print Err.Number, Err.Description, TreeView1.Nodes.Count
            expected = {{(error == 0 ? "v" : previous)}}
            Debug.Print VarType({{receiver}}.{{property}}) = VarType(expected)
            Debug.Print IsEmpty({{receiver}}.{{property}}) And IsEmpty(expected) Or {{receiver}}.{{property}} = expected
            """);

        printed.Should().Equal(new Vb6Value((long)error), new Vb6Value(description),
            new Vb6Value(add && error == 0 ? 2 : 1), new Vb6Value(true), new Vb6Value(true));
    }

    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("Set ")]
    public async Task Binding_resets_all_three_selectors_only_when_the_list_changes(string prefix)
    {
        var (context, environment) = RuntimeTree();
        context.AllocVariable(environment, "ImageList2", new Vb6Value((Control)Pictures(16, 16)));
        var printed = await ContainerRuntimeHarness.Run(context, environment, $$"""
            Dim n As Object, later As Object
            Set n = TreeView1.Nodes.Add()
            Debug.Print TreeView1.ImageList Is Nothing
            Debug.Print IsEmpty(n.Image), IsEmpty(n.SelectedImage), IsEmpty(n.ExpandedImage)
            {{prefix}}TreeView1.ImageList = ImageList1
            Debug.Print TreeView1.ImageList Is ImageList1
            Debug.Print VarType(n.Image), VarType(n.SelectedImage), VarType(n.ExpandedImage)
            Debug.Print n.Image, n.SelectedImage, n.ExpandedImage
            Set later = TreeView1.Nodes.Add()
            Debug.Print IsEmpty(later.Image), IsEmpty(later.SelectedImage), IsEmpty(later.ExpandedImage)
            n.Image = 1
            n.SelectedImage = 2&
            n.ExpandedImage = "k3"
            {{prefix}}TreeView1.ImageList = ImageList1
            Debug.Print n.Image, n.SelectedImage, n.ExpandedImage
            {{prefix}}TreeView1.ImageList = ImageList2
            Debug.Print n.Image, n.SelectedImage, n.ExpandedImage
            n.Image = 1
            n.SelectedImage = 2
            n.ExpandedImage = 3
            Set TreeView1.ImageList = Nothing
            Debug.Print TreeView1.ImageList Is Nothing, n.Image, n.SelectedImage, n.ExpandedImage
            """);

        printed.Should().Equal(new Vb6Value(true), new Vb6Value(true), new Vb6Value(true), new Vb6Value(true),
            new Vb6Value(true), new Vb6Value(2L), new Vb6Value(2L), new Vb6Value(2L),
            new Vb6Value(0), new Vb6Value(0), new Vb6Value(0), new Vb6Value(true), new Vb6Value(true), new Vb6Value(true),
            new Vb6Value(1), new Vb6Value(2L), new Vb6Value("k3"), new Vb6Value(0), new Vb6Value(0), new Vb6Value(0),
            new Vb6Value(true), new Vb6Value(0), new Vb6Value(0), new Vb6Value(0));
    }

    [AvaloniaTheory]
    [InlineData("EmptyList", 35613, "ImageList must be initialized before it can be used")]
    [InlineData("Text1", 35610, "Invalid object")]
    [InlineData("New Collection", 35610, "Invalid object")]
    [InlineData("Null", 424, "Object required")]
    [InlineData("Empty", 424, "Object required")]
    public async Task Invalid_bindings_keep_the_previous_list_and_selectors(string operand, int error, string description)
    {
        var (context, environment) = RuntimeTree();
        context.AllocVariable(environment, "EmptyList", new Vb6Value((Control)Pictures(16, 16, 0)));
        context.AllocVariable(environment, "Text1", new Vb6Value(new TextBox()));
        var printed = await ContainerRuntimeHarness.Run(context, environment, $$"""
            Set TreeView1.ImageList = ImageList1
            Dim n As Object, v As Variant
            Set n = TreeView1.Nodes.Add(, , , , 1, 2)
            n.ExpandedImage = 3
            {{(operand is "Null" or "Empty" ? "" : "Set ")}}v = {{operand}}
            On Error Resume Next
            TreeView1.ImageList = v
            Debug.Print Err.Number, Err.Description, TreeView1.ImageList Is ImageList1
            Debug.Print n.Image, n.SelectedImage, n.ExpandedImage
            """);
        printed.Should().Equal(new Vb6Value((long)error), new Vb6Value(description), new Vb6Value(true),
            new Vb6Value(1), new Vb6Value(2), new Vb6Value(3));
    }

    [AvaloniaTheory]
    [InlineData("\"missing\", 5, \"root\", , 1, 2", 380)]
    [InlineData("\"missing\", 4, \"root\", , 1, 2", 35601)]
    [InlineData(", , \"root\", , 1, 2", 35602)]
    [InlineData(", , , , 4, \"missing\"", 35600)]
    [InlineData(", , , , 1, \"missing\"", 35601)]
    public async Task Add_checks_relationship_relative_key_and_both_images_before_inserting(string arguments, int error)
    {
        var (context, environment) = RuntimeTree();
        var printed = await ContainerRuntimeHarness.Run(context, environment, $$"""
            Set TreeView1.ImageList = ImageList1
            Dim n As Object
            Set n = TreeView1.Nodes.Add(, , "root")
            On Error Resume Next
            Set n = TreeView1.Nodes.Add({{arguments}})
            Debug.Print Err.Number, TreeView1.Nodes.Count, n.Key
            """);
        printed.Should().Equal(new Vb6Value((long)error), new Vb6Value(1), new Vb6Value("root"));
    }

    [AvaloniaFact]
    public async Task A_removed_node_retains_its_images_but_cannot_change_them()
    {
        var (context, environment) = RuntimeTree();
        var printed = await ContainerRuntimeHarness.Run(context, environment, """
            Set TreeView1.ImageList = ImageList1
            Dim n As Object
            Set n = TreeView1.Nodes.Add(, , , , "k1", 2&)
            n.ExpandedImage = 3
            TreeView1.Nodes.Remove 1
            On Error Resume Next
            n.Image = 0
            Debug.Print Err.Number
            n.SelectedImage = 0
            Debug.Print Err.Number
            n.ExpandedImage = 0
            Debug.Print Err.Number
            Debug.Print n.Image, n.SelectedImage, n.ExpandedImage
            """);
        printed.Should().Equal(new Vb6Value(35605L), new Vb6Value(35605L), new Vb6Value(35605L),
            new Vb6Value("k1"), new Vb6Value(2L), new Vb6Value(3));
    }

    [AvaloniaTheory]
    [InlineData("imagelist1", 0)]
    [InlineData("NoSuchList", 430)]
    public async Task Saved_reference_binds_to_a_list_later_in_the_form(string name, int error)
    {
        var path = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "saved", "imagelist", "three", "Form1.frm");
        var source = Vb6TextFile.ReadAllText(path);
        var index = source.IndexOf("   Begin MSComctlLib.ImageList", StringComparison.Ordinal);
        source = source.Insert(index, $$"""
               Begin MSComctlLib.TreeView TreeView1
                  Width = 2400
                  Height = 1200
                  Style = 7
                  ImageList = "{{name}}"
               End

            """);
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source,
            new Sink(), FrxDeserializer.Read(File.ReadAllBytes(Path.ChangeExtension(path, ".frx")), source))!;
        var context = new ModuleExecutionContext();
        var environment = new ExecutionEnvironment();
        VBLoader.SpawnComponents(form, context, environment);
        var printed = await ContainerRuntimeHarness.Run(context, environment, """
            On Error Resume Next
            Debug.Print TypeName(TreeView1.ImageList)
            Debug.Print Err.Number
            """);
        printed.Should().Equal(error == 0 ? [new Vb6Value("ImageList"), new Vb6Value(0L)] : [new Vb6Value((long)error)]);
    }

    // Many programs fill the list as they start. Such a form has to load.
    [AvaloniaFact]
    public void A_saved_reference_to_an_empty_list_loads_and_waits_for_its_pictures()
    {
        var picture = PictureThroughAFormTests.PictureFile("x24.bmp");
        var run = PictureThroughAFormTests.Run($"""
            Dim n As Object
            Set n = TreeView1.Nodes.Add(, , "root", "root")
            Debug.Print ">" & (TreeView1.ImageList Is ImageList1)
            ImageList1.ListImages.Add , "k1", {picture}
            n.Image = "k1"
            Debug.Print ">" & n.Image
            """, inForm: true, more: """
            Begin MSComctlLib.TreeView TreeView1
               Height = 1500
               Width = 1500
               ImageList = "ImageList1"
            End
            Begin MSComctlLib.ImageList ImageList1
            End
            """);
        run.Errors.Should().BeEmpty();
        PictureThroughAFormTests.Printed(run).Should().Equal(">True", ">k1");
    }

    // VB6 loads the form in each case, and only reading the list of the second is an error (measured, 27 rows).
    [AvaloniaTheory]
    [InlineData("TreeView", "ImageList", "ImageList")]
    [InlineData("ListView", "SmallIcons", "SmallIcons")]
    [InlineData("ListView", "ColumnHeaderIcons", "ColHdrIcons")]
    [InlineData("Toolbar", "ImageList", "ImageList")]
    [InlineData("TabStrip", "ImageList", "ImageList")]
    public void A_form_loads_with_a_list_that_is_empty_or_not_there(string control, string member, string saved)
    {
        var picture = PictureThroughAFormTests.PictureFile("x.ico");
        var run = PictureThroughAFormTests.Run($"""
            Debug.Print ">" & (X.{member} Is ImageList1)
            ImageList1.ListImages.Add , "k1", {picture}
            Debug.Print ">" & (X.{member} Is ImageList1) & ImageList1.ListImages.Count
            On Error Resume Next
            Debug.Print ">" & (Y.{member} Is Nothing)
            Debug.Print ">" & Err.Number
            Err.Clear
            Set Y.{member} = ImageList1
            Debug.Print ">" & Err.Number & (Y.{member} Is ImageList1)
            """, inForm: true, more: $"""
            Begin MSComctlLib.{control} X
               Height = 1500
               Width = 1500
               {saved} = "ImageList1"
            End
            Begin MSComctlLib.{control} Y
               Height = 1500
               Width = 1500
               {saved} = "NoSuchList"
            End
            Begin MSComctlLib.ImageList ImageList1
            End
            """);

        run.Errors.Should().BeEmpty();
        PictureThroughAFormTests.Printed(run).Should().Equal(">True", ">True1", ">430", ">0True");
    }

    [AvaloniaFact]
    public void Load_copies_the_list_and_all_three_variants()
    {
        var picture = PictureThroughAFormTests.PictureFile("x24.bmp");
        var run = PictureThroughAFormTests.Run($"""
            ImageList1.ListImages.Add , "k1", {picture}
            ImageList1.ListImages.Add , "k2", {picture}
            Set TreeView1(0).ImageList = ImageList1
            Dim n As Object
            Set n = TreeView1(0).Nodes.Add(, , "root", "root", "k1", 2&)
            TreeView1(0).Nodes(1).ExpandedImage = 1.5#
            Load TreeView1(1)
            Set n = TreeView1(1).Nodes(1)
            Debug.Print ">" & (TreeView1(1).ImageList Is ImageList1) & "|" & n.Image & "|" & TypeName(n.Image)
            Debug.Print ">" & n.SelectedImage & "|" & TypeName(n.SelectedImage)
            Debug.Print ">" & n.ExpandedImage & "|" & TypeName(n.ExpandedImage)
            """, inForm: true, more: """
            Begin MSComctlLib.TreeView TreeView1
               Index = 0
               Height = 1500
               Width = 1500
               Style = 7
            End
            Begin MSComctlLib.ImageList ImageList1
            End
            """);

        run.Errors.Should().BeEmpty();
        PictureThroughAFormTests.Printed(run).Should().Equal(">True|k1|String", ">2|Long", ">1.5|Double");
    }

    [AvaloniaFact]
    public void A_step_with_small_pictures_is_at_least_fifteen_pixels()
    {
        var tree = new VBTreeView();
        tree.LoadEdge(0, 0);
        tree.TrySetProperty("Indentation", new Vb6Value(0));
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(10, 16)));
        var root = tree.Nodes.Add(text: "root");
        tree.Nodes.Add(root, 4, text: "child").TrySetProperty("Image", new Vb6Value(1));
        root.Expanded = true;
        DrawWindow(tree, window =>
        {
            Pixel(window, 14, 16).Should().Be(Colors.White);
            Pixel(window, 15, 16).Should().Be(Colors.Red);
        });
    }

    [AvaloniaTheory]
    [InlineData(10, 16, 3)]
    [InlineData(16, 16, 0)]
    [InlineData(17, 18, 0)]
    [InlineData(20, 20, 0)]
    [InlineData(32, 32, 0)]
    public void Row_height_and_capacity_follow_the_list(int height, int rowHeight, int top)
    {
        var tree = new VBTreeView { Width = 200, Height = 100 };
        tree.LoadEdge(0, 0);
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(16, height)));
        tree.Nodes.Add(text: "first").TrySetProperty("Image", new Vb6Value(1));
        tree.Nodes.Add(text: "second").BackColor = 0x0000ffff;
        tree.GetVisibleCount().Should().Be(100 / rowHeight);
        DrawWindow(tree, window =>
        {
            Pixel(window, 0, top).Should().Be(Colors.Red);
            Pixel(window, 15, top + height - 1).Should().Be(Colors.Red);
            Pixel(window, 16, top).Should().Be(Colors.White);
            Pixel(window, 19, rowHeight - 1).Should().Be(Colors.White);
            Pixel(window, 19, rowHeight).Should().Be(Colors.Yellow);
        });
    }

    [AvaloniaTheory]
    [InlineData(0, 0, 0, false)]
    [InlineData(0, 1, 0, false)]
    [InlineData(1, 0, 0, true)]
    [InlineData(1, 1, 0, true)]
    [InlineData(2, 0, 0, false)]
    [InlineData(2, 1, 0, false)]
    [InlineData(3, 0, 0, true)]
    [InlineData(3, 1, 0, true)]
    [InlineData(4, 0, 0, false)]
    [InlineData(4, 1, 38, false)]
    [InlineData(5, 0, 0, true)]
    [InlineData(5, 1, 38, true)]
    [InlineData(6, 0, 0, false)]
    [InlineData(6, 1, 38, false)]
    [InlineData(7, 0, 0, true)]
    [InlineData(7, 1, 38, true)]
    public void Styles_control_root_inset_and_picture_space(int style, int lineStyle, int start, bool pictures)
    {
        var tree = new VBTreeView { Width = 200, Height = 100 };
        tree.LoadEdge(0, 0);
        tree.TrySetProperty("Style", new Vb6Value(style));
        tree.TrySetProperty("LineStyle", new Vb6Value(lineStyle));
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(16, 16)));
        var node = tree.Nodes.Add(text: "root");
        node.BackColor = 0x0000ffff;
        node.TrySetProperty("Image", new Vb6Value(1));
        DrawWindow(tree, window =>
        {
            Pixel(window, start + 1, 0).Should().Be(pictures ? Colors.Red : Colors.Yellow);
            var label = start + (pictures ? 19 : 0);
            Pixel(window, label, 0).Should().Be(Colors.Yellow);
            if (label > 0) Pixel(window, label - 1, 0).Should().Be(Colors.White);
        });
    }

    [AvaloniaTheory]
    [InlineData(false, false, false, false, 1)]
    [InlineData(false, false, true, true, 1)]
    [InlineData(false, true, true, true, 3)]
    [InlineData(false, true, true, false, 1)]
    [InlineData(true, false, true, true, 2)]
    [InlineData(true, false, false, true, 1)]
    [InlineData(true, true, false, true, 3)]
    [InlineData(true, true, true, true, 2)]
    public void The_picture_priority_is_independent_of_focus(bool selected, bool expanded,
        bool hasSelected, bool hasExpanded, int expected)
    {
        var tree = new VBTreeView();
        tree.LoadEdge(0, 0);
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(16, 16)));
        var node = tree.Nodes.Add();
        node.TrySetProperty("Image", new Vb6Value(1));
        node.TrySetProperty("SelectedImage", hasSelected ? new Vb6Value(expanded ? 2.5 : 1.5) : new Vb6Value(0));
        if (hasExpanded) node.TrySetProperty("ExpandedImage", new Vb6Value("k3"));
        node.Expanded = expanded;
        var other = new TextBox { Height = 24 };
        var window = new Window { Width = 200, Height = 160, Content = new DockPanel { Children = { other, tree } } };
        DockPanel.SetDock(other, Dock.Bottom);
        window.Show();
        try
        {
            tree.Focus();
            if (!selected) tree.Nodes.SelectedItem = null;
            Pixel(window, 5, 5).Should().Be(ColorFor(expected));
            other.Focus();
            Pixel(window, 5, 5).Should().Be(ColorFor(expected));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0, 1.0)]
    [InlineData(2, 1.0)]
    [InlineData(2, 1.5)]
    public void Root_and_child_draw_at_the_measured_pixels_including_the_edge(int edge, double scaling)
    {
        var tree = new VBTreeView();
        tree.LoadEdge(edge == 0 ? 0 : 1, 0);
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(16, 16)));
        var root = tree.Nodes.Add(text: "root");
        var child = tree.Nodes.Add(root, 4, text: "child");
        root.TrySetProperty("Image", new Vb6Value(1));
        child.TrySetProperty("Image", new Vb6Value(1));
        root.Expanded = true;
        var window = new Window { Content = tree, Width = 200, Height = 120 };
        window.SetRenderScaling(scaling);
        window.Show();
        try
        {
            int At(int coordinate) => (int)(coordinate * scaling);
            Pixel(window, At(edge), At(edge)).Should().Be(Colors.Red);
            Pixel(window, At(edge + 15), At(edge + 15)).Should().Be(Colors.Red);
            Pixel(window, At(edge + 16), At(edge + 5)).Should().Be(Colors.White);
            Pixel(window, At(edge + 38), At(edge + 16)).Should().Be(Colors.Red);
            Pixel(window, At(edge + 37), At(edge + 17)).Should().NotBe(Colors.Red);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Wide_pictures_increase_the_step_and_missing_pictures_keep_the_label_column()
    {
        var tree = new VBTreeView();
        tree.LoadEdge(0, 0);
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(48, 16)));
        tree.Nodes.Checkboxes = true;
        var root = tree.Nodes.Add(text: "root");
        var child = tree.Nodes.Add(root, 4, text: "child");
        var other = tree.Nodes.Add(text: "without picture");
        root.Expanded = true;
        child.TrySetProperty("Image", new Vb6Value(1));
        root.BackColor = other.BackColor = 0x0000ffff;
        DrawWindow(tree, window =>
        {
            Pixel(window, 66, 0).Should().Be(Colors.White);
            Pixel(window, 67, 0).Should().Be(Colors.Yellow);
            Pixel(window, 67, 16).Should().Be(Colors.Red);
            Pixel(window, 114, 31).Should().Be(Colors.Red);
            Pixel(window, 115, 16).Should().Be(Colors.White);
            Pixel(window, 66, 32).Should().Be(Colors.White);
            Pixel(window, 67, 32).Should().Be(Colors.Yellow);
        });
    }

    [AvaloniaTheory]
    [InlineData(16, 1.0)]
    [InlineData(32, 1.5)]
    public void Picture_label_and_checkbox_use_the_real_pointer_route(int height, double scaling)
    {
        var tree = new VBTreeView { Width = 200, Height = 150 };
        tree.LoadEdge(0, 0);
        tree.TrySetProperty("LabelEdit", new Vb6Value(1));
        tree.Nodes.Checkboxes = true;
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(16, height)));
        var first = tree.Nodes.Add(text: "first");
        var target = tree.Nodes.Add(text: "second target");
        target.TrySetProperty("Image", new Vb6Value(1));
        var window = new Window { Content = tree, Width = 200, Height = 150 };
        window.SetRenderScaling(scaling);
        window.Show();
        try
        {
            var highlight = new FormattedText(target.Text, System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface(FontFamily.Default), 13, Brushes.Black).Width + 4;
            var lastLabelPixel = (int)Math.Ceiling(35 + highlight) - 1;
            var y = height + height / 2;
            foreach (var x in new[] { 20, 35, lastLabelPixel })
            {
                tree.Nodes.SelectedItem = first;
                Click(window, tree, x, y);
                tree.Nodes.SelectedItem.Should().BeSameAs(target);
            }
            tree.Nodes.SelectedItem = first;
            Click(window, tree, lastLabelPixel + 1, y);
            tree.Nodes.SelectedItem.Should().BeSameAs(first);
            Click(window, tree, 3, y);
            target.Checked.Should().BeTrue();
            tree.Nodes.SelectedItem.Should().BeSameAs(first);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(3, 16)]
    [InlineData(10, 16)]
    [InlineData(17, 16)]
    [InlineData(24, 16)]
    [InlineData(31, 16)]
    [InlineData(3, 32)]
    [InlineData(10, 32)]
    [InlineData(17, 32)]
    [InlineData(24, 32)]
    [InlineData(31, 32)]
    public void The_entire_step_before_a_node_with_children_toggles_it(int x, int rowHeight)
    {
        var tree = new VBTreeView();
        tree.LoadEdge(0, 0);
        tree.TrySetProperty("LineStyle", new Vb6Value(1));
        if (rowHeight == 32) tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(16, rowHeight)));
        var root = tree.Nodes.Add(text: "root");
        var other = tree.Nodes.Add(text: "other");
        tree.Nodes.Add(root, 4, text: "child");
        var window = new Window { Content = tree, Width = 200, Height = 100 };
        window.Show();
        try
        {
            tree.Nodes.SelectedItem = other;
            Click(window, tree, x, rowHeight / 2);
            root.Expanded.Should().BeTrue();
            tree.Nodes.SelectedItem.Should().BeSameAs(other);
            Click(window, tree, x, rowHeight / 2);
            root.Expanded.Should().BeFalse();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task The_label_editor_opens_over_the_label_after_the_checkbox_and_picture()
    {
        var tree = new VBTreeView();
        tree.LoadEdge(0, 0);
        tree.Nodes.Checkboxes = true;
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(16, 32)));
        tree.Nodes.Add(text: "first");
        var second = tree.Nodes.Add(text: "second");
        tree.Nodes.SelectedItem = second;
        var window = new Window { Content = tree, Width = 200, Height = 150 };
        window.Show();
        try
        {
            await tree.StartLabelEditAsync();
            var editor = tree.GetVisualDescendants().OfType<TextBox>().Single();
            Canvas.GetLeft(editor).Should().Be(33);
            Canvas.GetTop(editor).Should().Be(31);
            editor.Height.Should().Be(33);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Removing_clearing_and_adding_images_repaints_without_rewriting_selectors()
    {
        var tree = new VBTreeView { Width = 200, Height = 100 };
        tree.LoadEdge(0, 0);
        var images = Pictures(16, 32);
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)images));
        var node = tree.Nodes.Add();
        node.TrySetProperty("Image", new Vb6Value(2));
        var window = new Window { Content = tree, Width = 200, Height = 100 };
        window.Show();
        try
        {
            Pixel(window, 2, 2).Should().Be(Colors.Blue);
            await images.Images.CallAsync("Remove", [new Vb6Value(1)]);
            Pixel(window, 2, 2).Should().Be(Colors.Lime);
            var picture = (ImageListImage)images.Images.Item(new Vb6Value(1)).Value!;
            await images.Images.CallAsync("Clear", []);
            tree.SetObjectProperty("ImageList", new Vb6Value((Control)images));
            tree.GetVisibleCount().Should().Be(6);
            Pixel(window, 2, 2).Should().Be(Colors.White);
            Action assign = () => node.TrySetProperty("Image", new Vb6Value(1));
            assign.Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(35613);

            await images.Images.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new Vb6Value(picture.Image.Picture)]);
            Pixel(window, 2, 2).Should().Be(Colors.White);
            await images.Images.CallAsync("Add", [new Vb6Value(1), Vb6Value.Missing, new Vb6Value(picture.Image.Picture)]);
            Pixel(window, 2, 2).Should().Be(Colors.Blue);
            tree.GetVisibleCount().Should().Be(3);
            node.TryGetProperty("Image", out var stored);
            stored.Value.Should().Be(2);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Tall_rows_use_whole_row_scrolling_for_keys_wheel_and_EnsureVisible()
    {
        var tree = new VBTreeView { Width = 200, Height = 100 };
        tree.LoadEdge(0, 0);
        for (var i = 0; i < 12; i++) tree.Nodes.Add(text: $"row {i}");
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)Pictures(16, 32)));
        var window = new Window { Content = tree, Width = 200, Height = 100 };
        window.Show();
        try
        {
            tree.Focus();
            tree.Nodes.SelectedItem = tree.Nodes.Roots[0];
            var vertical = tree.GetVisualChildren().OfType<ScrollBar>().Single(b => b.Orientation == Orientation.Vertical);
            window.KeyPress(Key.PageDown, RawInputModifiers.None, PhysicalKey.None, null);
            tree.Nodes.SelectedItem.Should().BeSameAs(tree.Nodes.Roots[2]);
            window.MouseWheel(new Point(10, 10), new Vector(0, -1));
            vertical.Value.Should().Be(3);
            tree.Nodes.SelectedItem.Should().BeSameAs(tree.Nodes.Roots[2]);
            tree.Nodes.Roots[11].EnsureVisible().Should().BeTrue();
            vertical.Value.Should().Be(9);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(100)]
    public void A_narrow_tree_and_a_corrupt_image_can_render(int width)
    {
        var tree = new VBTreeView { Width = width, Height = 40 };
        var images = Pictures(16, 16, 0);
        var record = PictureRecord(16, 16, Colors.Red)[..54];
        BitConverter.GetBytes(record.Length - 4).CopyTo(record, 0);
        BitConverter.GetBytes(record.Length - 28).CopyTo(record, 24);
        images.Images.Load(new ImageListPicture(record, "bad", ""));
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)images));
        tree.Nodes.Add(text: "first").TrySetProperty("Image", new Vb6Value(1));

        DrawWindow(tree, window =>
        {
            Dispatcher.UIThread.RunJobs();
            using var frame = window.CaptureRenderedFrame();
            frame.Should().NotBeNull();
        });
    }

    [AvaloniaFact]
    public void A_zero_sized_image_does_not_draw()
    {
        var tree = new VBTreeView();
        var images = Pictures(16, 16);
        images.ImageWidth = images.ImageHeight = 0;
        tree.SetObjectProperty("ImageList", new Vb6Value((Control)images));
        tree.Nodes.Add(text: "first").TrySetProperty("Image", new Vb6Value(1));
        DrawWindow(tree, window => Pixel(window, tree.ClientEdge, tree.ClientEdge + 1).Should().Be(Colors.White));
    }

    private static (ModuleExecutionContext Context, ExecutionEnvironment Environment) RuntimeTree()
    {
        var context = new ModuleExecutionContext();
        var environment = new ExecutionEnvironment();
        context.AllocVariable(environment, "TreeView1", new Vb6Value(new VBTreeView()));
        context.AllocVariable(environment, "ImageList1", new Vb6Value((Control)Pictures(16, 16)));
        return (context, environment);
    }

    private sealed class Sink : IDeserializeErrorSink { public void LogError(string _) { } }

    private static void DrawWindow(VBTreeView tree, Action<Window> verify)
    {
        var window = new Window { Content = tree, Width = 200, Height = double.IsNaN(tree.Height) ? 120 : tree.Height };
        window.Show();
        try { verify(window); }
        finally { window.Close(); }
    }

    private static void Click(Window window, VBTreeView tree, int x, int y, MouseButton button = MouseButton.Left)
    {
        var point = tree.TranslatePoint(new Point(x, y), window)!.Value;
        window.MouseDown(point, button);
        window.MouseUp(point, button);
    }

    private static Color Pixel(Window window, int x, int y)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        frame.Should().NotBeNull();
        var pixel = new byte[4];
        var handle = GCHandle.Alloc(pixel, GCHandleType.Pinned);
        try
        {
            frame!.CopyPixels(new PixelRect(x, y, 1, 1), handle.AddrOfPinnedObject(), pixel.Length, pixel.Length);
            return frame.Format == Avalonia.Platform.PixelFormat.Rgba8888
                ? Color.FromRgb(pixel[0], pixel[1], pixel[2]) : Color.FromRgb(pixel[2], pixel[1], pixel[0]);
        }
        finally { handle.Free(); }
    }

    private static Color ColorFor(int index) => index switch { 1 => Colors.Red, 2 => Colors.Blue, _ => Colors.Lime };

    private static VBImageList Pictures(int width, int height, int count = 3)
    {
        var images = new VBImageList(new ComponentInstance(ImageListComponentClass.Instance, "ImageList1"))
            { ImageWidth = width, ImageHeight = height };
        for (var i = 1; i <= count; i++)
            images.Images.Load(new ImageListPicture(PictureRecord(width, height, ColorFor(i)), $"k{i}", ""));
        return images;
    }

    private static byte[] PictureRecord(int width, int height, Color color)
    {
        var stride = (width * 3 + 3) & ~3;
        var size = stride * height;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(24 + 54 + size);
        writer.Write(new Guid("0BE35204-8F91-11CE-9DE3-00AA004BB851").ToByteArray());
        writer.Write(0x746c);
        writer.Write(54 + size);
        writer.Write((ushort)0x4d42);
        writer.Write(54 + size);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((ushort)1);
        writer.Write((ushort)24);
        writer.Write(0);
        writer.Write(size);
        for (var i = 0; i < 4; i++) writer.Write(0);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                writer.Write(color.B);
                writer.Write(color.G);
                writer.Write(color.R);
            }
            writer.Write(new byte[stride - width * 3]);
        }
        return stream.ToArray();
    }
}
