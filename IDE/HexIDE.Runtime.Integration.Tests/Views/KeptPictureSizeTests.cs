using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.XUnit;

namespace HexIDE.Runtime.Integration.Tests.Views;

// PictureBox Image sizing, measured in VB6 SP6 native and p-code: https://github.com/hexide-io/HexIDE/issues/9333.
public class KeptPictureSizeTests
{
    private static void Run(LoadPictureFileTests.Pictures files, bool saved, string code)
    {
        var designer = $"""
            Begin VB.PictureBox Picture1
               {(saved ? "AutoRedraw = -1" : "")}
               Appearance = 1
               BorderStyle = 1
               BackColor = &H00FFFFFF&
               Width = 1500
               Height = 600
            End
            Begin VB.PictureBox source
               AutoRedraw = -1
               BorderStyle = 0
               Width = 300
               Height = 300
            End
            """;
        var project = MDIChildRuntimeTests.CreateProject("Form1.Show", designer, ordinaryForm: true, form1Load: $"""
            Dim v As Variant, p As StdPicture, held As StdPicture
            {(saved ? "" : "Picture1.AutoRedraw = True")}
            source.PSet (0, 0), vbBlue
            Set p = source.Image
            {code}
            """);
        project.AbsolutePath = files.PathFor("p.vbp");
        var run = MDIChildRuntimeTests.RunProject(project, ordinaryForm: true);
        run.Errors.Should().BeEmpty();
    }

