using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using HexIDE.IDE;
using HexIDE.Imaging;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Serialization;
using HexIDE.Runtime.Tests;
using HexIDE.Tests.Infrastructure;
using static HexIDE.Runtime.Integration.Tests.Views.UserControlKeyTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 ReadProperties, 2026-12-28: https://github.com/hexide-io/HexIDE/issues/9147.
public class UserControlSavedPropertyTests
{
    private const string PictureLine = "Picture = \"Form1.frx\":0000";
    private const string FontClass = "{0BE35203-8F91-11CE-9DE3-00AA004BB851}";
    private const string Face = "Name = \"Times New Roman\"";
    private const string FullFont = Face + "\nSize = 14.25\nCharset = 0\nWeight = 700\nUnderline = 0\nItalic = -1\nStrikethrough = 0";

    private static string ReadProperties(string body) => $"""
        Private Sub UserControl_ReadProperties(PropBag As PropertyBag)
            Dim v As Variant
            {body}
        End Sub
        """;

    private static Run Read(string lines, string body, byte[]? record = null) =>
        new("", blocks: Block("P.Dial", "uc1", 0, extra: lines), controlCode: ReadProperties(body),
            frxBlobs: record is null ? null : new Dictionary<int, byte[]> { [0] = record });

    private static void Printed(Run run, params object[] expected)
    {
        run.Faults.Should().BeEmpty();
        run.CompileErrors.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
        run.Lib.Printed.Select(v => v.Value).Should().Equal(expected);
    }

    [AvaloniaTheory]
    [InlineData("small", 1, 106, 106)]
    [InlineData("wide", 1, 1323, 529)]
    [InlineData("gif", 1, 26, 26)]
    [InlineData("16:4", 3, 423, 423)]
    [InlineData("32:4", 3, 847, 847)]
    [InlineData("48:4", 3, 1270, 1270)]
    [InlineData("16:4,32:4,48:4", 3, 847, 847)]
    [InlineData("16:4,48:4", 3, 423, 423)]
    [InlineData("empty", 0, 0, 0)]
    public void Each_read_gives_a_new_picture(string file, int type, long width, long height)
    {
        byte[] bytes = file switch
        {
            "small" => LoadPictureFileTests.SizedBitmap(4, 4),
            "wide" => LoadPictureFileTests.SizedBitmap(50, 20),
            "gif" => PictureLimitTests.Gif(1, 1, 1, 1),
            "empty" => [],
            _ => LoadPictureFileTests.Icon(file),
        };
        using var run = Read(PictureLine, """
            Dim p As Picture
            Set p = PropBag.ReadProperty("Picture", Nothing)
            Set v = PropBag.ReadProperty("Picture")
            Debug.Print p Is v
            Debug.Print p Is Nothing
            Debug.Print p.Type
            Debug.Print p.Width
            Debug.Print p.Height
            Debug.Print v.Type
            Debug.Print v.Width
            Debug.Print v.Height
            """, PictureLimitTests.ImageListRecord(bytes));
        Printed(run, false, false, type, width, height, type, width, height);
    }

    [AvaloniaTheory]
    [InlineData("")]
    [InlineData(", Nothing")]
    public void Non_picture_bytes_in_a_picture_raise_50003(string fallback)
    {
        using var run = Read(PictureLine, $"""
            On Error Resume Next
            Set v = PropBag.ReadProperty("Picture"{fallback})
            Debug.Print Err.Number
            Debug.Print Err.Description
            """, PictureLimitTests.ImageListRecord("not a picture"u8.ToArray()));
        Printed(run, 50003L, "Unexpected error");
    }

    // Policy guards. #9147 did not measure JPEG or PNG in a UserControl bag.
    private const string BagRefusal = "UserControl PropertyBag shape or conversion is unmeasured (#4741)";

    [AvaloniaTheory]
    [InlineData("cursor", "Cursor pictures outside LoadPicture are not implemented (#6525)")]
    [InlineData("metafile", "This metafile picture layout is not implemented (#6526)")]
    [InlineData("too large", "A picture this large is not implemented here (#5461)")]
    [InlineData("other class", BagRefusal)]
    [InlineData("jpeg", BagRefusal)]
    [InlineData("png", BagRefusal)]
    public void Unsupported_pictures_still_refuse(string kind, string refusal)
    {
        var record = PictureLimitTests.ImageListRecord(kind switch
        {
            "cursor" => LoadPictureFileTests.Cursor("32:1"),
            "metafile" => LoadPictureMetafileTests.Metafile(enhanced: false),
            "too large" => PictureLimitTests.Gif(65535, 65535, 1, 1),
            "jpeg" => PictureLimitTests.Jpeg(1, 1),
            "png" => PictureLimitTests.Png(1, 1),
            _ => LoadPictureFileTests.SizedBitmap(4, 4),
        });
        if (kind == "other class") record[4] = 3;
        foreach (var fallback in new[] { "", ", Nothing" })
        {
            using var run = Read(PictureLine, $"Set v = PropBag.ReadProperty(\"Picture\"{fallback})", record);
            run.Faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>().Which.Message.Should().Be(refusal);
        }
    }

