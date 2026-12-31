using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9031 measured these five against a TextBox on the same form, native and p-code SP6.
public class ControlFontOnCommonControlsTests
{
    private const string Members = "Name Size Weight Charset Bold Italic Underline Strikethrough";
    private static readonly string[] Controls = ["StatusBar", "SSTab", "TabStrip", "TreeView", "ListView"];

    private static string FontBlock(string name, string size) => $$"""
           BeginProperty Font
              Name = "{{name}}"
              Size = {{size}}
              Charset = 0
              Weight = 400
              Italic = 0
              Underline = 0
              Strikethrough = 0
           EndProperty
        """;

    private static string Form(string kind, string font = "", string setup = "", string textFont = "") => $$"""
        VERSION 5.00
        Begin VB.Form Form1
           ClientWidth = 4800
           ClientHeight = 3900
           Begin {{(kind == "SSTab" ? "TabDlg" : "MSComctlLib")}}.{{kind}} Control1
              Height = 1500
              Width = 3600
              TabIndex = 0
              {{setup}}
        {{font}}
           End
           Begin VB.TextBox Text1
              Height = 375
              Top = 2000
              Width = 2000
              TabIndex = 1
        {{textFont}}
           End
        End
        Attribute VB_Name = "Form1"
        """.ReplaceLineEndings("\r\n");

    public static IEnumerable<object[]> Assignments() =>
        from kind in Controls
        from assignment in new[]
        {
            "Name = \"Arial\"", "Name = \"Times New Roman\"", "Name = \"No Such Font\"", "Name = \"\"",
            "Name = 5", "Name = True", "Name = Empty", "Name = Null", "Name = CVErr(5)",
            "Size = 0.5", "Size = 1", "Size = 8.4", "Size = 9", "Size = 10.3", "Size = 12", "Size = 14",
            "Size = 18", "Size = 24", "Size = 3000", "Size = CCur(11)", "Size = CDate(11)", "Size = \"12\"",
            "Size = 0", "Size = -1", "Size = Empty", "Size = True", "Size = 70000", "Size = \"abc\"", "Size = Null",
            "Size = CVErr(5)", "Bold = True", "Bold = False", "Bold = 5", "Bold = 0.4", "Bold = \"True\"",
            "Bold = \"x\"", "Bold = Null", "Italic = True", "Italic = False", "Italic = Null",
            "Underline = True", "Underline = False", "Underline = Null", "Strikethrough = True",
            "Strikethrough = False", "Strikethrough = Null", "Weight = 400", "Weight = 500", "Weight = 700",
            "Weight = 1001", "Weight = Null", "Charset = 0", "Charset = 2", "Charset = 20", "Charset = 128",
            "Charset = 161", "Charset = 256",
        }
        select new object[] { kind, assignment };

