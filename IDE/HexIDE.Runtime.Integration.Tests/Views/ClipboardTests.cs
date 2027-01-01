using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using HexIDE.IDE;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Tests;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class ClipboardTests
{
    private const string PictureForm = """
        VERSION 5.00
        Begin VB.Form Form1
           Begin VB.PictureBox Picture1
              Width = 1440
              Height = 840
              ScaleMode = 3
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private static string PictureFile(string name) => Path.Combine(RepoTree.Root(), "IDE",
        "HexIDE.Runtime.Integration.Tests", "TestData", "SavePicture", name).Replace("\"", "\"\"");

    private static async Task<List<object?>> RunPictureCode(Window window, string code)
    {
        var (root, _, context, env) = ContainerRuntimeHarness.Spawn(PictureForm);
        window.Content = root;
        var debug = new List<object?>();
        var host = Substitute.For<IBasicStandardLibrary>();
        host.Clipboard.Returns(new AvaloniaTextClipboard(() => window.Clipboard));
        host.When(h => h.DebugPrint(Arg.Any<Vb6Value>())).Do(call => debug.Add(call.Arg<Vb6Value>().Value));
        await new BasicInterpreter(host, context, env, code).Execute();
        return debug;
    }

    // #4682, 31 December, and text-clipboard.md: bitmap sources, 2/8, both assignments and a Long handle.
    [AvaloniaTheory]
    [InlineData("x24.bmp", "")]
    [InlineData("x.gif", ", 0")]
    [InlineData("x.jpg", ", vbCFBitmap")]
    [InlineData("", ", vbCFDIB")]
    public async Task Bitmap_round_trips_with_the_same_size_and_colours(string file, string format)
    {
        var window = new Window();
        window.Show();
        try
        {
            await window.Clipboard!.ClearAsync();
            var source = file == "" ? "Picture1.Image" : $"LoadPicture(\"{PictureFile(file)}\")";
            var values = await RunPictureCode(window, $"""
                Dim p As Picture, q As Picture, r As Picture, h As Long
                Picture1.AutoRedraw = True
                Picture1.Line (0, 0)-(5, 5), vbRed, BF
                Set p = {source}
                Clipboard.SetData p{format}
                Debug.Print Clipboard.GetFormat(vbCFBitmap), Clipboard.GetFormat(vbCFDIB)
                Debug.Print Clipboard.GetFormat(vbCFPalette), Clipboard.GetFormat(vbCFMetafile), Clipboard.GetFormat(vbCFEMetafile)
                Set q = Clipboard.GetData()
                Set Picture1.Picture = Clipboard.GetData(vbCFBitmap)
                Debug.Print Picture1.Picture.Type
                Picture1.Picture = Clipboard.GetData(vbCFDIB)
                h = Clipboard.GetData(0)
                Debug.Print TypeName(h), h <> 0
                Set r = Clipboard.GetData("2")
                Debug.Print q Is r
                Clipboard.Clear
                Debug.Print q.Type, q.Width = p.Width, q.Height = p.Height
                Debug.Print r.Type, r.Width = p.Width, r.Height = p.Height
                Set r = Clipboard.GetData
                Debug.Print r.Type, r.Handle
                """);
            values.Should().Equal(true, true, false, false, false, (short)1, "Long", true, false,
                (short)1, true, true, (short)1, true, true, (short)0, 0L);

            var box = window.Content.Should().BeOfType<DockPanel>().Which.Children.OfType<Canvas>().Single()
                .Children.OfType<VBPictureBox>().Single();
            var assigned = HexIDE.Runtime.AvaloniaInterop.AvaloniaInteroperability.ReadControlPicture(box);
            var original = file == "" ? null : PanelPicture.FromFile(SavePictureTests.Fixture(file), loadPicture: true);
            var (size, read, _) = assigned.ForPainting();
            if (original is null)
                (read(1, 1) & 0xffffff).Should().Be(0xff0000);
            else
            {
                var (originalSize, originalRead, _) = original.ForPainting();
                size.Should().Be(originalSize);
                Enumerable.Range(0, size.Height).SelectMany(y => Enumerable.Range(0, size.Width).Select(x => read(x, y)))
                    .Should().Equal(Enumerable.Range(0, size.Height).SelectMany(y => Enumerable.Range(0, size.Width).Select(x => originalRead(x, y))));
            }
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    // #4682, 31 December: both orders preserve text, the second bitmap replaces the first.
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Text_and_rtf_survive_set_data_and_a_picture_survives_set_text(bool textFirst)
    {
        const string text = """Clipboard.SetText "text": Clipboard.SetText "{\rtf1 x}", vbCFRTF""";
        var window = new Window();
        window.Show();
        try
        {
            await window.Clipboard!.ClearAsync();
            var values = await RunPictureCode(window, $"""
                Dim p As Picture
                Picture1.AutoRedraw = True
                Picture1.Line (0, 0)-(5, 5), vbRed, BF
                { (textFirst ? text : "") }
                Clipboard.SetData Picture1.Image
                { (textFirst ? "" : text) }
                Debug.Print Clipboard.GetText, Clipboard.GetText(vbCFRTF), Clipboard.GetText(vbCFLink)
                Set p = Clipboard.GetData(2.4)
                Debug.Print p.Type, p.Width = Picture1.Image.Width
                Clipboard.SetData LoadPicture("{PictureFile("x24.bmp")}")
                Set p = Clipboard.GetData
                Debug.Print p.Type, p.Width <> Picture1.Image.Width
                Debug.Print Clipboard.GetText, Clipboard.GetFormat(vbCFRTF)
                Set Picture1.Picture = p
                Clipboard.Clear
                Set Picture1.Picture = Clipboard.GetData()
                Debug.Print Picture1.Picture.Type, Clipboard.GetFormat(vbCFText), Clipboard.GetFormat(vbCFRTF)
                """);
            values.Should().Equal("text", @"{\rtf1 x}", "", (short)1, true, (short)1, true, "text", true,
                (short)0, false, false);
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    // #4682, 31 December, the SetData format table.
    [AvaloniaTheory]
    [InlineData("x24.bmp", "vbCFMetafile", 461)]
    [InlineData("x24.bmp", "vbCFEMetafile", 461)]
    [InlineData("x24.bmp", "vbCFText", 461)]
    [InlineData("x24.bmp", "99", 461)]
    [InlineData("x24.bmp", "-1", 461)]
    [InlineData("x24.bmp", "vbCFRTF", 461)]
    [InlineData("x24.bmp", "vbCFPalette", 0)]
    [InlineData("x.ico", "0", 460)]
    [InlineData("x.ico", "vbCFBitmap", 460)]
    [InlineData("x.ico", "99", 460)]
    public async Task Rejected_formats_and_palette_write_leave_the_clipboard_empty(string file, string format, int error)
    {
        var window = new Window();
        window.Show();
        try
        {
            await window.Clipboard!.ClearAsync();
            var values = await RunPictureCode(window, $"""
                On Error Resume Next
                Dim p As Picture
                Set p = LoadPicture("{PictureFile(file)}")
                Clipboard.SetData p, {format}
                Debug.Print Err.Number, Err.Description
                Set p = Clipboard.GetData()
                Debug.Print p.Type
                """);
            values.Should().Equal((long)error, error switch
            {
                460 => "Invalid Clipboard format",
                461 => "Specified format doesn't match format of data",
                _ => ""
            }, (short)0);
            (await window.Clipboard.GetDataFormatsAsync()).Should().BeEmpty();
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    // #4682's external-picture check uses LoadPicture's diagnostics, including #5461's pre-decode limit.
    [AvaloniaTheory]
    [InlineData(32769, 32768, -2147024882, "Out of memory")]
    [InlineData(2, 2, 481, "Invalid picture")]
    public async Task Oversized_or_broken_dib_is_refused_before_decoding(int width, int height, int error, string message)
    {
        var window = new Window();
        window.Show();
        try
        {
            var dib = new byte[40];
            BinaryPrimitives.WriteInt32LittleEndian(dib, dib.Length);
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(4), width);
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(8), height);
            BinaryPrimitives.WriteUInt16LittleEndian(dib.AsSpan(12), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(dib.AsSpan(14), 24);
            await window.Clipboard!.SetValueAsync(DataFormat.CreateBytesPlatformFormat("CF_DIB"), dib);
            var values = await RunPictureCode(window, """
                On Error Resume Next
                Dim p As Picture
                Set p = Clipboard.GetData()
                Debug.Print Err.Number, Err.Description, p Is Nothing
                """);
            values.Should().Equal((long)error, message, true);
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("CF_DIB")]
    [InlineData("image/png")]
    public async Task External_bitmap_formats_can_be_read_and_preserved(string nativeFormat)
    {
        var window = new Window();
        window.Show();
        try
        {
            var file = SavePictureTests.Fixture("x24.bmp");
            using var bitmap = new Bitmap(new MemoryStream(file));
            using var png = new MemoryStream();
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
            await window.Clipboard!.SetValueAsync(DataFormat.CreateBytesPlatformFormat(nativeFormat),
                nativeFormat == "CF_DIB" ? file[14..] : png.ToArray());
            var values = await RunPictureCode(window, """
                Dim p As Picture
                Debug.Print Clipboard.GetFormat(vbCFBitmap), Clipboard.GetFormat(vbCFDIB)
                Set p = Clipboard.GetData()
                Clipboard.SetText "keep the picture"
                Set Picture1.Picture = Clipboard.GetData(vbCFDIB)
                Debug.Print p.Type, p.Width = Picture1.Picture.Width, p.Height = Picture1.Picture.Height
                Debug.Print Clipboard.GetText()
                """);
            values.Should().Equal(true, true, (short)1, true, true, "keep the picture");
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    // A browser puts a PNG with transparency beside a CF_DIB without. VB6 reads the CF_DIB, and so does HexIDE.
    [AvaloniaFact]
    public async Task A_dib_is_read_before_the_png_beside_it()
    {
        var window = new Window();
        window.Show();
        try
        {
            using var pixels = new SkiaSharp.SKBitmap(1, 1);
            pixels.Erase(new SkiaSharp.SKColor(255, 0, 0, 128));
            using var png = pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            var item = new DataTransferItem();
            item.Set(DataFormat.CreateBytesPlatformFormat("PNG"), png.ToArray());
            item.Set(DataFormat.CreateBytesPlatformFormat("CF_DIB"), SavePictureTests.Fixture("x24.bmp")[14..]);
            var both = new DataTransfer();
            both.Add(item);
            await window.Clipboard!.SetDataAsync(both);
            var values = await RunPictureCode(window, """
                Dim p As Picture
                Set p = Clipboard.GetData()
                Set Picture1.Picture = p
                Debug.Print p.Type, p.Width = Picture1.Picture.Width, p.Width > 30
                """);
            values.Should().Equal((short)1, true, true);
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    [AvaloniaFact]
    public async Task External_bitmap_transparency_names_the_open_issue()
    {
        var window = new Window();
        window.Show();
        try
        {
            using var pixels = new SkiaSharp.SKBitmap(1, 1);
            pixels.Erase(new SkiaSharp.SKColor(255, 0, 0, 128));
            using var png = pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            await window.Clipboard!.SetValueAsync(DataFormat.CreateBytesPlatformFormat("image/png"), png.ToArray());
            var run = () => RunPictureCode(window, "Dim p As Picture\nSet p = Clipboard.GetData()");
            await run.Should().ThrowAsync<NotImplementedException>().WithMessage("*transparency*(#4682)");
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("CF_ENHMETAFILE", "")]
    [InlineData("Unknown_Format_14", "vbCFEMetafile")]
    [InlineData("CF_METAFILEPICT", "vbCFMetafile")]
    [InlineData("Unknown_Format_14", "vbCFMetafile")]
    [InlineData("Unknown_Format_3", "vbCFEMetafile")]
    public async Task External_metafiles_name_the_open_issue(string nativeFormat, string requested)
    {
        var window = new Window();
        window.Show();
        try
        {
            await window.Clipboard!.SetValueAsync(DataFormat.CreateBytesPlatformFormat(nativeFormat), new byte[] { 1 });
            var run = () => RunPictureCode(window, $"Dim p As Picture\nSet p = Clipboard.GetData({requested})");
            await run.Should().ThrowAsync<NotImplementedException>().WithMessage("*metafile*(#4682)");
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    // The palette row in text-clipboard.md (#5075) gives a picture for both calls. Its data still needs #4682.
    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("vbCFPalette")]
    public async Task External_palette_data_names_the_open_issue(string requested)
    {
        var window = new Window();
        window.Show();
        try
        {
            await window.Clipboard!.SetValueAsync(DataFormat.CreateBytesPlatformFormat("Unknown_Format_9"), new byte[] { 1 });
            var run = () => RunPictureCode(window, $"Dim p As Picture\nSet p = Clipboard.GetData({requested})");
            await run.Should().ThrowAsync<NotImplementedException>().WithMessage("*palette*(#4682)");
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    [AvaloniaTheory]
    [MemberData(nameof(ClipboardFormatRows.ExternalFormats), MemberType = typeof(ClipboardFormatRows))]
    [MemberData(nameof(ClipboardFormatRows.PlatformFormats), MemberType = typeof(ClipboardFormatRows))]
    public async Task External_format_queries_on_the_host_clipboard(string row, string[] names, int[] present)
    {
        var window = new Window();
        window.Show();
        try
        {
            var data = new DataTransfer();
            var item = new DataTransferItem();
            foreach (var name in names)
            {
                var format = ClipboardFormatRows.HostFormat(name);
                if (format == DataFormat.Text) item.Set(DataFormat.Text, "");
                else if (format == DataFormat.File) item.Set(DataFormat.File, Substitute.For<IStorageItem>());
                else item.Set((DataFormat<byte[]>)format, new byte[] { 1 });
            }
            if (names.Length != 0) data.Add(item);
            await window.Clipboard!.SetDataAsync(data);
            var values = await RunPictureCode(window, ClipboardFormatRows.ReadFormats);
            values.Cast<bool>().Should().Equal(ClipboardFormatRows.Expected(present), row);
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    [AvaloniaTheory]
    [MemberData(nameof(ClipboardFormatRows.Links), MemberType = typeof(ClipboardFormatRows))]
    public async Task External_links_on_the_host_clipboard(string row, string name, string payload, string expected)
    {
        var window = new Window();
        window.Show();
        try
        {
            var encoding = CodePagesEncodingProvider.Instance.GetEncoding(Vb6TextEncoding.Ansi.CodePage)!;
            await window.Clipboard!.SetDataAsync(ClipboardFormatRows.Transfer(DataFormat.CreateBytesPlatformFormat(name),
                encoding.GetBytes(payload)));
            var values = await RunPictureCode(window, "Debug.Print Clipboard.GetText(vbCFLink)");
            values.Should().Equal([expected], row);
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    [AvaloniaFact]
    public async Task Notepad_edit_handlers_copy_cut_and_paste_through_the_window_clipboard()
    {
        var editor = new VBTextBox { Text = "alpha beta" };
        var window = new Window { Content = editor };
        window.Show();
        try
        {
            var host = new StandaloneStandardLib(window, HexIDE.IDE.Distribution.DisplayName);
            await host.Clipboard.Clear();
            var context = new ModuleExecutionContext();
            var env = new ExecutionEnvironment();
            env.DefineVariable("Text1", context.State.Alloc(new Vb6Value(editor)));
            var vb = new BasicInterpreter(host, context, env, """
                Sub CopyText()
                    Clipboard.Clear
                    Clipboard.SetText Text1.SelText
                End Sub
                Sub CutText()
                    With Text1
                        Clipboard.Clear
                        Clipboard.SetText .SelText
                        .SelText = ""
                    End With
                End Sub
                Sub PasteText()
                    If Clipboard.GetFormat(vbCFText) Then Text1.SelText = Clipboard.GetText(vbCFText)
                End Sub
                Text1.SelStart = 0
                Text1.SelLength = 5
                """);
            await vb.Execute();
            await vb.ExecuteSub("CopyText");
            (await window.Clipboard!.TryGetTextAsync()).Should().Be("alpha");
            editor.Text.Should().Be("alpha beta");
            await vb.ExecuteSub("CutText");
            editor.Text.Should().Be(" beta");
            await vb.ExecuteSub("PasteText");
            editor.Text.Should().Be("alpha beta");
            await window.Clipboard!.SetTextAsync("external");
            editor.SelectionStart = editor.SelectionEnd = editor.Text!.Length;
            await vb.ExecuteSub("PasteText");
            editor.Text.Should().Be("alpha betaexternal");
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    [AvaloniaFact]
    public async Task The_host_distinguishes_empty_text_and_preserves_other_formats()
    {
        var window = new Window();
        window.Show();
        try
        {
            var host = new StandaloneStandardLib(window, HexIDE.IDE.Distribution.DisplayName);
            await host.Clipboard.Clear();
            (await host.Clipboard.GetText()).Should().BeNull();
            await host.Clipboard.SetText("");
            (await host.Clipboard.GetText()).Should().Be("");
            var custom = DataFormat.CreateStringApplicationFormat("hexide-test");
            var data = new DataTransfer();
            var item = DataTransferItem.CreateText("old");
            item.Set(custom, "preserve");
            var binary = DataFormat.CreateBytesApplicationFormat("hexide-binary");
            item.Set(binary, new byte[] { 0, 127, 255 });
            data.Add(item);
            await window.Clipboard!.SetDataAsync(data);
            await host.Clipboard.SetText("new");
            (await host.Clipboard.GetText()).Should().Be("new");
            (await window.Clipboard!.TryGetValueAsync(custom)).Should().Be("preserve");
            (await window.Clipboard!.TryGetValueAsync(binary)).Should().Equal(0, 127, 255);
            await host.Clipboard.SetText("");
            (await host.Clipboard.GetText()).Should().Be("");
            (await window.Clipboard!.TryGetValueAsync(custom)).Should().Be("preserve");
            await host.Clipboard.Clear();
            (await window.Clipboard!.GetDataFormatsAsync()).Should().BeEmpty();
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    // Host wiring for #4955's measured RTF rows and #5078's Windows companion formats.
    [AvaloniaFact]
    public async Task Rtf_round_trips_as_ansi_and_preserves_text_and_other_formats()
    {
        var window = new Window();
        window.Show();
        try
        {
            var host = new StandaloneStandardLib(window, HexIDE.IDE.Distribution.DisplayName);
            var clipboard = host.Clipboard;
            await clipboard.Clear();
            (await clipboard.HasOtherFormats()).Should().BeFalse();
            (await clipboard.GetRtf()).Should().BeNull();
            await clipboard.SetRtf("");
            (await clipboard.GetRtf()).Should().Be("");
            var rtf = DataFormat.CreateBytesPlatformFormat(OperatingSystem.IsWindows() ? "Rich Text Format"
                : OperatingSystem.IsMacOS() ? "public.rtf" : "text/rtf");
            (await window.Clipboard!.TryGetValueAsync(rtf)).Should().Equal(0);
            await clipboard.SetRtf("{\\rtf1 €}");
            var encoding = CodePagesEncodingProvider.Instance.GetEncoding(Vb6TextEncoding.Ansi.CodePage)!;
            (await window.Clipboard!.TryGetValueAsync(rtf)).Should().Equal(encoding.GetBytes("{\\rtf1 €}\0"));
            (await clipboard.GetRtf()).Should().Be("{\\rtf1 €}");
            await clipboard.SetText("new");
            (await clipboard.GetRtf()).Should().Be("{\\rtf1 €}");
            await clipboard.SetRtf("{\\rtf1 replaced}");
            (await clipboard.GetText()).Should().Be("new");
            (await clipboard.HasOtherFormats()).Should().BeFalse();
            var custom = DataFormat.CreateStringApplicationFormat("hexide-rtf-test");
            var data = new DataTransfer();
            var item = DataTransferItem.CreateText("new");
            item.Set(rtf, encoding.GetBytes("{\\rtf1 replaced}\0"));
            item.Set(custom, "preserve");
            data.Add(item);
            await window.Clipboard!.SetDataAsync(data);
            (await clipboard.HasOtherFormats()).Should().BeTrue();
            await clipboard.SetRtf("{\\rtf1 last}");
            (await window.Clipboard!.TryGetValueAsync(custom)).Should().Be("preserve");
            (await clipboard.GetText()).Should().Be("new");
            await clipboard.Clear();
            (await clipboard.GetRtf()).Should().BeNull();
            (await clipboard.HasOtherFormats()).Should().BeFalse();
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }

    [AvaloniaFact]
    public async Task Replacing_text_discards_windows_companions_but_replacing_rtf_keeps_them()
    {
        var window = new Window();
        window.Show();
        try
        {
            var host = new StandaloneStandardLib(window, HexIDE.IDE.Distribution.DisplayName);
            var companions = new[] { 1, 7, 16 }
                .Select(id => DataFormat.CreateBytesPlatformFormat($"Unknown_Format_{id}")).ToArray();
            var data = new DataTransfer();
            var item = DataTransferItem.CreateText("old");
            foreach (var format in companions) item.Set(format, new byte[] { 111, 108, 100, 0 });
            data.Add(item);
            await window.Clipboard!.SetDataAsync(data);
            // Assert the stale-byte regression independently before checking the new host members.
            await host.Clipboard.SetText("new");
            var formats = await window.Clipboard!.GetDataFormatsAsync();
            foreach (var companion in companions) formats.Should().NotContain(companion);
            (await host.Clipboard.GetText()).Should().Be("new");
            await window.Clipboard!.SetDataAsync(data);
            (await host.Clipboard.HasOtherFormats()).Should().BeFalse();
            await host.Clipboard.SetRtf("{\\rtf1 x}");
            foreach (var format in companions)
                (await window.Clipboard!.TryGetValueAsync(format)).Should().Equal(111, 108, 100, 0);
            (await host.Clipboard.HasOtherFormats()).Should().BeFalse();
        }
        finally { await window.Clipboard!.ClearAsync(); window.Close(); }
    }
}
