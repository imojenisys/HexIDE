using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System;
using System.Buffers.Binary;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using HexIDE.Controls;
using HexIDE.Events;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.Sidecar;
using HexIDE.VisualDesigner.Views;
using HexIDE.VisualDesigner;
using HexIDE.Imaging;
using SkiaSharp;

namespace HexIDE.Integration.Tests.Views;

// #2653's supervisor decision; record framing is measured in
// docs/vb6-fidelity-oracle/serialization--file-format-fidelity.md.
public class PictureLoadTests
{
    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    [AvaloniaFact]
    public void Both_property_tabs_offer_load_buttons_only_on_picture_rows()
    {
        var grid = new PropertiesToolViewModel(Substitute.For<IDocumentDockService>(), new EventBus(),
            Substitute.For<IWindowManager>(), Substitute.For<ILocalizationService>());
        foreach (var property in new PropertyClass[] { VBProperties.PictureProperty, VBProperties.IconProperty,
                     VBProperties.DragIconProperty, VBProperties.MouseIconProperty, VBProperties.CaptionProperty })
        {
            var row = new PropertyViewModel(grid, property, null);
            grid.Properties.Add(row);
            grid.CategorizedProperties.Add(row);
        }
        var view = new PropertiesToolView { DataContext = grid };
        var window = new Window { Content = view, Width = 400, Height = 400 };
        try
        {
            window.Show();
            foreach (var tab in new[] { "AlphabeticPropertiesTab", "CategorizedPropertiesTab" })
            {
                view.FindControl<TabItem>(tab)!.IsSelected = true;
                window.UpdateLayout();
                foreach (var row in grid.Properties.OfType<PropertyViewModel>())
                {
                    var buttons = view.GetVisualDescendants().OfType<Button>()
                        .Where(b => b.IsEffectivelyVisible && ReferenceEquals(b.DataContext, row)
                            && ReferenceEquals(b.Command, row.LoadPictureCommand)).ToArray();
                    buttons.Should().HaveCount(row.CanLoadPicture ? 1 : 0);
                }
            }
        }
        finally { window.Close(); }
    }

    // VB6 SP6, #2872:
    // docs/vb6-fidelity-oracle/a-picture-in-the-properties-window-and-the-save-and-the-designers-caption-icon.md
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Delete_clears_a_picture_only_from_its_value_cell(bool focusValue)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDefinition(project, FormComponentClass.Instance, "Form1");
        var instance = new ComponentInstance(PictureBoxComponentClass.Instance, "Picture1");
        form.UpdateComponents([..form.Components, instance]);

        var record = FramePicture(Bitmap());
        var property = VBProperties.PictureProperty;
        instance.SetUntypedProperty(property, record);

        var bus = new EventBus();
        var loc = Substitute.For<ILocalizationService>();
        var windows = Substitute.For<IWindowManager>();
        using var designer = new FormEditViewModel(null!, bus, null!, null!, null!, null!, loc).Initialize(form);
        var dock = Substitute.For<IDocumentDockService>();
        dock.ActiveDocument.Returns(designer);
        var grid = new PropertiesToolViewModel(dock, bus, windows, loc);
        designer.SelectedComponent = designer.AllComponents.Single(c => c.Instance == instance);
        var row = grid.Properties.OfType<PropertyViewModel>().Single(p => p.PropertyClass == property);

