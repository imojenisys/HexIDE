using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using HexIDE.IDE;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;

namespace HexIDE.Runtime.Integration.Tests.Views;

// Measurements: docs/vb6-fidelity-oracle/in-box-controls-the-listview.md, Icons and Drawing (#1085).
public class ListViewImageListTests
{
    private static Vb6Value Read(ICSharpPropertyBag bag, string name)
    {
        bag.TryGetProperty(name, out var value).Should().BeTrue();
        return value;
    }

    [AvaloniaTheory]
    [InlineData("Icons")]
    [InlineData("SmallIcons")]
    [InlineData("ColumnHeaderIcons")]
    public async Task Bindings_keep_the_object_and_prevent_removal(string member)
    {
        var list = new VBListView();
        var images = ToolbarImageListTests.Images();
        list.TrySetProperty(member, new Vb6Value((Control)images)).Should().BeTrue();
        Read(list, member).Value.Should().BeSameAs(images);
        var replacement = ToolbarImageListTests.Images();
        replacement.ImageWidth = replacement.ImageHeight = 24;
        var remove = () => images.Images.CallAsync("Remove", [new(3)]);
        (await remove.Should().ThrowAsync<VBRunTimeException>()).Which.Error.ErrNo.Should().Be(35617);

        list.TrySetProperty(member, new Vb6Value((Control)replacement)).Should().BeTrue();
        Read(list, member).Value.Should().BeSameAs(replacement);
        await remove();
        images.Images.Count.Should().Be(2);

        var other = new VBListView();
        other.TrySetProperty(member, new Vb6Value((Control)replacement)).Should().BeTrue();
        Read(other, member).Value.Should().BeSameAs(replacement);
        var bindEmpty = () => other.TrySetProperty(member, new Vb6Value((Control)EmptyImages()));
        bindEmpty.Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(35613);
        Read(other, member).Value.Should().BeSameAs(replacement);

        list.TrySetProperty(member, Vb6Value.Nothing).Should().BeTrue();
        Read(list, member).Should().Be(Vb6Value.Nothing);
        var clear = () => replacement.Images.CallAsync("Clear", []);
        (await clear.Should().ThrowAsync<VBRunTimeException>()).Which.Error.ErrNo.Should().Be(35617);
        other.TrySetProperty(member, Vb6Value.Nothing).Should().BeTrue();
        await clear();
        replacement.Images.Count.Should().Be(0);
    }

    [AvaloniaFact]
    public void A_foreign_object_is_35610()
    {
        var list = new VBListView();
        var bind = () => list.TrySetProperty("Icons", new Vb6Value(new VBPictureBox()));
        bind.Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(35610);
    }

