using HexIDE.Integration.Tests;
using static HexIDE.Runtime.Integration.Tests.Views.PictureThroughAFormTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/9134.
public class StdPictureTests
{
    private const string Explicit = "Dim p As StdPicture\nSet p = New StdPicture";
    private const string Automatic = "Dim p As New StdPicture";

    public static TheoryData<string, string, string> Assignments
    {
        get
        {
            var rows = new TheoryData<string, string, string>();
            foreach (var create in new[] { Explicit, Automatic })
            foreach (var target in new[] { "Me.Picture", "Picture1.Picture", "Image1.Picture", "Command1.Picture" })
            foreach (var verb in new[] { "Set ", "" })
                rows.Add(create, target, verb);
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Assignments))]
    public void The_owner_takes_an_empty_picture(string create, string target, string verb)
    {
        var run = Run($"""
            {create}
            Set {target} = {PictureFile("x24.bmp")}
            {verb}{target} = p
            Debug.Print ">" & {target}.Type
            """, inForm: true);

        run.Errors.Should().BeEmpty();
        Printed(run).Should().Equal(">0");
    }

    [AvaloniaTheory]
    [InlineData(Explicit)]
    [InlineData(Automatic)]
    public void An_AutoSize_box_keeps_its_size(string create)
    {
        var run = Run($"""
            {create}
            Dim w As Single, h As Single
            Picture1.AutoSize = True
            Set Picture1.Picture = {PictureFile("x24.bmp")}
            w = Picture1.Width
            h = Picture1.Height
            Set Picture1.Picture = p
            Debug.Print ">" & (Picture1.Width = w) & (Picture1.Height = h)
            """, inForm: true);

        run.Errors.Should().BeEmpty();
        Printed(run).Should().Equal(">TrueTrue");
    }

    private const string More = """
        Begin MSComctlLib.ImageList ImageList1
        End
        Begin MSComctlLib.StatusBar StatusBar1
           Height = 375
           Width = 6000
        End
        Begin MSComCtl2.FlatScrollBar Flat1
           Width = 1500
           Height = 255
        End
        Begin TabDlg.SSTab SSTab1
           Width = 1200
           Height = 600
        End
        Begin VB.CheckBox Check1
           Width = 600
           Height = 300
        End
        """;

    public static TheoryData<string, string, int> Errors
    {
        get
        {
            var rows = new TheoryData<string, string, int>();
            foreach (var create in new[] { Explicit, Automatic })
            {
                rows.Add(create, "Set Me.Icon = p", 380);
                rows.Add(create, "Set Me.MouseIcon = p", 380);
                rows.Add(create, "ImageList1.ListImages.Add , , p", 481);
                rows.Add(create, "Set StatusBar1.Panels(1).Picture = p", 481);
                rows.Add(create, "PaintPicture p, 0, 0", 481);
            }
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Errors))]
    public void A_new_picture_is_invalid_here(string create, string statement, int error)
    {
        var run = Run($"{create}\nOn Error Resume Next\n{statement}\nDebug.Print \">\" & Err.Number",
            inForm: true, more: More);

        run.Errors.Should().BeEmpty();
        Printed(run).Should().Equal(">" + error);
    }

    // A FlatScrollBar's MouseIcon differs from a form's (in-box-controls-the-flatscrollbar.md, #7700).
    [AvaloniaFact]
    public void A_FlatScrollBar_takes_it_as_an_empty_MouseIcon()
    {
        var run = Run("Set Flat1.MouseIcon = New StdPicture\nDebug.Print \">\" & Flat1.MouseIcon.Type",
            inForm: true, more: More);

        run.Errors.Should().BeEmpty();
        Printed(run).Should().Equal(">0");
    }

    [AvaloniaTheory]
    [InlineData("Set Check1.Picture = p")]
    [InlineData("Set Command1.DownPicture = p")]
    [InlineData("Set Command1.DisabledPicture = p")]
    [InlineData("Set Picture1.DragIcon = p")]
    [InlineData("Set SSTab1.Picture = p")]
    [InlineData("Set SSTab1.TabPicture(0) = p")]
    [InlineData("Set panel = StatusBar1.Panels.Add(, , , , p)")]
    public void Unmeasured_picture_stores_refuse(string statement)
    {
        var run = Run($"{Explicit}\n{statement}", inForm: true, more: More);

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>().Which.Message.Should().Contain("#9134");
    }
}
