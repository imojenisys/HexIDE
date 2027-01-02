using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Imaging;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native, p-code and IDE: https://github.com/hexide-io/HexIDE/issues/7566
public class SSTabSavedPictureTests : WindowTestFixture
{
    private const string EmptyRecordHex = "180000000452E30B918FCE119DE300AA004BB8516C74000000000000";
    private const string PictureLine = """TabPicture(1) = "Form1.frx":0000""";

    private static string Form(string properties = "", string otherControl = "") => $$"""
        VERSION 5.00
        Begin VB.Form Form1
           Begin TabDlg.SSTab SSTab1
              Width = 4995
              Height = 3195
              TabHeight = 1000
              {{properties}}
           End
           {{otherControl}}
        End
        Attribute VB_Name = "Form1"
        """;

    private static byte[] BitmapFile(int size)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0x4d42); writer.Write(54 + size * size * 3); writer.Write(0); writer.Write(54);
        writer.Write(40); writer.Write(size); writer.Write(size); writer.Write((ushort)1); writer.Write((ushort)24);
        writer.Write(new byte[24]);
        for (var i = 0; i < size * size; i++)
        {
            writer.Write((byte)0);
            writer.Write((byte)(size == 24 ? 255 : 0));
            writer.Write((byte)(size == 16 ? 255 : 0));
        }
        return stream.ToArray();
    }

    private static byte[] Record(byte[] file)
    {
        var empty = Convert.FromHexString(EmptyRecordHex);
        return [.. BitConverter.GetBytes(24 + file.Length), .. empty[4..24], .. BitConverter.GetBytes(file.Length), .. file];
    }

    private static byte[] BorderedBitmap(int size)
    {
        var file = BitmapFile(size);
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var edge = x == 0 || x == size - 1 || y == 0 || y == size - 1;
            var corner = x == 0 && y == 0;
            var at = 54 + ((size - 1 - y) * size + x) * 3;
            file[at] = corner ? (byte)0 : (byte)255;
            file[at + 1] = corner ? (byte)255 : (byte)0;
            file[at + 2] = edge ? (byte)0 : (byte)255;
        }
        return file;
    }

    public static TheoryData<int, double, bool, bool> CroppedPictures()
    {
        var rows = new TheoryData<int, double, bool, bool>();
        foreach (var showing in new[] { 1, 2 })
        foreach (var scaling in new[] { 1d, 1.5d })
        foreach (var designer in new[] { false, true })
        foreach (var saved in new[] { false, true })
            rows.Add(showing, scaling, designer, saved);
        return rows;
    }

    // #7940, in-box-controls-the-sstab.md, "A tab's picture saved in the form's .frx": the counts
    // are for both pictures together at 96 dpi. At 150% sample the same logical pixels.
    [AvaloniaTheory]
    [MemberData(nameof(CroppedPictures))]
    public async Task TallPicturesShowTheirMiddleRows(int showing, double scaling, bool designer, bool saved)
    {
        var small = BorderedBitmap(16);
        var large = BorderedBitmap(24);
        var record = Record(small);
        var source = Form($"Tab = {showing}\n" + (saved ? PictureLine + $"\nTabPicture(2) = \"Form1.frx\":{record.Length:X4}" : ""))
            .Replace("TabHeight = 1000", "TabHeight = 520", StringComparison.Ordinal)
            .Replace("Width = 4995", "Width = 4500", StringComparison.Ordinal);
        var frx = saved ? FrxDeserializer.Read([.. record, .. Record(large)], source) : null;

        Control content;
        VBSSTab tab;
        if (designer)
        {
            var definition = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "Probe"),
                source, new Sink(), frxBlobs: frx)!;
            tab = (VBSSTab)SSTabComponentClass.Instance.InstantiateForDesigner(
                definition.Components.Single(c => c.BaseClass is SSTabComponentClass));
            tab.Width = 300;
            tab.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            if (!saved)
            {
                tab.TabPicture(1, PanelPicture.FromFile(small));
                tab.TabPicture(2, PanelPicture.FromFile(large));
            }
            content = tab;
        }
        else
        {
            var (root, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(source, frx);
            tab = (VBSSTab)ContainerRuntimeHarness.Child(canvas, "SSTab1");
            if (!saved)
            {
                using var files = new LoadPictureFileTests.Pictures();
                var smallPath = files.Write("small.bmp", small);
                var largePath = files.Write("large.bmp", large);
                await ContainerRuntimeHarness.Run(ctx, env, $"""
                    Set SSTab1.TabPicture(1) = LoadPicture("{smallPath}")
                    Set SSTab1.TabPicture(2) = LoadPicture("{largePath}")
                    """);
            }
            content = root;
        }
        tab.Tab.Should().Be(showing);
        var window = new Window { Width = 400, Height = 300, Content = content };
        try
        {
            window.SetRenderScaling(scaling);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var images = tab.GetVisualDescendants().OfType<Image>().ToArray();
            images.Should().HaveCount(2);
            foreach (var image in images)
                RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            using var frame = window.CaptureRenderedFrame()!;
            using var buffer = frame.Lock();
            var bytes = new byte[buffer.RowBytes * buffer.Size.Height];
            Marshal.Copy(buffer.Address, bytes, 0, bytes.Length);
            var bgra = buffer.Format == PixelFormat.Bgra8888;
            var (magenta, blue, green) = (0, 0, 0);
            foreach (var image in images)
            {
                var origin = image.TranslatePoint(default, window)!.Value;
                for (var y = 0; y < image.Height; y++)
                {
                    var screenY = (int)Math.Floor((origin.Y + y + 0.5) * scaling);
                    if (screenY < 0)
                        continue;
                    for (var x = 0; x < image.Width; x++)
                    {
                        var screenX = (int)Math.Floor((origin.X + x + 0.5) * scaling);
                        var at = screenY * buffer.RowBytes + screenX * 4;
                        var colors = (bytes[at + (bgra ? 2 : 0)], bytes[at + 1], bytes[at + (bgra ? 0 : 2)]);
                        switch (colors)
                        {
                            case (255, 0, 255): magenta++; break;
                            case (0, 0, 255): blue++; break;
                            case (0, 255, 0): green++; break;
                        }
                    }
                }
            }
            (magenta, blue, green).Should().Be((592, 95, 1));
        }
        finally { window.Close(); }
    }

    private static byte[] Capture(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        frame.Should().NotBeNull();
        using var bytes = new MemoryStream();
        frame!.Save(bytes, PngBitmapEncoderOptions.Default);
        return bytes.ToArray();
    }

    [AvaloniaTheory]
    [InlineData(16, 0, 1)]
    [InlineData(16, 1, 1)]
    [InlineData(24, 0, 2)]
    [InlineData(24, 1, 2)]
    public async Task SavedAndAssignedPicturesDrawTheSameStrip(int size, int showing, int index)
    {
        var bitmap = BitmapFile(size);
        var source = Form($"""TabPicture({index}) = "Form1.frx":0000""");
        var (root, _, ctx, env) = ContainerRuntimeHarness.Spawn(source, FrxDeserializer.Read(Record(bitmap), source));
        using var files = new LoadPictureFileTests.Pictures();
        var path = files.Write("tab.bmp", bitmap);
        await ContainerRuntimeHarness.Run(ctx, env, $"SSTab1.Tab = {showing}");
        var window = new Window { Width = 400, Height = 300, Content = root };
        window.Show();
        try
        {
            var saved = Capture(window);
            await ContainerRuntimeHarness.Run(ctx, env, $"""Set SSTab1.TabPicture({index}) = LoadPicture("{path}")""");
            Capture(window).Should().Equal(saved, "a saved picture draws just like the same runtime assignment");
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task SavedPicturesReadBackAndClearingOneLeavesTheOther()
    {
        var first = Record(BitmapFile(16));
        var source = Form(PictureLine + $"\nTabPicture(2) = \"Form1.frx\":{first.Length:X4}");
        var (_, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(source,
            FrxDeserializer.Read([.. first, .. Record(BitmapFile(24))], source));
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Debug.Print SSTab1.TabPicture(1).Type
            Debug.Print SSTab1.TabPicture(1).Width
            Debug.Print SSTab1.TabPicture(1).Height
            Debug.Print SSTab1.TabPicture(2).Type
            Debug.Print SSTab1.TabPicture(2).Width
            Debug.Print SSTab1.TabPicture(2).Height
            Set SSTab1.TabPicture(1) = Nothing
            Debug.Print SSTab1.TabPicture(1).Type
            Debug.Print SSTab1.TabPicture(1).Width
            Debug.Print SSTab1.TabPicture(1).Height
            Debug.Print SSTab1.TabPicture(2).Type
            Debug.Print SSTab1.TabPicture(2).Width
            Debug.Print SSTab1.TabPicture(2).Height
            """);
        values.Select(v => v.Value).Should().Equal((short)1, 423L, 423L, (short)1, 635L, 635L,
            (short)0, 0L, 0L, (short)1, 635L, 635L);
        var tab = (VBSSTab)ContainerRuntimeHarness.Child(canvas, "SSTab1");
        tab.TabPicture(2).Limit.Should().Be(PictureLimits.Run);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task AnAbsentOrEmptyRecordReadsAsAnEmptyPicture(int index)
    {
        var source = Form(PictureLine);
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source,
            FrxDeserializer.Read(Convert.FromHexString(EmptyRecordHex), source));
        var values = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Set p = SSTab1.TabPicture({index})
            Debug.Print p.Handle
            Debug.Print p.Type
            Debug.Print p.Width
            Debug.Print p.Height
            """);
        values.Select(v => v.Value).Should().Equal(0L, (short)0, 0L, 0L);
    }

    [AvaloniaFact]
    public async Task ClearingASavedPictureLeavesAnEmptyHandle()
    {
        var source = Form(PictureLine);
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source,
            FrxDeserializer.Read(Record(BitmapFile(16)), source));
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Set SSTab1.TabPicture(1) = Nothing
            Set p = SSTab1.TabPicture(1)
            Debug.Print p.Handle
            """);
        values.Single().Value.Should().Be(0L);
    }

    [AvaloniaFact]
    public void EmptyRecordsLeaveTheStripUnchanged()
    {
        var source = Form(PictureLine);
        var (plain, _, _, _) = ContainerRuntimeHarness.Spawn(Form());
        var (empty, _, _, _) = ContainerRuntimeHarness.Spawn(source,
            FrxDeserializer.Read(Convert.FromHexString(EmptyRecordHex), source));
        var window = new Window { Width = 400, Height = 300, Content = plain };
        window.Show();
        try
        {
            var expected = Capture(window);
            window.Content = empty;
            Capture(window).Should().Equal(expected);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BrokenRecordsDrawNoPictureLikeAnImage(bool missingOffset)
    {
        var source = Form(PictureLine, """
            Begin VB.Image Image1
               Left = 6000
               Width = 240
               Height = 240
               Picture = "Form1.frx":001B
            End
            """);
        var bytes = Record(BitmapFile(16))[..27];
        var companion = missingOffset ? new byte[] { 0 } : [.. bytes, .. bytes];
        if (missingOffset)
            source = source.Replace("\"Form1.frx\":0000", "\"Form1.frx\":2000");
        var (root, canvas, _, _) = ContainerRuntimeHarness.Spawn(source, FrxDeserializer.Read(companion, source));
        var window = new Window { Width = 500, Height = 300, Content = root };
        window.Show();
        try
        {
            Capture(window);
            var tab = (VBSSTab)ContainerRuntimeHarness.Child(canvas, "SSTab1");
            var image = (VBImage)ContainerRuntimeHarness.Child(canvas, "Image1");
            tab.TabPicture(1).Bitmap.Should().BeNull();
            image.PictureOutcome.Should().Be(HexIDE.Imaging.PictureDecodeOutcome.Undecodable);
        }
        finally { window.Close(); }
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DesignerPicturesUseThePreviewLimit(bool inUserControl)
    {
        var source = Form(PictureLine);
        if (inUserControl)
            source = source.Replace("VB.Form Form1", "VB.UserControl Form1");
        var project = new ProjectDefinition(VBProjectType.EXE, "Probe");
        var definition = new FormDeserializer().Deserialize(project, source, new Sink(),
            FrxDeserializer.Read(Record(BitmapFile(16)), source))!;
        Control visual;
        if (inUserControl)
        {
            var component = UserControlComponentClass.ForModule("Probe.Form1", definition,
                new Dictionary<string, ComponentBaseClass>());
            visual = component.InstantiateForDesigner(new ComponentInstance(component, "Control1"));
        }
        else
        {
            var tab = definition.Components.Single(c => c.BaseClass is SSTabComponentClass);
            visual = SSTabComponentClass.Instance.InstantiateForDesigner(tab);
        }

        var window = new Window { Width = 400, Height = 300, Content = visual };
        window.Show();
        try
        {
            Capture(window);
            var tab = visual.GetSelfAndVisualDescendants().OfType<VBSSTab>().Single();
            tab.TabPicture(1).Limit.Should().Be(PictureLimits.Preview);
            tab.TabPicture(1).Bitmap!.PixelSize.Width.Should().Be(16);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ARunningFormDrawsWithTheRunLimit()
    {
        var source = Form(PictureLine);
        var project = new ProjectDefinition(VBProjectType.EXE, "Probe");
        var form = new FormDeserializer().Deserialize(project, source, new Sink(),
            FrxDeserializer.Read(Record(BitmapFile(16)), source))!;
        project.AddForm(form);
        using var cancellation = new CancellationTokenSource();
        VBLoader.RunForm(form, cancellation.Token, out var window);
        try
        {
            Capture(window);
            var tab = window.GetVisualDescendants().OfType<VBSSTab>().Single();
            tab.TabPicture(1).Limit.Should().Be(PictureLimits.Run);
            tab.TabPicture(1).Bitmap!.PixelSize.Width.Should().Be(16);
        }
        finally { cancellation.Cancel(); }
    }

    [AvaloniaFact]
    public async Task AnUndecodablePictureKeepsItsIdentityAndHandleWhenAssigned()
    {
        var source = Form(PictureLine);
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(source,
            FrxDeserializer.Read(Record("BM"u8.ToArray()), source));
        var values = await ContainerRuntimeHarness.Run(ctx, env, """
            Set picture = SSTab1.TabPicture(1)
            Debug.Print SSTab1.TabPicture(1) Is SSTab1.TabPicture(1)
            Set SSTab1.TabPicture(1) = SSTab1.TabPicture(1)
            Set SSTab1.TabPicture(0) = SSTab1.TabPicture(1)
            Debug.Print SSTab1.TabPicture(1) Is picture
            Debug.Print SSTab1.TabPicture(0) Is picture
            Debug.Print picture.Handle <> 0
            Debug.Print SSTab1.TabPicture(0).Handle = picture.Handle
            Debug.Print picture.Type
            Debug.Print picture.Width
            Debug.Print picture.Height
            """);
        // #9348 supervisor comment: an undecodable picture still holds a picture and has a nonzero Handle.
        values.Select(v => v.Value).Should().Equal(true, true, true, true, true, (short)0, 0L, 0L);
    }

    [AvaloniaTheory]
    [InlineData(1, null)]
    [InlineData(0, null)]
    [InlineData(0, "Nothing")]
    [InlineData(0, "LoadPicture")]
    public void ReassigningAnUndecodablePictureKeepsItsDrawingRefusal(int destination, string? replacement)
    {
        using var files = new LoadPictureFileTests.Pictures();
        var path = files.Write("replacement.bmp", BitmapFile(16));
        var replace = replacement == "LoadPicture" ? $"LoadPicture(\"{path}\")" : replacement;
        var source = Form(PictureLine) + "\n" + $$"""
            Private Sub Form_Load()
                SSTab1.TabVisible(1) = False
                Set SSTab1.TabPicture({{destination}}) = SSTab1.TabPicture(1)
                {{(replace is null ? "" : $"Set SSTab1.TabPicture({destination}) = {replace}")}}
            End Sub

            Private Sub Reveal()
                SSTab1.TabVisible(1) = True
            End Sub
            """;
        var project = new ProjectDefinition(VBProjectType.EXE, "Probe");
        var form = new FormDeserializer().Deserialize(project, source, new Sink(),
            FrxDeserializer.Read(Record("BM"u8.ToArray()), source))!;
        project.AddForm(form);
        using var cancellation = new CancellationTokenSource();
        var faults = new System.Collections.Generic.List<Exception>();
        void RecordFault(VBWindowContext context, Exception fault)
        {
            if (ReferenceEquals(context.FormDefinition, form))
                faults.Add(fault);
        }

        VBWindowContext.Faulted += RecordFault;
        try
        {
            VBLoader.RunForm(form, cancellation.Token, out var window);
            faults.Should().BeEmpty("the assignment completes before drawing");
            if (destination == 1)
            {
                Capture(window);
                Dispatcher.UIThread.RunJobs();
                faults.Should().BeEmpty("the tab is still hidden");
                window.Context.ExecuteSub("Reveal");
            }
            Capture(window);
            Dispatcher.UIThread.RunJobs();
            if (replacement is null)
                faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
                    .Which.Message.Should().EndWith("(#4882)");
            else
            {
                faults.Should().BeEmpty();
                var picture = window.GetVisualDescendants().OfType<VBSSTab>().Single().TabPicture(destination);
                (picture.Bitmap?.PixelSize.Width ?? 0).Should().Be(replacement == "Nothing" ? 0 : 16);
            }
        }
        finally
        {
            VBWindowContext.Faulted -= RecordFault;
            cancellation.Cancel();
        }
    }

    // #8073: assigning a saved tab picture carries the same refusal to the control that draws it.
    [AvaloniaTheory]
    [InlineData("Image", false, false, false)]
    [InlineData("Image", true, false, false)]
    [InlineData("PictureBox", false, false, false)]
    [InlineData("PictureBox", true, false, false)]
    [InlineData("Image", true, true, false)]
    [InlineData("PictureBox", true, true, false)]
    [InlineData("Image", true, false, true)]
    [InlineData("PictureBox", true, false, true)]
    public void A_saved_picture_refuses_where_the_copy_is_drawn(string control, bool hidden, bool copyBack, bool inFrame)
    {
        var copy = copyBack ? """
            Dim picture As Object
            Set picture = Destination.Picture
            Set SSTab1.TabPicture(2) = picture
            """ : "";
        var destination = $$"""
            Begin VB.{{control}} Destination
               Left = {{(inFrame ? 120 : 6000)}}
               Top = {{(inFrame ? 360 : 0)}}
               Width = 600
               Height = 600
               Visible = {{(hidden && !inFrame ? 0 : -1)}}
            End
            """;
        if (inFrame)
            destination = $$"""
                Begin VB.Frame Frame1
                   Left = 6000
                   Width = 1500
                   Height = 1500
                   Visible = 0
                   {{destination}}
                End
                """;
        var reveal = copyBack ? "SSTab1.TabVisible(2) = True" : $"{(inFrame ? "Frame1" : "Destination")}.Visible = True";
        var source = Form(PictureLine, destination) + "\n" + $$"""
            Private Sub Form_Load()
                SSTab1.TabVisible(1) = False
                SSTab1.TabVisible(2) = False
                Set Destination.Picture = SSTab1.TabPicture(1)
                {{copy}}
            End Sub

            Private Sub Reveal()
                {{reveal}}
            End Sub
            """;
        var project = new ProjectDefinition(VBProjectType.EXE, "Probe");
        var form = new FormDeserializer().Deserialize(project, source, new Sink(),
            FrxDeserializer.Read(Record("BM"u8.ToArray()), source))!;
        project.AddForm(form);
        using var cancellation = new CancellationTokenSource();
        var faults = new List<Exception>();
        void RecordFault(VBWindowContext context, Exception fault)
        {
            if (ReferenceEquals(context.FormDefinition, form))
                faults.Add(fault);
        }

        VBWindowContext.Faulted += RecordFault;
        try
        {
            VBLoader.RunForm(form, cancellation.Token, out var window);
            faults.Should().BeEmpty("assigning the picture does not draw it");
            Capture(window);
            Dispatcher.UIThread.RunJobs();
            if (hidden)
            {
                faults.Should().BeEmpty("both the source and the destination are hidden");
                window.Context.ExecuteSub("Reveal");
                Capture(window);
                Dispatcher.UIThread.RunJobs();
            }
            faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
                .Which.Message.Should().Be("HexIDE can't read this picture's file (#4882)");
        }
        finally
        {
            VBWindowContext.Faulted -= RecordFault;
            cancellation.Cancel();
        }
    }

    [AvaloniaTheory]
    [InlineData(false, false, "(#4882)")]
    [InlineData(true, false, "(#4882)")]
    [InlineData(true, true, "(#6525)")]
    public void AnUndecodablePictureRefusesOnlyWhenDrawn(bool hideAtLoad, bool cursor, string issue)
    {
        var source = Form(PictureLine);
        if (hideAtLoad)
            source += "\n" + """
                Private Sub Form_Load()
                    SSTab1.TabVisible(1) = False
                End Sub

                Private Sub Reveal()
                    SSTab1.TabVisible(1) = True
                End Sub
                """;
        var file = cursor ? LoadPictureFileTests.Cursor("32:1") : "BM"u8.ToArray();
        var project = new ProjectDefinition(VBProjectType.EXE, "Probe");
        var form = new FormDeserializer().Deserialize(project, source, new Sink(),
            FrxDeserializer.Read(Record(file), source))!;
        project.AddForm(form);
        using var cancellation = new CancellationTokenSource();
        var faults = new System.Collections.Generic.List<Exception>();
        void RecordFault(VBWindowContext context, Exception fault)
        {
            if (ReferenceEquals(context.FormDefinition, form))
                faults.Add(fault);
        }

        VBWindowContext.Faulted += RecordFault;
        try
        {
            VBLoader.RunForm(form, cancellation.Token, out var window);
            faults.Should().BeEmpty("loading the form does not draw the picture");
            Capture(window);
            Dispatcher.UIThread.RunJobs();
            if (hideAtLoad)
            {
                faults.Should().BeEmpty("the tab is still hidden when the form draws");
                window.Context.ExecuteSub("Reveal");
                Capture(window);
                Dispatcher.UIThread.RunJobs();
            }
            faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
                .Which.Message.Should().EndWith(issue);
        }
        finally
        {
            VBWindowContext.Faulted -= RecordFault;
            cancellation.Cancel();
        }
    }
}
