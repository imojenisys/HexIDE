using System.IO;
using System.Threading.Tasks;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code, https://github.com/hexide-io/HexIDE/issues/9348.
public class PictureHandleTests : WindowTestFixture
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           Begin VB.PictureBox Picture1
              ScaleMode = 3
              Width = 1800
              Height = 1200
           End
           Begin VB.Image Image1
           End
           Begin VB.CommandButton Command1
              Style = 1
           End
           Begin VB.OptionButton Option1
              Style = 1
           End
           Begin VB.CheckBox Check1
              Style = 1
           End
           Begin VB.Label Label1
           End
           Begin VB.TextBox Text1
           End
           Begin VB.Frame Frame1
           End
           Begin VB.ListBox List1
           End
           Begin VB.ComboBox Combo1
           End
           Begin TabDlg.SSTab SSTab1
           End
           Begin MSComctlLib.ListView ListView1
           End
           Begin MSComctlLib.StatusBar Bar
           End
           Begin MSComctlLib.ImageList Images
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private static string Fixture(string name) =>
        Path.Combine(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "SavePicture", name);

    private static Task<List<Vb6Value>> RunInForm(string body) => ContainerRuntimeHarness.RunSubMain(
        Form + $"\nPublic Sub Probe()\n{body}\nEnd Sub\n", """
        Sub Main()
            Load Form1
            Form1.Probe
            Unload Form1
        End Sub
        """);

    public static TheoryData<string, string> PicturePutsWithoutSet
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var file in new[] { "x.ico", "x24.bmp", "x.gif", "x.jpg", "mono.cur", "colour.cur" })
                foreach (var target in new[] { "SSTab1.Picture", "Me.SSTab1.Picture", "Bar.Panels(1).Picture", "Me.Bar.Panels(1).Picture" })
                    data.Add(file, target);
            return data;
        }
    }

    // #9361, first SP6 table (native and p-code).
    [AvaloniaTheory]
    [MemberData(nameof(PicturePutsWithoutSet))]
    public async Task TabsAndPanelsKeepThePictureAndHandleWithoutSet(string file, string target)
    {
        using var files = new LoadPictureFileTests.Pictures();
        var path = file.EndsWith(".cur", StringComparison.Ordinal)
            ? files.Write(file, LoadPictureFileTests.Cursor(file == "mono.cur" ? "32:1" : "32:4")) : Fixture(file);
        var values = await RunInForm($"""
            Bar.Panels.Clear
            Bar.Panels.Add
            Dim p As StdPicture
            Set p = LoadPicture("{path}")
            {target} = p
            Debug.Print {target} Is p, {target}.Handle = p.Handle
            """);
        values.Select(v => v.Value).Should().Equal(true, true);
    }

    public static TheoryData<string, string, object?, long> IPictureRows
    {
        get
        {
            const long failure = -2147467259L;
            var data = new TheoryData<string, string, object?, long>();
            foreach (var (source, attributes, isBitmap, keepsFormat) in new[]
            {
                ("LoadPicture()", 0L, false, false),
                ("LoadPicture(\"$bmp\")", 0L, true, false),
                ("LoadPicture(\"$ico\")", 2L, false, false),
                ("New StdPicture", 0L, false, true),
            })
            {
                data.Add(source, "Debug.Print p.Attributes", attributes, 0L);
                data.Add(source, "Debug.Print p.CurDC", isBitmap ? 0L : null, isBitmap ? 0L : failure);
                data.Add(source, "Debug.Print p.KeepOriginalFormat", keepsFormat, 0L);
                data.Add(source, "p.KeepOriginalFormat = 1: Debug.Print aliasPicture.KeepOriginalFormat", keepsFormat, keepsFormat ? 0L : failure);
                data.Add(source, "Debug.Print p.hPal", isBitmap ? 0L : null, isBitmap ? 0L : failure);
                data.Add(source, isBitmap ? "p.hPal = 1: Debug.Print aliasPicture.hPal" : "p.hPal = 1",
                    isBitmap ? 1L : null, isBitmap ? 0L : failure);
            }
            return data;
        }
    }

    // #9361, second SP6 table (native and p-code). Read through a second IPicture reference after a successful put.
    [AvaloniaTheory]
    [MemberData(nameof(IPictureRows))]
    public async Task IPictureMembers(string source, string statement, object? expected, long error)
    {
        source = source.Replace("$bmp", Fixture("x24.bmp")).Replace("$ico", Fixture("x.ico"));
        var values = await RunInForm($"""
            Dim p As IPicture, aliasPicture As stdole.IPicture
            Set p = {source}
            Set aliasPicture = p
            On Error Resume Next
            {statement}
            Debug.Print Err.Number, Err.Description
            """);
        object?[] expectedValues = expected is null ? [error, "Automation error"]
            : [expected, error, error == 0L ? "" : "Automation error"];
        values.Select(v => v.Value).Should().Equal(expectedValues);
    }

    [AvaloniaTheory]
    [InlineData("LoadPicture()")]
    [InlineData("LoadPicture(\"$bmp\")")]
    [InlineData("LoadPicture(\"$ico\")")]
    [InlineData("New StdPicture")]
    public async Task StdPictureHidesTheThreeIPictureMembers(string source)
    {
        source = source.Replace("$bmp", Fixture("x24.bmp")).Replace("$ico", Fixture("x.ico"));
        var values = await RunInForm($"""
            Dim p As StdPicture
            Set p = {source}
            On Error Resume Next
            Debug.Print p.Attributes
            Debug.Print Err.Number
            Err.Clear
            Debug.Print p.CurDC
            Debug.Print Err.Number
            Err.Clear
            Debug.Print p.KeepOriginalFormat
            Debug.Print Err.Number
            Err.Clear
            p.KeepOriginalFormat = 1
            Debug.Print Err.Number
            """);
        values.Select(v => v.Value).Should().Equal(438L, 438L, 438L, 438L);
    }

    [AvaloniaTheory]
    [InlineData("Picture1.Picture")]
    [InlineData("Image1.Picture")]
    [InlineData("Me.Picture")]
    [InlineData("Command1.Picture")]
    [InlineData("Option1.Picture")]
    [InlineData("Check1.Picture")]
    [InlineData("Command1.DownPicture")]
    [InlineData("Command1.DisabledPicture")]
    [InlineData("SSTab1.Picture")]
    [InlineData("SSTab1.TabPicture(0)")]
    [InlineData("Me.MouseIcon")]
    [InlineData("Picture1.MouseIcon")]
    [InlineData("Image1.MouseIcon")]
    [InlineData("Command1.MouseIcon")]
    [InlineData("Option1.MouseIcon")]
    [InlineData("Check1.MouseIcon")]
    [InlineData("Label1.MouseIcon")]
    [InlineData("Text1.MouseIcon")]
    [InlineData("Frame1.MouseIcon")]
    [InlineData("List1.MouseIcon")]
    [InlineData("Combo1.MouseIcon")]
    [InlineData("Picture1.DragIcon")]
    [InlineData("Image1.DragIcon")]
    [InlineData("Command1.DragIcon")]
    [InlineData("Option1.DragIcon")]
    [InlineData("Check1.DragIcon")]
    [InlineData("Label1.DragIcon")]
    [InlineData("Text1.DragIcon")]
    [InlineData("Frame1.DragIcon")]
    [InlineData("List1.DragIcon")]
    [InlineData("Combo1.DragIcon")]
    public async Task AnUntouchedPictureIsAnEmptyObject(string member)
    {
        var values = await RunInForm($"""
            Dim p As Object
            Set p = {member}
            Debug.Print p.Handle, p.Type, p.Width, p.Height, TypeName(p), p Is Nothing
            """);
        values.Select(v => v.Value).Should().Equal(0L, (short)0, 0L, 0L, "Picture", false);
    }

    [AvaloniaTheory]
    [InlineData("Me.Icon", 3)]
    [InlineData("Picture1.Image", 1)]
    [InlineData("Me.Image", 1)]
    public async Task DefaultIconAndUndrawnImagesHaveHandles(string member, short type)
    {
        var values = await RunInForm($"""
            Dim p As Object
            Set p = {member}
            Debug.Print p.Handle <> 0, p.Type
            If p.Type = 3 Then Debug.Print p.Width Else Debug.Print p.hPal
            """);
        values.Select(v => v.Value).Should().Equal(true, type, type == 3 ? 847L : 0L);
    }

    [AvaloniaTheory]
    [InlineData("ListView1.Picture")]
    [InlineData("Bar.Panels(1).Picture")]
    public async Task AnAbsentListViewOrPanelPictureIsNothing(string member)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var values = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Bar.Panels.Clear
            Bar.Panels.Add
            Debug.Print {member} Is Nothing
            On Error Resume Next
            Debug.Print {member}.Handle
            Debug.Print Err.Number
            """);
        values.Select(v => v.Value).Should().Equal(true, 91L);
    }

    [AvaloniaTheory]
    [InlineData("x.ico", false)]
    [InlineData("x24.bmp", true)]
    [InlineData("x.gif", true)]
    [InlineData("x.jpg", true)]
    [InlineData("mono.cur", false)]
    [InlineData("colour.cur", false)]
    [InlineData("image.wmf", false)]
    [InlineData("image.emf", false)]
    public async Task LoadingTheSameFileTwiceGivesTwoHandles(string file, bool hasPalette)
    {
        using var files = new LoadPictureFileTests.Pictures();
        var path = file switch
        {
            "mono.cur" => files.Write(file, LoadPictureFileTests.Cursor("32:1")),
            "colour.cur" => files.Write(file, LoadPictureFileTests.Cursor("32:4")),
            "image.wmf" => files.Write(file, LoadPictureMetafileTests.Metafile(enhanced: false)),
            "image.emf" => files.Write(file, LoadPictureMetafileTests.Metafile(enhanced: true)),
            _ => Fixture(file),
        };
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var values = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim a As StdPicture, b As StdPicture, h As Long, palette As Long
            Set a = LoadPicture("{path}")
            h = a.Handle
            Debug.Print TypeName(a.Handle), h <> 0, h = a.Handle
            Set b = a
            Debug.Print b.Handle = h, b Is a
            Set b = LoadPicture("{path}")
            Debug.Print b.Handle <> 0, (a = b)
            On Error Resume Next
            palette = a.hPal
            Debug.Print palette, Err.Number
            Err.Clear
            a.hPal = 0
            Debug.Print Err.Number
            """);
        var error = hasPalette ? 0L : -2147467259L;
        values.Select(v => v.Value).Should().Equal("Long", true, true, true, true, true, false, 0L, error, error);
    }

    [AvaloniaTheory]
    [InlineData("x24.bmp")]
    [InlineData("x.jpg")]
    [InlineData("x.gif")]
    [InlineData("mono.cur")]
    [InlineData("colour.cur")]
    public async Task PictureControlsKeepTheHandleOfTheFileTheyTake(string file)
    {
        using var files = new LoadPictureFileTests.Pictures();
        var path = file.EndsWith(".cur", StringComparison.Ordinal)
            ? files.Write(file, LoadPictureFileTests.Cursor(file == "mono.cur" ? "32:1" : "32:4")) : Fixture(file);
        var values = await RunInForm($"""
            Dim p As StdPicture
            Set p = LoadPicture("{path}")
            Picture1.Picture = p
            Set Image1.Picture = Picture1.Picture
            Debug.Print Picture1.Picture Is p, Image1.Picture Is p
            Debug.Print p.Handle <> 0, Picture1.Picture.Handle = p.Handle, Image1.Picture.Handle = p.Handle
            """);
        values.Select(v => v.Value).Should().Equal(true, true, true, true, true);
    }

    [AvaloniaTheory]
    [InlineData("Picture1.Picture = p", "Picture1.Picture")]
    [InlineData("Set Picture1.Picture = p", "Picture1.Picture")]
    [InlineData("Set Picture1.Picture = p: Image1.Picture = Picture1.Picture", "Image1.Picture")]
    [InlineData("Me.Picture = p", "Me.Picture")]
    [InlineData("Set Me.Icon = p", "Me.Icon")]
    [InlineData("Set Me.MouseIcon = p", "Me.MouseIcon")]
    [InlineData("Set Picture1.MouseIcon = p", "Picture1.MouseIcon")]
    [InlineData("Picture1.DragIcon = p", "Picture1.DragIcon")]
    [InlineData("Command1.Picture = p", "Command1.Picture")]
    [InlineData("Set SSTab1.Picture = p", "SSTab1.Picture")]
    [InlineData("Set ListView1.Picture = p", "ListView1.Picture")]
    [InlineData("ListView1.Picture = p", "ListView1.Picture")]
    [InlineData("Bar.Panels.Clear: Bar.Panels.Add: Set Bar.Panels(1).Picture = p", "Bar.Panels(1).Picture")]
    [InlineData("Images.ListImages.Add , , p", "Images.ListImages(1).Picture")]
    public async Task AnAssignedPictureKeepsItsHandleAndIdentity(string put, string read)
    {
        var values = await RunInForm($"""
            Dim p As StdPicture, q As StdPicture, h As Long
            Set p = LoadPicture("{Fixture("x.ico")}")
            h = p.Handle
            {put}
            Set q = {read}
            Debug.Print p Is q, h = q.Handle
            """);
        values.Select(v => v.Value).Should().Equal(true, true);
    }

    [AvaloniaTheory]
    [InlineData("h = Picture1.Picture.Handle", "copied = SSTab1.Picture.Handle")]
    [InlineData("", "h = Picture1.Picture.Handle: copied = SSTab1.Picture.Handle")]
    [InlineData("", "copied = SSTab1.Picture.Handle: h = Picture1.Picture.Handle")]
    public async Task CopiesOfTheSamePictureShareEvenAnUnreadHandle(string before, string after)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var values = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim h As Long, copied As Long
            Set Picture1.Picture = LoadPicture("{Fixture("x24.bmp")}")
            {before}
            Set SSTab1.Picture = Picture1
            {after}
            Debug.Print copied <> 0, copied = h, SSTab1.Picture Is Picture1.Picture
            """);
        values.Select(v => v.Value).Should().Equal(true, true, false);
    }

    [AvaloniaFact]
    public async Task ThePictureBoxDefaultAndItsPictureUseTheHandle()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var values = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim p As StdPicture, h As Long
            If Picture1 Then Debug.Print True Else Debug.Print False
            Debug.Print Image1.Picture = 0
            Set p = LoadPicture("{Fixture("x24.bmp")}")
            Set Picture1.Picture = p
            h = p.Handle
            If Picture1 Then Debug.Print True Else Debug.Print False
            Debug.Print Picture1.Picture = h
            Set Picture1.Picture = Nothing
            Debug.Print Picture1.Picture.Handle, p.Handle = h
            """);
        values.Select(v => v.Value).Should().Equal(false, true, true, true, 0L, true);
    }

    [AvaloniaTheory]
    [InlineData("Picture1.Picture")]
    [InlineData("Image1.Picture")]
    [InlineData("Me.Picture")]
    [InlineData("Command1.Picture")]
    public async Task AControlTakingANewStdPictureInitializesIt(string target)
    {
        var values = await RunInForm($"""
            Dim p As StdPicture
            Set p = New StdPicture
            Set {target} = p
            Debug.Print {target}.Type, {target}.Handle, p.Type
            """);
        values.Select(v => v.Value).Should().Equal((short)0, 0L, (short)0);
    }

    [AvaloniaFact]
    public async Task AFullPictureUsedAsAValue()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var values = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim p As Object, h As Long, x
            Set p = LoadPicture("{Fixture("x24.bmp")}")
            h = p.Handle
            If p Then Debug.Print True Else Debug.Print False
            If Not p Then Debug.Print True Else Debug.Print False
            x = p
            Debug.Print h <> 0, p = 0, x = h, VarType(x), VarType(p)
            Debug.Print CLng(p) = h, CStr(p) = CStr(h), (p & "") = CStr(h), p
            Debug.Print Hex$(p) = Hex$(h), Str$(p) = Str$(h), CBool(p)
            Debug.Print IsNumeric(p), IsObject(p), TypeName(CVar(p))
            Debug.Print TypeOf p Is StdPicture, TypeOf p Is IPicture
            Debug.Print CallByName(p, "Handle", VbGet) = h, h
            """);
        var printed = values.Select(v => v.Value).ToArray();
        printed.Should().Equal(true, true, true, false, true, (short)3, (short)3, true, true, true, printed[^1],
            true, true, true, true, true, "Picture", true, true, true, printed[^1]);
    }

    [AvaloniaFact]
    public async Task DrawingRetainsOrReplacesTheImageHandle()
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form);
        var values = await ContainerRuntimeHarness.Run(ctx, env, $"""
            Dim previous As StdPicture, h As Long
            Picture1.AutoRedraw = True
            Set previous = Picture1.Image
            h = previous.Handle
            Picture1.Line (0, 0)-(10, 10)
            Debug.Print Picture1.Image.Handle = h
            Picture1.Width = 1200
            Debug.Print Picture1.Image.Handle = h
            Picture1.AutoRedraw = False
            Picture1.Cls
            Debug.Print Picture1.Image.Handle = h
            Picture1.AutoRedraw = True
            Debug.Print Picture1.Image.Handle = h
            Picture1.Width = 2100
            Debug.Print Picture1.Image.Handle <> h, previous.Handle = h
            h = Picture1.Image.Handle
            Picture1.BackColor = vbRed
            Debug.Print Picture1.Image.Handle <> h
            h = Picture1.Image.Handle
            Picture1.Cls
            Debug.Print Picture1.Image.Handle <> h
            h = Picture1.Image.Handle
            Set Picture1.Picture = LoadPicture("{Fixture("x24.bmp")}")
            Debug.Print Picture1.Image.Handle <> h
            h = Picture1.Image.Handle
            Set Picture1.Picture = Picture1.Image
            Debug.Print Picture1.Picture.Handle <> Picture1.Image.Handle, Picture1.Picture.Handle <> h
            """);
        values.Select(v => v.Value).Should().Equal(Enumerable.Repeat<object>(true, 11));
    }

    [AvaloniaFact]
    public async Task AHandleCannotBeUsedAsADrawingContext()
    {
        var run = () => RunInForm($"""
            Dim p As StdPicture, h As Long
            Set p = LoadPicture("{Fixture("x.ico")}")
            h = Picture1.hDC
            Images.ListImages.Add , , p
            Images.ListImages(1).Draw p.Handle, 0, 0
            """);
        await run.Should().ThrowAsync<NotImplementedException>().WithMessage("*hDC*from outside the program*#4849*");
    }

    [AvaloniaFact]
    public async Task ADeclareStillRefusesTheNativeCallByName()
    {
        var run = () => ContainerRuntimeHarness.RunSubMain(Form, $"""
            Private Declare Sub FreeHandle Lib "native.so" (ByVal h As Long)
            Sub Main()
                Dim p As StdPicture
                Set p = LoadPicture("{Fixture("x.ico")}")
                FreeHandle p.Handle
            End Sub
            """);
        await run.Should().ThrowAsync<NotImplementedException>().WithMessage("Calling FreeHandle in native.so isn't implemented yet: HexIDE doesn't call native code (#6383)");
    }
}