    [AvaloniaFact]
    public void Two_placements_read_the_same_record()
    {
        var record = PictureLimitTests.ImageListRecord(LoadPictureFileTests.SizedBitmap(4, 4));
        using var run = new Run("", blocks: Block("P.Dial", "uc1", 0, extra: PictureLine)
            + Block("P.Dial", "uc2", 1, extra: PictureLine), frxBlobs: new Dictionary<int, byte[]> { [0] = record },
            controlCode: ReadProperties("Set v = PropBag.ReadProperty(\"Picture\")\nDebug.Print v.Width"));
        Printed(run, 106L, 106L);
    }

    [AvaloniaFact]
    public void The_Image_in_the_shown_UserControl_draws_the_saved_picture()
    {
        var file = LoadPictureFileTests.SizedBitmap(50, 20);
        using var run = new Run(Block("VB.Image", "Image1", 0), blocks: Block("P.Dial", "uc1", 0, extra: PictureLine),
            frxBlobs: new Dictionary<int, byte[]> { [0] = PictureLimitTests.ImageListRecord(file) },
            controlCode: """
                Private p As Picture
                Private Sub UserControl_ReadProperties(PropBag As PropertyBag)
                    Set p = PropBag.ReadProperty("Picture", Nothing)
                    Set Image1.Picture = p
                End Sub
                Private Sub UserControl_Show()
                    Debug.Print Image1.Picture.Width
                End Sub
                """);
        Printed(run, 1323L);
        var context = ((VBUserControl)run.Named("uc1")).Context!;
        context.InstanceEnv.TryGetVariableLocation("p", out var slot).Should().BeTrue();
        context.ExecutionContext.State[slot].Value.Should().BeOfType<PanelPicture>().Which.Limit.Should().Be(PictureLimits.Run);
        var image = (VBImage)run.Named("Image1");
        image.Picture.Should().Equal(file);
        using var target = new RenderTargetBitmap(new PixelSize(50, 20));
        target.Render(image);
        image.PictureOutcome.Should().Be(PictureDecodeOutcome.Decoded);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(14)]
    [InlineData(254)]
    [InlineData(255)]
    [InlineData(300)]
    [InlineData(40000)]
    public void Dollar_records_use_a_four_byte_length(int length)
    {
        var text = new string('a', length);
        CheckText(text, text);
    }

    [AvaloniaTheory]
    [InlineData("a\t\"b\"\r\nc", "a\t\"b\"\r\nc")]
    [InlineData("a\0b", "a")]
    public void Dollar_records_keep_whitespace_and_quotes_and_stop_at_NUL(string text, string expected) =>
        CheckText(text, expected);

    private static void CheckText(string text, string expected)
    {
        using var run = Read("Note = $\"Form1.frx\":0000", """
            v = PropBag.ReadProperty("Note", "fallback")
            Debug.Print TypeName(v)
            Debug.Print v
            Debug.Print PropBag.ReadProperty("Note")
            """, [.. BitConverter.GetBytes(text.Length), .. Encoding.ASCII.GetBytes(text)]);
        Printed(run, "String", expected, expected);
    }

    [AvaloniaFact]
    public void A_saved_note_replaces_the_empty_default()
    {
        using var run = Read("Note = $\"Form1.frx\":0000", "Debug.Print PropBag.ReadProperty(\"Note\", \"\")",
            [15, 0, 0, 0, .. "a line\r\nand two"u8]);
        Printed(run, "a line\r\nand two");
    }

    [AvaloniaFact]
    public void An_unreadable_text_record_refuses_instead_of_returning_the_default()
    {
        using var run = Read("Note = $\"Form1.frx\":0000", "Debug.Print PropBag.ReadProperty(\"Note\", \"fallback\")",
            [3, 0, 0, 0, 97, 0]);
        run.Faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>().Which.Message.Should().Contain("#4741");
    }