    private static (int Width, int Height) SizeOf(string path)
    {
        var bmp = File.ReadAllBytes(path);
        return (BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(18)), BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(22)));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SavePicture_writes_the_size_at_the_first_line(bool saved)
    {
        using var files = new LoadPictureFileTests.Pictures();
        Run(files, saved, """
            Picture1.Width = 1000: Picture1.Height = 1200
            Picture1.Line (0, 0)-(990, 1190), vbRed, BF
            SavePicture Picture1.Image, App.Path & "\small.bmp"
            """);
        SizeOf(files.PathFor("small.bmp")).Should().Be((63, 76));
    }

    public static IEnumerable<object[]> FirstUses() => WithAutoRedraw(
        "Picture1.Line (0, 0)-(50, 50), vbRed, BF", "Picture1.PSet (0, 0), vbRed", "Picture1.Print \"a\"",
        "Picture1.PaintPicture p, 0, 0", "v = Picture1.Point(0, 0)", "v = Picture1.hDC", "Set held = Picture1.Image",
        "v = Picture1.TextWidth(\"a\")");

    [AvaloniaTheory]
    [MemberData(nameof(FirstUses))]
    public void First_use_starts_at_the_current_size_and_then_keeps_it(string first, bool saved)
    {
        using var files = new LoadPictureFileTests.Pictures();
        Run(files, saved, $"""
            Picture1.Width = 1000
            {first}
            Picture1.Width = 900: Picture1.Height = 1200
            SavePicture Picture1.Image, App.Path & "\kept.bmp"
            """);
        SizeOf(files.PathFor("kept.bmp")).Should().Be((63, 76));
    }

    public static IEnumerable<object[]> BeforeFirstUse() => WithAutoRedraw(
        "Picture1.AutoRedraw = True", "Picture1.Cls", "Picture1.Refresh", "Picture1.CurrentX = 15", "Picture1.BackColor = vbBlue",
        "Picture1.ForeColor = vbRed", "Picture1.Font.Size = 12", "Picture1.ScaleMode = 3", "Set Picture1.Picture = p",
        "Set held = Picture1.Picture", "Picture1.Visible = False: Picture1.Visible = True", "DoEvents");

    [AvaloniaTheory]
    [MemberData(nameof(BeforeFirstUse))]
    public void Only_the_first_use_sets_the_size(string before, bool saved)
    {
        using var files = new LoadPictureFileTests.Pictures();
        Run(files, saved, $"""
            {before}
            Picture1.Width = 1000: Picture1.Height = 1200
            SavePicture Picture1.Image, App.Path & "\first.bmp"
            """);
        SizeOf(files.PathFor("first.bmp")).Should().Be((63, 76));
    }

    public static IEnumerable<object[]> Droppers() => WithAutoRedraw(
        "Picture1.Cls", "Picture1.BackColor = Picture1.BackColor", "Set Picture1.Picture = p", "Set Picture1.Picture = LoadPicture()",
        "Set Picture1.Picture = Nothing", "Set Picture1.Picture = Picture1.Image");

    [AvaloniaTheory]
    [MemberData(nameof(Droppers))]
    public void Clearing_starts_a_new_size_and_a_held_Image_keeps_its_pixels(string drop, bool saved)
    {
        using var files = new LoadPictureFileTests.Pictures();
        Run(files, saved, $"""
            Picture1.Line (0, 0)-(990, 500), vbRed, BF
            Set held = Picture1.Image
            SavePicture held, App.Path & "\before.bmp"
            {drop}
            Picture1.Width = 1000: Picture1.Height = 1200
            SavePicture Picture1.Image, App.Path & "\next.bmp"
            SavePicture held, App.Path & "\held.bmp"
            """);
        SizeOf(files.PathFor("next.bmp")).Should().Be((63, 76));
        SizeOf(files.PathFor("held.bmp")).Should().Be((96, 36));
        File.ReadAllBytes(files.PathFor("held.bmp")).Should().Equal(File.ReadAllBytes(files.PathFor("before.bmp")));
    }

    [AvaloniaTheory]
    [InlineData("Picture1.BackColor = vbBlue")]
    [InlineData("Set Picture1.Picture = p")]
    public void An_assignment_drops_the_size_even_if_only_TextWidth_used_it(string drop)
    {
        using var files = new LoadPictureFileTests.Pictures();
        Run(files, saved: true, $"""
            v = Picture1.TextWidth("a")
            {drop}
            Picture1.Width = 1000: Picture1.Height = 1200
            SavePicture Picture1.Image, App.Path & "\next.bmp"
            """);
        SizeOf(files.PathFor("next.bmp")).Should().Be((63, 76));
    }

    public static IEnumerable<object[]> Keepers() => WithAutoRedraw(
        "Picture1.AutoRedraw = False: Picture1.AutoRedraw = True",
        "Picture1.AutoRedraw = False: Picture1.Cls: Picture1.AutoRedraw = True",
        "Picture1.Refresh", "Picture1.Visible = False: Picture1.Visible = True");

    [AvaloniaTheory]
    [MemberData(nameof(Keepers))]
    public void Keeping_the_picture_preserves_its_size_and_pixels(string keep, bool saved)
    {
        using var files = new LoadPictureFileTests.Pictures();
        Run(files, saved, $"""
            Picture1.Line (0, 0)-(990, 500), vbRed, BF
            Set held = Picture1.Image
            SavePicture held, App.Path & "\before.bmp"
            Picture1.Width = 1000
            {keep}
            SavePicture Picture1.Image, App.Path & "\after.bmp"
            """);
        SizeOf(files.PathFor("after.bmp")).Should().Be((96, 36));
        File.ReadAllBytes(files.PathFor("after.bmp")).Should().Equal(File.ReadAllBytes(files.PathFor("before.bmp")));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Growth_keeps_the_marks_and_a_held_Image_keeps_its_size(bool saved)
    {
        using var files = new LoadPictureFileTests.Pictures();
        Run(files, saved, """
            Picture1.PSet (0, 0), vbRed
            Set held = Picture1.Image
            SavePicture held, App.Path & "\before.bmp"
            Picture1.Width = 1800: Picture1.Width = 1000
            Picture1.Height = 1350: Picture1.Height = 1200
            SavePicture Picture1.Image, App.Path & "\grown.bmp"
            SavePicture held, App.Path & "\held.bmp"
            """);
        var grown = files.PathFor("grown.bmp");
        SizeOf(grown).Should().Be((116, 86));
        var bmp = File.ReadAllBytes(grown);
        var start = BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(10));
        const int stride = 116 * 3;
        bmp.AsSpan(start + 85 * stride, 3).ToArray().Should().Equal(0, 0, 255);
        bmp.AsSpan(start + 115 * 3, 3).ToArray().Should().Equal(255, 255, 255);
        File.ReadAllBytes(files.PathFor("held.bmp")).Should().Equal(File.ReadAllBytes(files.PathFor("before.bmp")));
    }

    private static IEnumerable<object[]> WithAutoRedraw(params string[] statements)
    {
        foreach (var statement in statements)
        {
            yield return [statement, false];
            yield return [statement, true];
        }
    }
}