    [AvaloniaTheory]
    [MemberData(nameof(Assignments))]
    public async Task Font_members_follow_TextBox(string kind, string assignment)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form(kind));
        async Task<string[]> Apply(string control)
        {
            try
            {
                return await Run($"""
                    On Error Resume Next
                    {control}.Font.{assignment}
                    Debug.Print Err.Number
                    """ + "\r\n" + State(control + ".Font"));
            }
            catch (NotImplementedException)
            {
                // Include all eight members after a refusal to catch changes made before it.
                return ["refused", .. await Run(State(control + ".Font"))];
            }
        }

        async Task<string[]> Run(string code) => (await ContainerRuntimeHarness.Run(ctx, env, code.ReplaceLineEndings("\r\n") + "\r\n"))
            .Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? "").ToArray();

        var expected = await Apply("Text1");
        (await Apply("Control1")).Should().Equal(expected);
    }

    private static string State(string font) =>
        "Debug.Print " + string.Join(", ", Members.Split(' ').Select(member => $"{font}.{member}"));

    [AvaloniaTheory]
    [InlineData("StatusBar", 8.25)]
    [InlineData("SSTab", 19.5)]
    [InlineData("TabStrip", 19.5)]
    [InlineData("TreeView", 19.5)]
    [InlineData("ListView", 8.25)]
    public async Task Set_shares_the_object_and_Nothing_follows_the_control_rule(string kind, double afterNothing)
    {
        // The StatusBar oracle and the ListView section of a-controls-font-object.md record a reset.
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form(kind));
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Dim o As Object
            Set o = Control1
            Set Control1.Font = Text1.Font
            o.Font.Size = 20
            Debug.Print Text1.Font.Size, o.Font Is Text1.Font
            Dim f As New StdFont
            Set o.Font = f
            f.Size = 20
            Debug.Print o.Font.Size, o.Font Is f
            Set o.Font = Nothing
            Debug.Print o.Font.Size, Text1.Font.Size
            """.ReplaceLineEndings("\r\n") + "\r\n");
        values.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)).Should()
            .Equal("19.5", "True", "19.5", "True", afterNothing.ToString(CultureInfo.InvariantCulture), "19.5");
    }

    [AvaloniaTheory]
    [InlineData("StatusBar")]
    [InlineData("SSTab")]
    [InlineData("TabStrip")]
    [InlineData("TreeView")]
    [InlineData("ListView")]
    public async Task CallByName_reaches_Font_and_the_short_names_raise_438(string kind)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form(kind));
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Dim o As Object, f As Object
            Set o = Control1
            CallByName o, "Font", vbSet, Text1.Font
            Set f = CallByName(o, "Font", vbGet)
            Debug.Print f Is Text1.Font
            f.Italic = True
            Debug.Print o.Font.Italic
            On Error Resume Next
            Debug.Print o.FontName
            Debug.Print Err.Number
            Err.Clear
            o.FontSize = 14
            Debug.Print Err.Number
            Err.Clear
            Debug.Print CallByName(o, "FontBold", vbGet)
            Debug.Print Err.Number
            """.ReplaceLineEndings("\r\n") + "\r\n");
        values.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)).Should()
            .Equal("True", "True", "438", "438", "438");
    }

    [AvaloniaTheory]
    [InlineData("StatusBar")]
    [InlineData("SSTab")]
    [InlineData("TabStrip")]
    [InlineData("TreeView")]
    [InlineData("ListView")]
    public async Task Saved_Font_is_read_by_runtime_and_designer(string kind)
    {
        var source = Form(kind, FontBlock("Arial", "12"));
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source);
        var values = await ContainerRuntimeHarness.Run(ctx, env, State("Control1.Font") + "\r\n");
        values.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)).Should()
            .Equal("Arial", "12", "400", "0", "False", "False", "False", "False");

        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source, new Sink())!;
        var instance = form.Components.Single(c => c.BaseClass.Name == kind);
        var preview = ((HexIDE.Runtime.Components.ComponentBaseClass)instance.BaseClass).InstantiateForDesigner(instance);
        AttachedProperties.GetFont(preview).Should().Be(new VBFont("Arial", 12));
    }

    public static TheoryData<string, string, string, int> Geometry()
    {
        var rows = new TheoryData<string, string, string, int>();
        foreach (var kind in Controls)
        {
            rows.Add(kind, "Arial", "12", 18);
            rows.Add(kind, "MS Sans Serif", "14.25", 24);
            rows.Add(kind, "Arial", "15.75", 24);
            rows.Add(kind, "MS Sans Serif", "24", 37);
        }
        return rows;
    }

    // The heights and the 18-pixel Report baseline are the table in #9031.
    // #9308/#9316 correct Report to line height plus four for the header and plus one for rows.
    [AvaloniaTheory]
    [MemberData(nameof(Geometry))]
    public async Task Layout_follows_the_font_and_returns_to_its_default(string kind, string name, string size, int line)
    {
        var (canvas, window, ctx, env) = ContainerRuntimeHarness.Laid(Form(kind, textFont: FontBlock(name, size)));
        try
        {
            var control = ContainerRuntimeHarness.Child(canvas, "Control1");
            await Run(kind switch
            {
                "StatusBar" => """
                    Control1.Panels(1).MinWidth = 30
                    Control1.Panels(1).Text = "MMMMMMMMMMMM"
                    Control1.Panels(1).AutoSize = 2
                    """,
                "ListView" => """
                    Control1.View = 3
                    Control1.ColumnHeaders.Add , , "Name", 1500
                    Control1.ListItems.Add , , "One"
                    Control1.ListItems.Add , , "Two"
                    """,
                _ => "",
            });

            var before = await GeometryOf(kind);
            await Run("Set Control1.Font = Text1.Font");
            var grown = await GeometryOf(kind);
            switch (kind)
            {
                case "StatusBar":
                    grown[0].Should().Be(before[0]);
                    grown[1].Should().BeGreaterThan(before[1]);
                    await Run("Control1.Panels(1).MinWidth = 6000");
                    (await GeometryOf(kind))[1].Should().BeApproximately(6000, 1);
                    await Run("Control1.Panels(1).MinWidth = 30");
                    break;
                case "SSTab":
                    grown.Should().Equal(before);
                    break;
                case "TabStrip":
                    before.Should().Equal(18, 21, 21);
                    grown.Should().Equal(line + 5, line + 8, line + 8);
                    break;
                case "TreeView":
                    before.Should().Equal(6);
                    grown.Should().Equal(line switch { 18 => 4, 24 => 3, 37 => 2, _ => 6 });
                    break;
                case "ListView":
                    before.Should().Equal(17, 14);
                    grown.Should().Equal(line + 4, line + 1);
                    break;
            }
            await Run("Dim original As New StdFont: Set Control1.Font = original");
            (await GeometryOf(kind)).Should().Equal(before);

            async Task<List<Vb6Value>> Run(string code) => await ContainerRuntimeHarness.Run(ctx, env,
                code.ReplaceLineEndings("\r\n") + "\r\n");

            async Task<double[]> GeometryOf(string target)
            {
                window.UpdateLayout();
                if (control is VBListView list)
                {
                    var first = list.GetItemLabelBounds(0);
                    var second = list.GetItemLabelBounds(1);
                    return [first.Y - VBProps.GetClientInset(list) - 1, second.Y - first.Y];
                }
                var values = await Run(target switch
                {
                    "StatusBar" => "Debug.Print Control1.Height, Control1.Panels(1).Width",
                    "SSTab" => "Debug.Print Control1.Height, Control1.TabHeight",
                    "TabStrip" => """
                        Control1.Style = 0
                        Debug.Print CInt(Control1.Tabs(1).Height / 15)
                        Control1.Style = 1
                        Debug.Print CInt(Control1.Tabs(1).Height / 15)
                        Control1.Style = 2
                        Debug.Print CInt(Control1.Tabs(1).Height / 15)
                        Control1.Style = 0
                        """,
                    _ => "Debug.Print Control1.GetVisibleCount()",
                });
                return values.Select(v => Convert.ToDouble(v.Value, CultureInfo.InvariantCulture)).ToArray();
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("TreeView")]
    [InlineData("ListView")]
    public async Task An_open_label_editor_follows_the_Font_without_losing_its_selection(string kind)
    {
        var (canvas, window, ctx, env) = ContainerRuntimeHarness.Laid(Form(kind,
            textFont: FontBlock("Arial", "15.75")));
        try
        {
            var setup = kind == "TreeView" ? """
                Set item = Control1.Nodes.Add(, , , "One")
                Set Control1.SelectedItem = item
                """ : """
                Control1.View = 3
                Control1.ColumnHeaders.Add , , "Name"
                Set item = Control1.ListItems.Add(, , "One")
                Set Control1.SelectedItem = item
                """;
            var control = ContainerRuntimeHarness.Child(canvas, "Control1");
            control.Focus().Should().BeTrue();
            await ContainerRuntimeHarness.Run(ctx, env, (setup + "\nControl1.StartLabelEdit\n").ReplaceLineEndings("\r\n"));
            var editor = control.GetVisualDescendants().OfType<TextBox>().Single();
            var originalHeight = editor.Height;
            await ContainerRuntimeHarness.Run(ctx, env, "Set Control1.Font = Text1.Font\r\n");
            control.GetVisualDescendants().OfType<TextBox>().Should().ContainSingle().Which.Should().BeSameAs(editor);
            editor.FontSize.Should().Be(21);
            editor.Height.Should().BeGreaterThan(originalHeight);
            editor.SelectedText.Should().Be("One");
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.UpdateLayout();
            control.GetVisualDescendants().OfType<TextBox>().Should().BeEmpty();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Two_common_controls_can_share_the_form_Font_before_the_form_is_shown()
    {
        var source = Form("TreeView").Replace("   Begin VB.TextBox Text1",
            "   Begin MSComctlLib.ListView List1\r\n      Width = 600\r\n      Height = 600\r\n   End\r\n   Begin VB.TextBox Text1")
            + "\r\n" + """
            Private Sub Form_Load()
                Set Control1.Font = Me.Font
                Set List1.Font = Control1.Font
                List1.Font.Size = 14
                Debug.Print Me.Font.Size, Control1.Font.Size, List1.Font Is Me.Font
            End Sub
            """.ReplaceLineEndings("\r\n") + "\r\n";

        var values = await ContainerRuntimeHarness.RunSubMain(source, """
            Sub Main()
                Load Form1
                Debug.Print Form1.Visible
                Form1.Control1.Font.Italic = True
                Debug.Print Form1.List1.Font.Italic, Form1.Font.Italic
                Unload Form1
            End Sub
            """);
        values.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)).Should()
            .Equal("13.5", "13.5", "True", "False", "True", "True");
    }

    [AvaloniaTheory]
    [InlineData("StatusBar")]
    [InlineData("SSTab")]
    [InlineData("TabStrip")]
    [InlineData("TreeView")]
    [InlineData("ListView")]
    public async Task Let_of_a_Font_sets_the_name_without_sharing_the_reference(string kind)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form(kind, textFont: FontBlock("Arial", "12")));
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Control1.Font = Text1.Font
            Debug.Print Control1.Font.Name, Control1.Font Is Text1.Font
            """.ReplaceLineEndings("\r\n") + "\r\n");
        values.Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)).Should().Equal("Arial", "False");
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task An_icon_label_grows_and_returns_with_its_font(int view)
    {
        var (canvas, window, ctx, env) = ContainerRuntimeHarness.Laid(Form("ListView", textFont: FontBlock("Arial", "15.75")));
        try
        {
            await ContainerRuntimeHarness.Run(ctx, env, $"Control1.View = {view}\r\nControl1.ListItems.Add , , \"One\"\r\n");
            var list = (VBListView)ContainerRuntimeHarness.Child(canvas, "Control1");
            var original = list.GetItemLabelBounds(0);
            await ContainerRuntimeHarness.Run(ctx, env, "Set Control1.Font = Text1.Font\r\n");
            list.GetItemLabelBounds(0).Height.Should().Be(original.Height + 11);
            await ContainerRuntimeHarness.Run(ctx, env, "Set Control1.Font = Nothing\r\n");
            list.GetItemLabelBounds(0).Should().Be(original);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public async Task TreeView_pointer_hits_follow_the_new_row_height(double scaling)
    {
        var (canvas, window, ctx, env) = ContainerRuntimeHarness.Laid(Form("TreeView", textFont: FontBlock("Arial", "15.75")));
        window.SetRenderScaling(scaling);
        try
        {
            await ContainerRuntimeHarness.Run(ctx, env, """
                Control1.LabelEdit = 1
                Control1.Nodes.Add , , , "First"
                Control1.Nodes.Add , , , "Second"
                """.ReplaceLineEndings("\r\n") + "\r\n");
            var tree = (VBTreeView)ContainerRuntimeHarness.Child(canvas, "Control1");
            Click(4);
            tree.Nodes.SelectedItem!.Text.Should().Be("Second");
            await ContainerRuntimeHarness.Run(ctx, env, "Set Control1.Font = Text1.Font\r\n");
            Click(15);
            tree.Nodes.SelectedItem!.Text.Should().Be("First");

            void Click(int x)
            {
                window.UpdateLayout();
                var point = tree.TranslatePoint(new Point(tree.ClientEdge + x, tree.ClientEdge + 20), window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
            }
        }
        finally { window.Close(); }
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) { }
    }

    [AvaloniaTheory]
    [InlineData("StatusBar", "Style = 1", "Control1.SimpleText = \"HHH\"", 7, 2, 105, 70)]
    [InlineData("SSTab", "", "Control1.Caption = \"HHH\"", 5, 0, 70, 19)]
    [InlineData("TabStrip", "", "Control1.Tabs(1).Caption = \"HHH\"", 6, 3, 42, 26)]
    [InlineData("TreeView", "", "Control1.Nodes.Add , , , \"HHH\"", 4, 2, 95, 23)]
    [InlineData("ListView", "View = 3", "Control1.ColumnHeaders.Add , , \"HHH\", 1500", 10, 6, 90, 19)]
    public async Task Runtime_Font_Size_increases_the_drawn_ink(string kind, string setup, string text,
        int x, int y, int width, int height)
    {
        var (canvas, window, ctx, env) = ContainerRuntimeHarness.Laid(Form(kind, FontBlock("Arial", "8.25"), setup));
        try
        {
            await ContainerRuntimeHarness.Run(ctx, env, text + "\r\n");
            var control = ContainerRuntimeHarness.Child(canvas, "Control1");
            var before = InkHeight();
            var values = await ContainerRuntimeHarness.Run(ctx, env,
                "Control1.Font.Size = 14.25\r\nDebug.Print Control1.Font.Size\r\n");
            values.Should().ContainSingle().Which.Value.Should().Be(14.25m);
            InkHeight().Should().BeGreaterThan(before);
            await ContainerRuntimeHarness.Run(ctx, env, "Control1.Font.Size = 8.25\r\n");
            InkHeight().Should().Be(before);

            int InkHeight()
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(240, 100));
                bitmap.Render(control);
                var stride = width * 4;
                var pixels = new byte[stride * height];
                var buffer = Marshal.AllocHGlobal(pixels.Length);
                try
                {
                    bitmap.CopyPixels(new PixelRect(x, y, width, height), buffer, pixels.Length, stride);
                    Marshal.Copy(buffer, pixels, 0, pixels.Length);
                }
                finally { Marshal.FreeHGlobal(buffer); }
                return Enumerable.Range(0, height).Count(row =>
                    Enumerable.Range(0, width).Any(column =>
                        pixels.AsSpan(row * stride + column * 4, 3).IndexOfAnyInRange((byte)70, byte.MaxValue) < 0
                        && pixels[row * stride + column * 4 + 3] > 128));
            }
        }
        finally { window.Close(); }
    }
}