    [AvaloniaFact]
    public async Task Selectors_preserve_types_and_unbinding_Icons_clears_only_Icon()
    {
        var list = new VBListView();
        var images = ToolbarImageListTests.Images();
        list.TrySetProperty("Icons", new Vb6Value((Control)images));
        list.TrySetProperty("SmallIcons", new Vb6Value((Control)images));
        list.TrySetProperty("ColumnHeaderIcons", new Vb6Value((Control)images));
        var item = (ListViewItem)(await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Item"), new(1), new("red")]))!.Value.Value!;
        Read(item, "Icon").Should().Be(new Vb6Value(1));
        Read(item, "SmallIcon").Should().Be(new Vb6Value("red"));
        item.TrySetProperty("Icon", new("blue"));
        Read(item, "Icon").Should().Be(new Vb6Value("blue"));
        var bad = () => item.TrySetProperty("Icon", new(99));
        bad.Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(35600);
        Read(item, "Icon").Should().Be(new Vb6Value("blue"));
        var badAdd = () => list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Bad"), new(99)]);
        (await badAdd.Should().ThrowAsync<VBRunTimeException>()).Which.Error.ErrNo.Should().Be(35600);
        list.Items.Entries.Should().ContainSingle();
        var column = (ListViewColumn)(await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Name"), Vb6Value.Missing, Vb6Value.Missing, new("ico")]))!.Value.Value!;
        Read(column, "Icon").Should().Be(new Vb6Value("ico"));
        var sub = (ListViewSubItem)(await item.SubItems.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Detail"), new(2)]))!.Value.Value!;
        Read(sub, "ReportIcon").Should().Be(new Vb6Value(2));
        list.TrySetProperty("Icons", Vb6Value.Nothing);
        Read(item, "Icon").Should().Be(new Vb6Value(0));
        Read(item, "SmallIcon").Should().Be(new Vb6Value("red"));
        item.TrySetProperty("SmallIcon", new(0)).Should().BeTrue();
        Read(item, "SmallIcon").Should().Be(new Vb6Value(0));
    }

    [AvaloniaTheory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(2L)]
    [InlineData(3L)]
    public async Task Each_view_draws_its_bound_image(long view)
    {
        var list = new VBListView();
        list.TrySetProperty("View", new(view));
        list.TrySetProperty("Icons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        list.TrySetProperty("SmallIcons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Name")]);
        var item = (ListViewItem)(await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Item"), new(1), new(1)]))!.Value.Value!;
        list.Measure(new Size(333, 180));
        list.Arrange(new Rect(0, 0, 333, 180));
        byte[] Draw(PixelRect? region = null)
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(333, 180));
            bitmap.Render(list);
            if (region is { } rect)
            {
                var pixels = new byte[rect.Width * rect.Height * 4];
                var buffer = Marshal.AllocHGlobal(pixels.Length);
                try
                {
                    bitmap.CopyPixels(rect, buffer, pixels.Length, rect.Width * 4);
                    Marshal.Copy(buffer, pixels, 0, pixels.Length);
                    return pixels;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            using var stream = new MemoryStream();
            bitmap.Save(stream, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            return stream.ToArray();
        }
        var inset = HexIDE.Runtime.BuiltinControls.VBProps.GetClientInset(list);
        var iconBounds = list.GetItemIconBounds(0);
        iconBounds.Size.Should().Be(new Size(16, 16));
        iconBounds.Position.Should().Be(new Point(inset + (view == 0 ? 21 : view == 3 ? 2 : 0), inset + (view == 0 ? 2 : view == 3 ? 17 : 0)));
        list.GetItemLabelBounds(0).Y.Should().BeGreaterThanOrEqualTo(iconBounds.Y);
        if (view != 0)
            list.GetItemLabelBounds(0).X.Should().BeGreaterThanOrEqualTo(iconBounds.Right);
        var before = Draw();
        item.TrySetProperty(view == 0 ? "Icon" : "SmallIcon", new("blue"));
        Draw().Should().NotEqual(before);
        var imageRegion = new PixelRect((int)iconBounds.X, (int)iconBounds.Y, 16, 16);
        var plainImage = Draw(imageRegion);
        item.TrySetProperty("Ghosted", new(true));
        Draw(imageRegion).Should().NotEqual(plainImage);
        item.TrySetProperty("Ghosted", new(false));
        list.TrySetProperty("HideSelection", new(false));
        Draw(imageRegion).Should().NotEqual(plainImage);
        for (var i = 1; i < 6; i++)
            await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Item"), new(1), new(1)]);
        if (view == 0)
        {
            (list.GetItemIconBounds(1).X - iconBounds.X).Should().Be(59);
            (list.GetItemIconBounds(5).Y - iconBounds.Y).Should().Be(59);
        }
        else if (view == 1)
        {
            // The Small icon row in a-listviews-rows-and-places-with-pictures-of-any-size.md gives
            // 112-pixel cells. Two fit in the 327-pixel client.
            (list.GetItemIconBounds(1).X - iconBounds.X).Should().Be(112);
            (list.GetItemIconBounds(4).Y - iconBounds.Y).Should().Be(34);
            (list.GetItemIconBounds(5).Y - iconBounds.Y).Should().Be(34);
        }
        else
            (list.GetItemIconBounds(1).Y - iconBounds.Y).Should().Be(17);
    }
    [AvaloniaTheory]
    [InlineData(1, 1, 16)]
    [InlineData(0, 0, 32)]
    public async Task Designed_bindings_resolve_and_the_form_code_completes(int appearance, int border, int size)
    {
        var path = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "saved", "imagelist", "three", "Form1.frm");
        var source = Vb6TextFile.ReadAllText(path).ReplaceLineEndings("\n");
        var start = source.IndexOf("   Begin MSComctlLib.ImageList", StringComparison.Ordinal);
        var end = source.IndexOf("\n   End", start, StringComparison.Ordinal) + "\n   End".Length;
        var images = source[start..end]
            .Replace("ImageWidth      =   16", $"ImageWidth      =   {size}", StringComparison.Ordinal)
            .Replace("ImageHeight     =   16", $"ImageHeight     =   {size}", StringComparison.Ordinal);
        source = $$"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 4500
               ClientWidth = 6000
               Begin MSComctlLib.ListView ListView1
                  Height = 2500
                  Width = 5000
                  Appearance = {{appearance}}
                  BorderStyle = {{border}}
                  View = 3
                  Icons = "ImageList1"
                  SmallIcons = "ImageList1"
                  ColHdrIcons = "ImageList1"
                  NumItems = 1
                  BeginProperty ColumnHeader(1) {BDD1F052-858B-11D1-B16A-00C0F0283628}
                     Text = "Name"
                     ImageIndex = 1
                  EndProperty
               End
            {{images}}
            End
            Attribute VB_Name = "Form1"
            """;
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(
            project, source,
            new Sink(), FrxDeserializer.Read(File.ReadAllBytes(Path.ChangeExtension(path, ".frx")), source))!;
        var context = new ModuleExecutionContext();
        var environment = new ExecutionEnvironment();
        var panel = (DockPanel)HexIDE.Runtime.VBLoader.SpawnComponents(form, context, environment);
        var canvas = panel.Children.OfType<Canvas>().Single();
        var list = canvas.Children.OfType<VBListView>().Single();
        var bound = (VBImageList)Read(list, "Icons").Value!;
        (bound.ImageWidth, bound.ImageHeight).Should().Be((size, size));
        Read(list, "SmallIcons").Value.Should().BeSameAs(bound);
        Read(list, "ColumnHeaderIcons").Value.Should().BeSameAs(bound);
        Read(list.Columns.Entries[0], "Icon").Should().Be(new Vb6Value(1));
        var printed = await ContainerRuntimeHarness.Run(context, environment, """
            ListView1.Icons = ImageList1
            Set ListView1.SmallIcons = ImageList1
            Set ListView1.ColumnHeaderIcons = ImageList1
            Set i = ListView1.ListItems.Add(, , "Item", 1, "red")
            i.ListSubItems.Add , , "Detail", 2
            Debug.Print i.Text, i.Icon, i.SmallIcon
            """);
        printed.Should().Equal(new Vb6Value("Item"), new Vb6Value(1), new Vb6Value("red"));
        foreach (var member in new[] { "SmallIcons", "ColumnHeaderIcons" })
        {
            (await ContainerRuntimeHarness.Run(context, environment,
                $"ListView1.{member} = ImageList1\nDebug.Print ListView1.{member} Is ImageList1"))
                .Should().Equal(new Vb6Value(true));
        }
        project.AddForm(form);
        form.UpdateCode("""
            Private Sub Form_Load()
                Dim i
                Set i = ListView1.ListItems.Add(, , "Loaded", 1, "red")
                i.ListSubItems.Add , , "Detail", 2
            End Sub
            """);
        using var cancel = new System.Threading.CancellationTokenSource();
        var execution = System.Threading.ExecutionContext.Capture();
        HexIDE.Runtime.VBFormRuntime? window = null;
        try
        {
            var run = HexIDE.Runtime.VBLoader.RunForm(form, cancel.Token, out window);
            Dispatcher.UIThread.RunJobs();
            if (execution is not null) System.Threading.ExecutionContext.Restore(execution);
            run.IsFaulted.Should().BeFalse(run.Exception?.ToString());
            var running = window.GetVisualDescendants().OfType<VBListView>().Single();
            running.Items.Entries.Should().ContainSingle().Which.Caption.Should().Be("Loaded");
            (await window.UnloadAsync(1)).Should().BeTrue();
            await run.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            cancel.Cancel();
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            if (execution is not null) System.Threading.ExecutionContext.Restore(execution);
        }
    }

    [AvaloniaTheory]
    [InlineData("listview", 2)]
    [InlineData("listview-columns", 4)]
    public async Task Corpus_forms_run_to_completion(string folder, int columns)
    {
        var path = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "saved", folder, "Form1.frm");
        var source = Vb6TextFile.ReadAllText(path);
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, source, new Sink(),
            FrxDeserializer.Read(File.ReadAllBytes(Path.ChangeExtension(path, ".frx")), source))!;
        project.AddForm(form);
        using var cancel = new System.Threading.CancellationTokenSource();
        var execution = System.Threading.ExecutionContext.Capture();
        HexIDE.Runtime.VBFormRuntime? window = null;
        try
        {
            var run = HexIDE.Runtime.VBLoader.RunForm(form, cancel.Token, out window);
            Dispatcher.UIThread.RunJobs();
            if (execution is not null) System.Threading.ExecutionContext.Restore(execution);
            run.IsFaulted.Should().BeFalse(run.Exception?.ToString());
            var lists = window.GetVisualDescendants().OfType<VBListView>().ToArray();
            lists.Should().HaveCount(3);
            var list = lists.Single(view => VBProps.GetName(view) == "ListView1");
            list.Columns.Entries.Should().HaveCount(columns);
            foreach (var member in new[] { "Icons", "SmallIcons", "ColumnHeaderIcons" })
                Read(list, member).Value.Should().BeOfType<VBImageList>();
            VBProps.GetClientInset(lists.Single(view => VBProps.GetName(view) == "ListView2")).Should().Be(2);
            (await window.UnloadAsync(1)).Should().BeTrue();
            await run.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            cancel.Cancel();
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            if (execution is not null) System.Threading.ExecutionContext.Restore(execution);
        }
    }

    [AvaloniaFact]
    public async Task Header_and_report_cell_images_draw_at_the_left_even_with_alignment()
    {
        var list = new VBListView();
        list.TrySetProperty("View", new(3L));
        list.TrySetProperty("ColumnHeaderIcons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        list.TrySetProperty("SmallIcons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Name")]);
        await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Size")]);
        var item = (ListViewItem)(await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Item")]))!.Value.Value!;
        var sub = (ListViewSubItem)(await item.SubItems.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Detail"), new(2)]))!.Value.Value!;
        string Region(RenderTargetBitmap bitmap, PixelRect rect)
        {
            var pixels = new byte[rect.Width * rect.Height * 4];
            var buffer = Marshal.AllocHGlobal(pixels.Length);
            try
            {
                bitmap.CopyPixels(rect, buffer, pixels.Length, rect.Width * 4);
                Marshal.Copy(buffer, pixels, 0, pixels.Length);
                return Convert.ToHexString(SHA256.HashData(pixels));
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        string? header = null, cell = null;
        var column = list.Columns.Entries[1];
        column.TrySetProperty("Icon", new("ico"));
        foreach (var alignment in new[] { 0, 1, 2 })
        {
            column.TrySetProperty("Alignment", new(alignment));
            list.Measure(new Size(333, 180));
            list.Arrange(new Rect(0, 0, 333, 180));
            using var bitmap = new RenderTargetBitmap(new PixelSize(333, 180));
            bitmap.Render(list);
            var headerRegion = Region(bitmap, new PixelRect(105, 5, 16, 16));
            var cellRegion = Region(bitmap, new PixelRect(99, 23, 16, 16));
            if (header is not null) headerRegion.Should().Be(header);
            if (cell is not null) cellRegion.Should().Be(cell);
            header = headerRegion;
            cell = cellRegion;
            Read(column, "Icon").Should().Be(new Vb6Value("ico"));
            Read(sub, "ReportIcon").Should().Be(new Vb6Value(2));
        }
        column.TrySetProperty("Icon", new("blue"));
        sub.TrySetProperty("ReportIcon", new(1));
        using var changed = new RenderTargetBitmap(new PixelSize(333, 180));
        changed.Render(list);
        Region(changed, new PixelRect(105, 5, 16, 16)).Should().NotBe(header);
        Region(changed, new PixelRect(99, 23, 16, 16)).Should().NotBe(cell);
    }

    private static VBImageList EmptyImages() => new(new HexIDE.Runtime.Components.ComponentInstance(
        HexIDE.Runtime.Components.InBox.ImageListComponentClass.Instance, "ImageList1"));

    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           Begin MSComctlLib.ListView ListView1
              Height = 2500
              Width = 5000
              View = 3
           End
           Begin MSComctlLib.ImageList ImageList1
           End
           Begin MSComctlLib.ImageList ImageList2
           End
           Begin MSComctlLib.ImageList EmptyList
           End
           Begin VB.TextBox Text1
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private static void FillImages(VBImageList images, int width = 16, int height = 16)
    {
        ToolbarImageListTests.Images().Images.CopyTo(images.Images);
        images.ImageWidth = width;
        images.ImageHeight = height;
    }

    // #9271, "A picture's number or key", and the ListView oracle's selector tables.
    public static IEnumerable<TheoryDataRow<string, bool, bool, string, int, string, string>> SelectorCases()
    {
        (string Expression, int Error, string Type, string Value)[] cases =
        [
            ("1", 0, "Integer", "1"), ("CLng(1)", 0, "Long", "1"), ("CByte(1)", 0, "Byte", "1"),
            ("CSng(1)", 0, "Single", "1"), ("2.5", 0, "Double", "2.5"), ("CCur(1)", 0, "Currency", "1"),
            ("CDec(1)", 0, "Decimal", "1"), ("0", 0, "Integer", "0"), ("CLng(0)", 0, "Long", "0"),
            ("0.4", 0, "Double", "0.4"), ("False", 0, "Boolean", "False"), ("Empty", 0, "Empty", ""),
            ("\"red\"", 0, "String", "red"), ("99", 35600, "", ""), ("-1", 35600, "", ""),
            ("True", 35600, "", ""), ("\"RED\"", 35601, "", ""), ("\"missing\"", 35601, "", ""),
            ("\"1\"", 35601, "", ""), ("CVErr(5)", 35601, "", ""), ("\"\"", 35603, "", ""),
            ("Null", 35603, "", ""), ("Array(1)", 35603, "", ""), ("object", 35603, "", ""),
            ("1E+10", 35603, "", ""),
        ];
        foreach (var member in new[] { "Icon", "SmallIcon", "ReportIcon", "ColumnHeader.Icon" })
        foreach (var add in new[] { false, true })
        foreach (var bound in new[] { false, true })
        foreach (var (expression, error, type, value) in cases)
        {
            var expectedError = !bound && expression is not ("0" or "CLng(0)" or "0.4" or "False" or "Empty") ? 35613 : error;
            var expectedType = type;
            var expectedValue = value;
            if (expectedError != 0)
                (expectedType, expectedValue) = bound ? ("String", "blue") : member == "ColumnHeader.Icon" ? ("Integer", "0") : ("Empty", "");
            else if (member == "ColumnHeader.Icon" && type != "String")
                (expectedType, expectedValue) = ("Integer", expression == "2.5" ? "2" : expression is "0.4" or "False" or "Empty" ? "0" : value);
            yield return new(member, add, bound, expression, expectedError, expectedType, expectedValue);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(SelectorCases))]
    public async Task Selectors_read_back_and_failed_updates_leave_entries_intact(
        string member, bool add, bool bound, string expression, int error, string expectedType, string expectedValue)
    {
        var (_, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var images = canvas.Children.OfType<VBImageList>().First();
        FillImages(images);
        var binding = member switch { "Icon" => "Icons", "ColumnHeader.Icon" => "ColumnHeaderIcons", _ => "SmallIcons" };
        var seed = bound ? "\"blue\"" : "";
        var collection = member switch
        {
            "ColumnHeader.Icon" => "ListView1.ColumnHeaders",
            "ReportIcon" => "item.ListSubItems",
            _ => "ListView1.ListItems",
        };
        var args = member switch
        {
            "SmallIcon" => ", , , , ",
            "ColumnHeader.Icon" => ", , , , , ",
            _ => ", , , ",
        };
        var property = member == "ColumnHeader.Icon" ? "Icon" : member;
        var prepare = bound ? $"Set ListView1.{binding} = ImageList1" : "";
        var initial = member == "ReportIcon" ? "Set item = ListView1.ListItems.Add" : "";
        var original = bound ? $"Set entry = {collection}.Add({args}{seed})" : $"Set entry = {collection}.Add()";
        var assignValue = expression == "object" ? "Set w = New Collection" : $"w = {expression}";
        var operation = add ? $"Set added = {collection}.Add({args}w)" : $"entry.{property} = w";
        var read = add && error == 0 ? "added" : "entry";
        var result = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim item, entry, added, w, result
            {prepare}
            {initial}
            {original}
            {assignValue}
            On Error Resume Next
            {operation}
            Debug.Print Err.Number, {collection}.Count
            On Error GoTo 0
            result = {read}.{property}
            Debug.Print TypeName(result), result
            """);
        result.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? "")
            .Should().Equal(error.ToString(CultureInfo.InvariantCulture), add && error == 0 ? "2" : "1", expectedType, expectedValue);
    }

    // #9271, "The lists": reset only the selector owned by the binding and retain ReportIcon.
    [AvaloniaTheory]
    [InlineData("Icons", true)]
    [InlineData("Icons", false)]
    [InlineData("SmallIcons", true)]
    [InlineData("SmallIcons", false)]
    [InlineData("ColumnHeaderIcons", true)]
    [InlineData("ColumnHeaderIcons", false)]
    public async Task Binding_updates_only_its_own_selectors(string member, bool withSet)
    {
        var (_, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var lists = canvas.Children.OfType<VBImageList>().ToArray();
        FillImages(lists[0]);
        FillImages(lists[1], 32, 32);
        var prefix = withSet ? "Set " : "";
        var value = member switch { "Icons" => "a.Icon", "SmallIcons" => "a.SmallIcon", _ => "h.Icon" };
        var defaultType = member == "ColumnHeaderIcons" ? "Integer" : "Empty";
        var result = await ContainerRuntimeHarness.Run(ctx, env, $$"""
            Dim a, b, h, subItem, w, obj
            Set a = ListView1.ListItems.Add
            Set h = ListView1.ColumnHeaders.Add
            Set subItem = a.ListSubItems.Add
            Debug.Print TypeName({{value}})
            Set ListView1.{{member}} = Nothing
            Debug.Print ListView1.{{member}} Is Nothing
            {{prefix}}ListView1.{{member}} = ImageList1
            Debug.Print ListView1.{{member}} Is ImageList1, TypeName({{value}}), {{value}}
            Set b = ListView1.ListItems.Add
            Debug.Print TypeName(b.Icon), TypeName(b.SmallIcon)
            If "{{member}}" <> "SmallIcons" Then Set ListView1.SmallIcons = ImageList1
            subItem.ReportIcon = CLng(2)
            {{value}} = 1
            {{prefix}}ListView1.{{member}} = ImageList1
            Debug.Print ListView1.{{member}} Is ImageList1, {{value}}
            On Error Resume Next
            For Each w In Array(5, "x", Null, Empty)
                Err.Clear
                ListView1.{{member}} = w
                Debug.Print Err.Number, ListView1.{{member}} Is ImageList1, {{value}}
            Next
            Err.Clear
            {{prefix}}ListView1.{{member}} = EmptyList
            Debug.Print Err.Number, ListView1.{{member}} Is ImageList1, TypeName({{value}}), {{value}}
            Err.Clear
            {{value}} = 2
            Set ListView1.{{member}} = Text1
            Debug.Print Err.Number, ListView1.{{member}} Is Nothing, {{value}}
            Err.Clear
            {{prefix}}ListView1.{{member}} = ImageList1
            {{value}} = 2
            Set obj = New Collection
            Set ListView1.{{member}} = obj
            Debug.Print Err.Number, ListView1.{{member}} Is Nothing, {{value}}
            On Error GoTo 0
            {{prefix}}ListView1.{{member}} = ImageList1
            {{value}} = 2
            {{prefix}}ListView1.{{member}} = ImageList2
            Debug.Print ListView1.{{member}} Is ImageList2, TypeName({{value}}), {{value}}, TypeName(subItem.ReportIcon), subItem.ReportIcon
            {{value}} = 1
            Set ListView1.{{member}} = Nothing
            Debug.Print ListView1.{{member}} Is Nothing, TypeName({{value}}), {{value}}, TypeName(subItem.ReportIcon), subItem.ReportIcon
            """);
        result.Select(v => v.Value).Should().Equal(
            defaultType, true, true, "Integer", 0, "Empty", "Empty", true, 1,
            424L, true, 1, 424L, true, 1, 424L, true, 1, 424L, true, 1,
            35613L, true, "Integer", 0,
            35610L, true, 2, 35610L, true, 2,
            true, "Integer", 0, "Long", 2L, true, "Integer", 0, "Long", 2L);
    }

    [AvaloniaTheory]
    [InlineData("Icons", "a.Icon")]
    [InlineData("SmallIcons", "a.SmallIcon")]
    [InlineData("ColumnHeaderIcons", "h.Icon")]
    public async Task A_form_clears_the_binding_with_35610_without_resetting_its_selectors(string member, string selector)
    {
        var picture = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "input", "imagelist", "pictures", "r16.bmp");
        var result = await ContainerRuntimeHarness.RunSubMain(Form, $$"""
            Sub Main()
                Dim a, h
                Load Form1
                Form1.ImageList1.ListImages.Add , , LoadPicture("{{picture}}")
                Set Form1.ListView1.{{member}} = Form1.ImageList1
                Set a = Form1.ListView1.ListItems.Add
                Set h = Form1.ListView1.ColumnHeaders.Add
                {{selector}} = 1
                On Error Resume Next
                Set Form1.ListView1.{{member}} = Form1
                Debug.Print Err.Number, Form1.ListView1.{{member}} Is Nothing, {{selector}}
                Unload Form1
            End Sub
            """);
        result.Should().Equal(new Vb6Value(35610L), new Vb6Value(true), new Vb6Value(1));
    }

    // #9271: appending can be used immediately, even when two members and another control share the list.
    [AvaloniaFact]
    public async Task A_list_stays_locked_until_the_last_binding_is_released()
    {
        var list = new VBListView();
        var other = new VBListView();
        var images = ToolbarImageListTests.Images();
        var binding = new Vb6Value((Control)images);
        var picture = Read((ImageListImage)images.Images.Item(new(1)).Value!, "Picture");
        list.TrySetProperty("Icons", binding);
        list.TrySetProperty("SmallIcons", binding);
        other.TrySetProperty("Icons", binding);
        await images.Images.CallAsync("Add", [new(4), new("appended"), picture]);
        var item = (ListViewItem)(await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Item"), new(4)]))!.Value.Value!;
        Read(item, "Icon").Should().Be(new Vb6Value(4));
        Func<Task> insert = () => images.Images.CallAsync("Add", [new(1), new("inserted"), picture]);
        (await insert.Should().ThrowAsync<VBRunTimeException>()).Which.Error.ErrNo.Should().Be(35617);
        list.TrySetProperty("Icons", Vb6Value.Nothing);
        (await insert.Should().ThrowAsync<VBRunTimeException>()).Which.Error.ErrNo.Should().Be(35617);
        other.TrySetProperty("Icons", Vb6Value.Nothing);
        (await insert.Should().ThrowAsync<VBRunTimeException>()).Which.Error.ErrNo.Should().Be(35617);
        list.TrySetProperty("SmallIcons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        await insert();
        images.Images.Count.Should().Be(5);
    }

    // #9271: a saved empty list is available to Form_Load, and learns its dimensions from the first picture.
    [AvaloniaFact]
    public async Task Saved_empty_list_can_be_filled_in_Form_Load()
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project,
            Form.Replace("View = 3", """
                View = 3
                Icons = "ImageList1"
                SmallIcons = "ImageList1"
                ColHdrIcons = "ImageList1"
                """, StringComparison.Ordinal), new Sink())!;
        project.AddForm(form);
        var picture = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "input", "imagelist", "pictures", "g32.bmp");
        form.UpdateCode($$"""
            Private Sub Form_Load()
                ImageList1.ListImages.Add , "green", LoadPicture("{{picture}}")
                ListView1.ColumnHeaders.Add , , "Name", , , 1
                ListView1.ListItems.Add , , "Loaded", 1, "green"
            End Sub
            """);
        using var cancel = new System.Threading.CancellationTokenSource();
        var execution = System.Threading.ExecutionContext.Capture();
        HexIDE.Runtime.VBFormRuntime? window = null;
        try
        {
            var run = HexIDE.Runtime.VBLoader.RunForm(form, cancel.Token, out window);
            Dispatcher.UIThread.RunJobs();
            if (execution is not null) System.Threading.ExecutionContext.Restore(execution);
            run.IsFaulted.Should().BeFalse(run.Exception?.ToString());
            var list = window.GetVisualDescendants().OfType<VBListView>().Single();
            var images = (VBImageList)Read(list, "Icons").Value!;
            Read(list, "SmallIcons").Value.Should().BeSameAs(images);
            Read(list, "ColumnHeaderIcons").Value.Should().BeSameAs(images);
            (images.ImageWidth, images.ImageHeight).Should().Be((32, 32));
            var item = list.Items.Entries.Should().ContainSingle().Which;
            Read(item, "Icon").Should().Be(new Vb6Value(1));
            Read(item, "SmallIcon").Should().Be(new Vb6Value("green"));
            list.GetItemIconBounds(0).Size.Should().Be(new Size(32, 32));
            (await window.UnloadAsync(1)).Should().BeTrue();
            await run.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            cancel.Cancel();
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            if (execution is not null) System.Threading.ExecutionContext.Restore(execution);
        }
    }

    public static IEnumerable<TheoryDataRow<int, int, long, double>> ViewSizes()
    {
        foreach (var (width, height) in new[] { (8, 8), (24, 24), (32, 32), (32, 16) })
        foreach (var view in new[] { 0L, 1L, 2L, 3L })
        foreach (var scale in new[] { 1d, 1.5 })
            yield return new(width, height, view, scale);
    }

    // docs/vb6-fidelity-oracle/a-listviews-rows-and-places-with-pictures-of-any-size.md.
    [AvaloniaTheory]
    [MemberData(nameof(ViewSizes))]
    public async Task Image_size_drives_drawing_and_pointer_targets(int width, int height, long view, double scale)
    {
        var list = new VBListView();
        list.TrySetProperty("View", new(view));
        var images = ToolbarImageListTests.Images();
        images.ImageWidth = width;
        images.ImageHeight = height;
        list.TrySetProperty(view == 0 ? "Icons" : "SmallIcons", new Vb6Value((Control)images));
        list.TrySetProperty("ColumnHeaderIcons", new Vb6Value((Control)images));
        await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Name"), new(1800),
            Vb6Value.Missing, new(1)]);
        var rowHeight = Math.Max(14, height + 1);
        // Two 75-pixel icon lines need 150 pixels inside the border to exercise the unscrolled layout.
        var window = new Window { Content = list, Width = view switch { 1 => 62, 2 => 320, _ => 160 }, Height = view == 0 ? 160 : 155 };
        window.SetRenderScaling(scale);
        try
        {
            for (var i = 0; i < 4; i++)
                await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Item"),
                    view == 0 ? new(1) : Vb6Value.Missing, view == 0 ? Vb6Value.Missing : new(1)]);
            window.Show();
            var frame = Frame(window);
            var inset = VBProps.GetClientInset(list);
            var bounds = list.GetItemIconBounds(0);
            bounds.Size.Should().Be(new Size(width, height));
            bounds.Position.Should().Be(new Point(inset + (view == 0 ? 21 : view == 3 ? 2 : 0),
                inset + (view == 0 ? 2 : view == 3 ? height + 4 : 0)));
            var label = list.GetItemLabelBounds(0);
            if (view == 0)
            {
                label.Y.Should().Be(inset + height + 6);
                var across = (int)((list.Bounds.Width - 2 * inset) / (width + 43));
                if (across > 1)
                    (list.GetItemIconBounds(1).X - bounds.X).Should().Be(width + 43);
                (list.GetItemIconBounds(across).Y - bounds.Y).Should().Be(height + 43);
            }
            else
            {
                label.X.Should().Be(bounds.Right);
                (list.GetItemIconBounds(1).Y - bounds.Y).Should().Be(rowHeight);
            }
            var second = list.Items.Entries[1];
            second.TrySetProperty(view == 0 ? "Icon" : "SmallIcon", new("blue"));
            Frame(window).Should().NotBe(frame);
            var point = list.GetItemIconBounds(1).Center;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            list.SelectedItem.Should().BeSameAs(second);
        }
        finally { window.Close(); }
    }

    // #9271: the retained ReportIcon can be stale after replacing SmallIcons, or have no list after clearing it.
    [AvaloniaTheory]
    [InlineData("zeroLong")]
    [InlineData("fraction")]
    [InlineData("false")]
    [InlineData("staleNumber")]
    [InlineData("staleKey")]
    [InlineData("unbound")]
    public async Task Empty_and_stale_selectors_draw_nothing_and_the_row_still_takes_a_click(string kind)
    {
        var list = new VBListView();
        list.TrySetProperty("View", new(3L));
        var images = ToolbarImageListTests.Images();
        var binding = new Vb6Value((Control)images);
        list.TrySetProperty("SmallIcons", binding);
        list.TrySetProperty("ColumnHeaderIcons", binding);
        await list.Columns.CallAsync("Add", []);
        await list.Columns.CallAsync("Add", []);
        var item = (ListViewItem)(await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("First")]))!.Value.Value!;
        await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Second")]);
        var sub = (ListViewSubItem)(await item.SubItems.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Cell")]))!.Value.Value!;
        var column = list.Columns.Entries[0];
        var selector = kind switch
        {
            "zeroLong" => new Vb6Value(0L),
            "fraction" => new Vb6Value(0.4),
            "false" => new Vb6Value(false),
            "staleNumber" => new Vb6Value(2),
            "staleKey" => new Vb6Value("blue"),
            _ => new Vb6Value(1),
        };
        if (kind is "staleNumber" or "staleKey")
        {
            sub.TrySetProperty("ReportIcon", selector);
            var replacement = EmptyImages();
            var picture = Read((ImageListImage)images.Images.Item(new(1)).Value!, "Picture");
            await replacement.Images.CallAsync("Add", [Vb6Value.Missing, new("red"), picture]);
            list.TrySetProperty("SmallIcons", new Vb6Value((Control)replacement));
        }
        else if (kind == "unbound")
        {
            sub.TrySetProperty("ReportIcon", selector);
            list.TrySetProperty("SmallIcons", Vb6Value.Nothing);
        }
        else
        {
            sub.TrySetProperty("ReportIcon", selector);
            column.TrySetProperty("Icon", selector);
        }

        var window = new Window { Content = list, Width = 320, Height = 180 };
        try
        {
            window.Show();
            var before = Frame(window);
            sub.TrySetProperty("ReportIcon", Vb6Value.Variant);
            column.TrySetProperty("Icon", Vb6Value.Variant);
            Frame(window).Should().Be(before);

            var point = list.GetItemLabelBounds(1).Center;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            list.SelectedItem.Should().BeSameAs(list.Items.Entries[1]);
        }
        finally { window.Close(); }
    }

    // #9271, "After Nothing": Report and List keep the room used by their former SmallIcons.
    [AvaloniaTheory]
    [InlineData(2L)]
    [InlineData(3L)]
    public async Task Unbinding_keeps_the_row_height_and_label_indent(long view)
    {
        var list = new VBListView();
        list.TrySetProperty("View", new(view));
        list.TrySetProperty("SmallIcons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        await list.Columns.CallAsync("Add", []);
        await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("First")]);
        await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Second")]);
        list.Measure(new Size(320, 180));
        list.Arrange(new Rect(0, 0, 320, 180));
        var first = list.GetItemLabelBounds(0);

        list.TrySetProperty("SmallIcons", Vb6Value.Nothing);

        var after = list.GetItemLabelBounds(0);
        after.X.Should().Be(first.X);
        (list.GetItemLabelBounds(1).Y - after.Y).Should().Be(17);
    }

    [AvaloniaFact]
    public async Task First_append_redraws_an_already_shown_list_bound_to_an_empty_saved_ImageList()
    {
        var (root, canvas, _, _) = ContainerRuntimeHarness.Spawn(Form.Replace("View = 3", """
            View = 3
            SmallIcons = "ImageList1"
            """, StringComparison.Ordinal));
        var list = canvas.Children.OfType<VBListView>().Single();
        var images = (VBImageList)Read(list, "SmallIcons").Value!;
        await list.Columns.CallAsync("Add", []);
        await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("First")]);
        await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Second")]);
        var picture = Read((ImageListImage)ToolbarImageListTests.Images().Images.Item(new(1)).Value!, "Picture");
        var window = new Window { Content = root, Width = 400, Height = 300 };
        try
        {
            window.Show();
            var before = Frame(window);
            await images.Images.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, picture]);
            Frame(window).Should().NotBe(before);
            (list.GetItemIconBounds(1).Y - list.GetItemIconBounds(0).Y).Should().Be(17);
        }
        finally { window.Close(); }
    }

    // #9271: rounded-zero selectors are no picture for the control-array load guard as well.
    [AvaloniaFact]
    public async Task Cleared_selectors_of_any_numeric_type_do_not_refuse_a_control_array_copy()
    {
        var list = new VBListView();
        var item = (ListViewItem)(await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Item"),
            new(0L), new(0.4)]))!.Value.Value!;
        await item.SubItems.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Detail"), new(false)]);
        var copy = new VBListView();

        list.CopyTo(copy);

        copy.Items.Entries.Should().ContainSingle().Which.Caption.Should().Be("Item");
    }

    private static string Frame(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        using var bitmap = window.CaptureRenderedFrame();
        bitmap.Should().NotBeNull();
        using var stream = new MemoryStream();
        bitmap!.Save(stream, PngBitmapEncoderOptions.Default);
        return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

}