        var view = new PropertiesToolView { DataContext = grid };
        var window = new Window { Content = view, Width = 400, Height = 800 };
        var app = new App();
        app.LoadMarkup();
        var resources = app.Resources;
        app.Resources = new ResourceDictionary();
        window.Resources.MergedDictionaries.Add(resources);
        window.SetRenderScaling(1.5);
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            window.Show();
            view.FindControl<TabItem>("AlphabeticPropertiesTab")!.IsSelected = true;
            window.UpdateLayout();
            var list = view.FindControl<ListBox>("AlphabeticProperties")!;
            list.ScrollIntoView(row);
            window.UpdateLayout();
            var item = (ListBoxItem)list.ContainerFromItem(row)!;
            item.Should().NotBeNull();
            var box = item.FindDescendantOfType<PropertyBox>();
            box.Should().NotBeNull();
            var editor = box!.FindDescendantOfType<TextBox>();
            editor.Should().NotBeNull();
            var point = focusValue
                ? editor!.TranslatePoint(new Point(editor.Bounds.Width / 2, editor.Bounds.Height / 2), window)!.Value
                : item.TranslatePoint(new Point(10, item.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            grid.SelectedProperty.Should().BeSameAs(row);
            editor!.IsFocused.Should().Be(focusValue);

            window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            if (focusValue)
            {
                editor.Text.Should().Be("(None)");
                instance.GetBoxedPropertyOrDefault(property).Should().BeNull();
                form.AbsolutePath = Path.Combine(directory.FullName, "Form1.frm");
                var service = new ProjectService(null!, windows, bus, Substitute.For<IProjectManager>(),
                    Substitute.For<IRecentProjectsService>(), Substitute.For<IReferenceLibraryService>(),
                    Substitute.For<IUserSidecarService>(), new FileBaselineStore(), loc, Substitute.For<IHeaderRefresher>(), InBoxRegistry.Create());
                (await service.SaveForm(form, saveAs: false, interactive: false)).Should().BeTrue();
                var source = await File.ReadAllTextAsync(form.AbsolutePath);
                source.Should().Contain("Begin VB.PictureBox Picture1");
                source.Should().NotMatchRegex(@"(?m)^\s*Picture\s*=");
            }
            else
            {
                instance.GetBoxedPropertyOrDefault(property).Should().BeSameAs(record);
                designer.CanUndo.Should().BeFalse();
            }
        }
        finally
        {
            window.Close();
            directory.Delete(recursive: true);
        }
    }

    private static byte[] Bitmap()
    {
        var bytes = new byte[58];
        bytes[0] = (byte)'B'; bytes[1] = (byte)'M'; bytes[2] = 58; bytes[10] = 54;
        bytes[14] = 40; bytes[18] = 1; bytes[22] = 1; bytes[26] = 1; bytes[28] = 24;
        return bytes;
    }