    // Code page 932 bytes from a-caption-tag-tooltiptext-or-combobox-text-in-the-frx.md, k4.
    [AvaloniaFact]
    public async Task The_inner_control_reads_the_outer_controls_ctx_in_the_programs_code_page()
    {
        var dir = ResolvedTemp.CreateDirectory("hexide-uc-ctx-");
        try
        {
            var inner = NestedUserControlProject.Control("Inner", code: ReadProperties("""
                Set v = PropBag.ReadProperty("Picture")
                Debug.Print v.Width
                Debug.Print PropBag.ReadProperty("Note", "fallback")
                """));
            NestedUserControlProject.Write(dir, "Inner.ctl", inner);
            var child = Block("p6584.Inner", "Inner1", 0, extra: "Note = $\"Outer.ctx\":0000\nPicture = \"Outer.ctx\":0009");
            NestedUserControlProject.Write(dir, "Outer.ctl", NestedUserControlProject.Control("Outer", child));
            File.WriteAllBytes(Path.Combine(dir, "Outer.ctx"),
                [5, 0, 0, 0, 0x82, 0xa0, 13, 10, 120, .. PictureLimitTests.ImageListRecord(LoadPictureFileTests.SizedBitmap(4, 4))]);
            var path = NestedUserControlProject.WriteProject(dir, "Outer", ["Outer", "Inner"]);
            var loaded = await new ProjectLoader { HostAnsi = new Vb6TextEncoding(932) }.LoadAsync(path, new Sink());
            using var run = new Run(loaded.Project.StartupForm!);
            Printed(run, 106L, "あ\r\nx");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [AvaloniaTheory]
    [InlineData("Font", FullFont, 14.25, 700, true)]
    [InlineData("HeaderFont", FullFont, 14.25, 700, true)]
    [InlineData("HeaderFont", "Italic = -1\nWeight = 700\nSize = 14.25\n" + Face + "\nUnderline = 0\nStrikethrough = 0\nCharset = 0", 14.25, 700, true)]
    [InlineData("HeaderFont", FullFont + "\nUnknown = 42", 14.25, 700, true)]
    [InlineData("HeaderFont", Face, 8.25, 400, false)]
    [InlineData("HeaderFont", Face + "\nSize = 14.25", 14.25, 400, false)]
    public void A_font_takes_its_saved_fields_and_defaults(string name, string fields, double size, int weight, bool italic)
    {
        using var run = Read($"BeginProperty {name} {FontClass}\n{fields}\nEndProperty", $"""
            Dim f As Font
            Set f = PropBag.ReadProperty("{name}")
            Debug.Print f.Name
            Debug.Print f.Size
            Debug.Print f.Weight
            Debug.Print f.Italic
            Debug.Print f.Charset
            Debug.Print f.Underline
            Debug.Print f.Strikethrough
            f.Size = 20
            Set v = PropBag.ReadProperty("{name}", Ambient.Font)
            Debug.Print f Is v
            Set UserControl.Font = v
            Debug.Print UserControl.Font Is v
            Debug.Print UserControl.Font.Size
            """);
        Printed(run, "Times New Roman", (decimal)size, weight, italic, 0, false, false, false, true, (decimal)size);
    }

    [AvaloniaTheory]
    [InlineData("")]
    [InlineData(", Ambient.Font")]
    public void Zero_font_size_raises_the_measured_HRESULT(string fallback)
    {
        using var run = Read($"BeginProperty HeaderFont {FontClass}\n{Face}\nSize = 0\nEndProperty", $"""
            On Error Resume Next
            Set v = PropBag.ReadProperty("HeaderFont"{fallback})
            Debug.Print Err.Number
            """);
        Printed(run, -2147467259L);
    }

    [AvaloniaFact]
    public void Zero_font_size_has_no_measured_error_description()
    {
        using var run = Read($"BeginProperty HeaderFont {FontClass}\n{Face}\nSize = 0\nEndProperty", """
            On Error Resume Next
            Set v = PropBag.ReadProperty("HeaderFont")
            Debug.Print Err.Number
            Debug.Print Err.Description
            """);
        run.Lib.Printed.Should().Equal(new Vb6Value(-2147467259L));
        run.Faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>().Which.Message.Should().Contain("#9147");
    }

    [AvaloniaFact]
    public void An_empty_face_in_a_full_Font_block_is_also_refused()
    {
        var fields = FullFont.Replace(Face, "Name = \"\"");
        using var run = Read($"BeginProperty Font {FontClass}\n{fields}\nEndProperty", "Set v = PropBag.ReadProperty(\"Font\")");
        run.Faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>().Which.Message.Should().Contain("#4741");
    }

    [AvaloniaTheory]
    [InlineData(FontClass, "Size = 14.25")]
    [InlineData(FontClass, "Name = \"\"")]
    [InlineData("{0BE35204-8F91-11CE-9DE3-00AA004BB851}", Face)]
    [InlineData("", Face)]
    public void A_font_needs_a_face_and_the_font_class(string clsid, string fields)
    {
        foreach (var fallback in new[] { "", ", Ambient.Font" })
        {
            using var run = Read($"BeginProperty HeaderFont {clsid}\n{fields}\nEndProperty",
                $"Set v = PropBag.ReadProperty(\"HeaderFont\"{fallback})");
            run.Faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>().Which.Message.Should().Contain("#4741");
        }
    }
}