    private static byte[] FramePicture(byte[] payload)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(payload.Length + 8);
        writer.Write(0x746c);
        writer.Write(payload.Length);
        writer.Write(payload);
        return stream.ToArray();
    }

    [AvaloniaTheory]
    [InlineData("Picture")]
    [InlineData("Icon")]
    [InlineData("DragIcon")]
    [InlineData("MouseIcon")]
    public async Task Load_replaces_one_picture_as_one_undo_step_and_round_trips(string name)
    {
        await Exercise(name, "load");
    }

    [AvaloniaFact]
    public async Task A_framed_picture_the_reader_accepts_is_not_wrapped_twice()
    {
        await Exercise("Picture", "framed");
    }

    [AvaloniaTheory]
    [InlineData("cancel")]
    [InlineData("invalid")]
    [InlineData("missing")]
    [InlineData("png")]
    public async Task Cancel_or_unreadable_file_keeps_the_old_picture_and_undo_stack(string outcome)
    {
        await Exercise("Picture", outcome);
    }

    // #8580 and docs/vb6-fidelity-oracle/a-forms-window-icon-no-icon-line.md.
    // The last three rows exercise unreadable files in HexIDE.
    public static TheoryData<string, string, int> IconFiles => new()
    {
        { "png-pair", "LoadIconPng", 0 },
        { "no-mask", "LoadIconMissingMask", 0 },
        { "four-bit", "", 847 },
        { "eight-bit", "", 847 },
        { "with-large-png", "", 847 },
        { "only-large-png", "LoadIconPng", 0 },
        { "truncated", "LoadPictureFailed", 0 },
        { "empty", "LoadPictureFailed", 0 },
        { "past-end", "LoadPictureFailed", 0 },
    };

    [AvaloniaTheory]
    [MemberData(nameof(IconFiles))]
    public async Task Pick_an_icon_for_the_form(string file, string refusal, int width)
    {
        await PickIcon("Icon", file, width == 0 ? refusal : "");
    }

    [AvaloniaTheory]
    [InlineData("Picture")]
    [InlineData("MouseIcon")]
    [InlineData("DragIcon")]
    [InlineData("DownPicture")]
    [InlineData("DisabledPicture")]
    public async Task Other_picture_rows_refuse_an_icon_without_its_mask(string property)
    {
        await PickIcon(property, "no-mask", "LoadIconMissingMask");
    }

    [AvaloniaTheory]
    [MemberData(nameof(IconFiles))]
    public async Task Runtime_LoadPicture_agrees_on_the_icon_file(string file, string refusal, int width)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, file + ".ico");
            await File.WriteAllBytesAsync(path, IconBytes(file), TestContext.Current.CancellationToken);
            var run = () => ContainerRuntimeHarness.RunSubMain(
                """
                VERSION 5.00
                Begin VB.Form Form1
                End
                Attribute VB_Name = "Form1"
                """,
                $"""
                Sub Main()
                    On Error Resume Next
                    Set p = LoadPicture("{path.Replace("\"", "\"\"")}")
                    Debug.Print Err.Number
                    If Err.Number = 0 Then Debug.Print p.Width
                End Sub
                """);

            if (refusal == "LoadPictureFailed")
            {
                await run.Should().ThrowAsync<NotImplementedException>();
                return;
            }
            var log = await run();
            log.Select(value => value.Value).Should().Equal(width == 0 ? [481L] : new object[] { 0L, (long)width });
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [MemberData(nameof(IconFiles))]
    public void Icon_import_reports_the_selected_images_problem(string file, string refusal, int width)
    {
        var expected = width != 0 ? IconLoadProblem.None : refusal switch
        {
            "LoadIconPng" => IconLoadProblem.PngImage,
            "LoadIconMissingMask" => IconLoadProblem.MissingMask,
            _ => IconLoadProblem.Unreadable,
        };
        IconFile.CheckImport(IconBytes(file), out _).Should().Be(expected);
    }

    [Fact]
    public void Icon_import_can_inspect_arbitrary_bytes()
    {
        var good = IconBytes("four-bit");
        var random = new Random(8580);
        for (var i = 0; i < 2000; i++)
        {
            // Keep some inputs intact in length so mutations reach the selected image as well as the directory.
            var bytes = i % 3 == 0 ? good[..random.Next(good.Length)] : (byte[])good.Clone();
            for (var change = 0; change < 4 && bytes.Length > 0; change++)
                bytes[random.Next(bytes.Length)] = (byte)random.Next(256);
            Enum.IsDefined(IconFile.CheckImport(bytes, out _)).Should().BeTrue();
        }
    }

    [AvaloniaTheory]
    [InlineData("png-pair")]
    [InlineData("no-mask")]
    public void An_existing_form_icon_still_draws_and_saves(string file)
    {
        var source = """
            VERSION 5.00
            Begin VB.Form Form1
               Icon = "Form1.frx":0000
            End
            Attribute VB_Name = "Form1"
            """.ReplaceLineEndings("\r\n");
        var record = FramePicture(IconBytes(file));
        var format = new Vb6ProjectFileFormat();
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { Format = format };
        var form = format.ReadForm(project, source, record, new Sink())!;
        var loc = Substitute.For<ILocalizationService>();
        using var designer = new FormEditViewModel(null!, new EventBus(), null!, null!, null!, null!, loc).Initialize(form);
        designer.CaptionIcon.Should().NotBeNull();
        format.RenderForm(form, "Form1.frm").Companion.Should().Equal(record);
    }

    private static async Task PickIcon(string name, string file, string refusal)
    {
        var directory = Directory.CreateTempSubdirectory();
        var path = Path.Combine(directory.FullName, file + ".ico");
        var bytes = IconBytes(file);
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { Format = new Vb6ProjectFileFormat() };
        var form = new FormDefinition(project, FormComponentClass.Instance, "Form1");
        var instance = name switch
        {
            "Icon" => form.Components[0],
            "MouseIcon" or "DragIcon" => new ComponentInstance(ImageComponentClass.Instance, "Image1"),
            _ => new ComponentInstance(CommandButtonComponentClass.Instance, "Command1"),
        };
        if (name != "Icon") form.UpdateComponents([..form.Components, instance]);
        var property = instance.BaseClass.Properties.Single(p => p.Name == name);
        var old = FramePicture(IconBytes("eight-bit"));
        instance.SetUntypedProperty(property, old);
        var bus = new EventBus();
        var loc = new LocalizationService();
        var windows = Substitute.For<IWindowManager>();
        windows.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>()).Returns(new[] { path });
        using var designer = new FormEditViewModel(null!, bus, null!, null!, null!, null!, loc).Initialize(form);
        var dock = Substitute.For<IDocumentDockService>();
        dock.ActiveDocument.Returns(designer);
        var grid = new PropertiesToolViewModel(dock, bus, windows, loc);
        designer.SelectedComponent = designer.AllComponents.Single(c => c.Instance == instance);
        var row = grid.Properties.OfType<PropertyViewModel>().Single(p => p.PropertyClass == property);
        var view = new PropertiesToolView { DataContext = grid };
        var window = new Window { Content = view, Width = 400, Height = 800 };
        var app = new App();
        app.LoadMarkup();
        var resources = app.Resources;
        app.Resources = new ResourceDictionary();
        window.Resources.MergedDictionaries.Add(resources);
        try
        {
            await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
            window.Show();
            view.FindControl<TabItem>("AlphabeticPropertiesTab")!.IsSelected = true;
            var list = view.FindControl<ListBox>("AlphabeticProperties")!;
            list.ScrollIntoView(row);
            window.UpdateLayout();
            var button = view.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible
                && ReferenceEquals(b.DataContext, row) && ReferenceEquals(b.Command, row.LoadPictureCommand));
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            row.LoadPictureCommand.ExecutionTask.Should().NotBeNull();
            await row.LoadPictureCommand.ExecutionTask!;
            await windows.Received(1).OpenFilePickerAsync(Arg.Is<FilePickerOpenOptions>(o => !o.AllowMultiple));
            if (refusal.Length != 0)
            {
                var message = loc.GetString("Str.Tool.Properties." + refusal);
                message.Should().Contain("{0}");
                await windows.Received(1).MessageBox(string.Format(message, path), icon: MessageBoxIcon.Error);
                instance.GetBoxedPropertyOrDefault(property).Should().BeSameAs(old);
                row.Value.Should().BeSameAs(old);
                designer.CanUndo.Should().BeFalse();
                return;
            }

            await windows.DidNotReceiveWithAnyArgs().MessageBox(default!);
            var record = (byte[])instance.GetBoxedPropertyOrDefault(property)!;
            FrxImageHelper.PicturePayload(record).Should().Equal(bytes);
            row.Value.Should().BeSameAs(record);
            designer.CanUndo.Should().BeTrue();
            designer.UndoStack.Undo();
            instance.GetBoxedPropertyOrDefault(property).Should().BeSameAs(old);
            designer.CanUndo.Should().BeFalse();
        }
        finally
        {
            window.Close();
            directory.Delete(recursive: true);
        }
    }

    private static byte[] IconBytes(string file)
    {
        var icon = file switch
        {
            "png-pair" => MakeIcon((16, 32, Png(16)), (32, 32, Png(32))),
            "no-mask" => MakeIcon((32, 32, Dib(32, 32, mask: false))),
            "four-bit" => MakeIcon((16, 4, Dib(16, 4)), (32, 4, Dib(32, 4))),
            "with-large-png" => MakeIcon((16, 4, Dib(16, 4)), (32, 4, Dib(32, 4)), (256, 32, Png(256))),
            "only-large-png" => MakeIcon((256, 32, Png(256))),
            "empty" => MakeIcon(),
            _ => CompatibleIcon(),
        };
        if (file == "truncated") return icon[..(icon.Length / 2)];
        if (file == "past-end") BinaryPrimitives.WriteInt32LittleEndian(icon.AsSpan(18), icon.Length + 1);
        return icon;
    }

    internal static byte[] CompatibleIcon() => MakeIcon((32, 8, Dib(32, 8)));

    private static byte[] MakeIcon(params (int Size, int Depth, byte[] Data)[] images)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)images.Length);
        var offset = 6 + 16 * images.Length;
        foreach (var (size, depth, data) in images)
        {
            writer.Write((byte)size); writer.Write((byte)size);
            writer.Write((ushort)(depth == 4 ? 16 : 0));
            writer.Write((ushort)1); writer.Write((ushort)depth);
            writer.Write(data.Length); writer.Write(offset);
            offset += data.Length;
        }
        foreach (var (_, _, data) in images) writer.Write(data);
        return stream.ToArray();
    }

    private static byte[] Dib(int size, int depth, bool mask = true)
    {
        var palette = depth <= 8 ? 4 << depth : 0;
        var pixels = (size * depth + 31) / 32 * 4 * size;
        var andMask = mask ? (size + 31) / 32 * 4 * size : 0;
        var data = new byte[40 + palette + pixels + andMask];
        BinaryPrimitives.WriteInt32LittleEndian(data, 40);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), size);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), size * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(14), (ushort)depth);
        data[42] = 255;
        if (depth == 32)
            for (var i = 40; i < 40 + pixels; i += 4)
            {
                data[i + 2] = 255;
                data[i + 3] = 255;
            }
        return data;
    }

    private static byte[] Png(int size)
    {
        using var bitmap = new SKBitmap(size, size);
        bitmap.Erase(SKColors.Red);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static async Task Exercise(string name, string outcome)
    {
        var path = Path.Join(Path.GetTempPath(), Guid.NewGuid() + ".bmp");
        var payload = Bitmap();
        var input = outcome == "framed" ? FramePicture(payload) : payload;
        if (outcome != "missing")
            await File.WriteAllBytesAsync(path, outcome switch { "invalid" => [1, 2, 3], "png" => Png(32), _ => input });
        try
        {
            var project = new ProjectDefinition(VBProjectType.EXE, "P");
            var form = new FormDefinition(project, FormComponentClass.Instance, "Form1");
            var instance = name == "Icon" ? form.Components[0]
                : new ComponentInstance(ImageComponentClass.Instance, "Image1");
            if (name != "Icon") form.UpdateComponents([..form.Components, instance]);
            var property = instance.BaseClass.Properties.Single(p => p.Name == name);
            byte[] old = [42];
            instance.SetUntypedProperty(property, old);
            var bus = new EventBus();
            var loc = Substitute.For<ILocalizationService>();
            loc.GetString("Str.Tool.Properties.LoadPictureFailed").Returns("Cannot load picture '{0}'.");
            using var designer = new FormEditViewModel(null!, bus, null!, null!, null!, null!, loc).Initialize(form);
            var dock = Substitute.For<IDocumentDockService>();
            dock.ActiveDocument.Returns(designer);
            var windows = Substitute.For<IWindowManager>();
            windows.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>())
                .Returns(outcome == "cancel" ? null : new[] { path });
            var grid = new PropertiesToolViewModel(dock, bus, windows, loc);
            designer.SelectedComponent = designer.AllComponents.Single(c => c.Instance == instance);
            var row = grid.Properties.OfType<PropertyViewModel>().Single(p => p.PropertyClass == property);
            row.CanLoadPicture.Should().BeTrue();
            await row.LoadPictureCommand.ExecuteAsync(null);
            await windows.Received(1).OpenFilePickerAsync(Arg.Is<FilePickerOpenOptions>(o => !o.AllowMultiple));
            if (outcome is not ("load" or "framed"))
            {
                instance.GetBoxedPropertyOrDefault(property).Should().BeSameAs(old);
                row.Value.Should().BeSameAs(old);
                designer.CanUndo.Should().BeFalse();
                if (outcome != "cancel")
                    await windows.Received(1).MessageBox(Arg.Is<string>(s => s.Contains(path)), icon: MessageBoxIcon.Error);
                else
                    await windows.DidNotReceiveWithAnyArgs().MessageBox(default!);
                return;
            }
            var record = (byte[])instance.GetBoxedPropertyOrDefault(property)!;
            FrxImageHelper.PicturePayload(record).Should().Equal(payload);
            row.Value.Should().BeSameAs(record);
            designer.CanUndo.Should().BeTrue();
            designer.UndoStack.Undo();
            instance.GetBoxedPropertyOrDefault(property).Should().BeSameAs(old);
            row.Value.Should().BeSameAs(old);
            designer.CanUndo.Should().BeFalse();
            designer.UndoStack.Redo();
            form.AbsolutePath = Path.ChangeExtension(path, ".frm");
            var service = new ProjectService(null!, windows, bus, Substitute.For<IProjectManager>(),
                Substitute.For<IRecentProjectsService>(), Substitute.For<IReferenceLibraryService>(),
                Substitute.For<IUserSidecarService>(), new FileBaselineStore(), loc, Substitute.For<IHeaderRefresher>(), InBoxRegistry.Create());
            (await service.SaveForm(form, saveAs: false, interactive: false)).Should().BeTrue();
            var source = await File.ReadAllTextAsync(form.AbsolutePath);
            var companion = await File.ReadAllBytesAsync(Path.ChangeExtension(path, ".frx"));
            companion.Should().Equal(record);
            var reopened = new FormDeserializer().Deserialize(project, source, new Sink(),
                FrxDeserializer.Read(companion!, source))!;
            var reopenedInstance = reopened.Components.Single(c => c.GetPropertyOrDefault(VBProperties.NameProperty)
                == instance.GetPropertyOrDefault(VBProperties.NameProperty));
            ((byte[])reopenedInstance.GetBoxedPropertyOrDefault(property)!).Should().Equal(record);
        }
        finally
        {
            File.Delete(path);
            File.Delete(Path.ChangeExtension(path, ".frm"));
            File.Delete(Path.ChangeExtension(path, ".frx"));
        }
    }
}
