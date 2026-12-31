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

    // What takes a new picture and what doesn't, before and after a program has read its Type. Once that's read, it's what LoadPicture() gives.
    public static TheoryData<string, string, string, string> Places
    {
        get
        {
            var rows = new TheoryData<string, string, string, string>();
            foreach (var (icon, old) in new[] { ("Me.Icon", 3), ("Me.MouseIcon", 0), ("Picture1.DragIcon", 0) })
                rows.Add($"Set {icon} = p", $"{icon}.Type & ({icon} Is p)", $"380 {old}False 0", "0 0True 0");
            rows.Add("CallByName Command1, \"MouseIcon\", VbSet, p", "Command1.MouseIcon.Type & (Command1.MouseIcon Is p)", "380 0False 0", "0 0True 0");
            foreach (var picture in new[] { "Check1.Picture", "Check1.DownPicture", "Command1.DownPicture", "Command1.DisabledPicture" })
                rows.Add($"Set {picture} = p", $"{picture}.Type & ({picture} Is p)", "0 0True 0", "0 0True 0");
            foreach (var tab in new[] { "SSTab1.Picture", "SSTab1.TabPicture(0)" })
                rows.Add($"Set {tab} = p", $"{tab}.Type & ({tab} Is p)", "0 0False 0", "0 0True 0");
            rows.Add("Set StatusBar1.Panels(1).Picture = p", "(StatusBar1.Panels(1).Picture Is Nothing)", "481 True 0", "0 False 0");
            rows.Add("StatusBar1.Panels.Add , , \"x\", , p", "StatusBar1.Panels.Count", "481 1 0", "0 2 0");
            rows.Add("ImageList1.ListImages.Add , , p", "ImageList1.ListImages.Count", "481 0 0", "481 0 0");
            rows.Add("PaintPicture p, 0, 0", "0", "481 0 0", "481 0 0");
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Places))]
    public void Where_it_is_taken(string statement, string read, string untouched, string afterItsType)
    {
        foreach (var (before, expected) in new[] { ("", untouched), ("e = p.Type", afterItsType) })
        {
            var run = Run($"""
                {Explicit}
                Dim e As Long, r As String
                {before}
                On Error Resume Next
                {statement}
                e = Err.Number
                Err.Clear
                r = {read}
                Debug.Print ">" & e & " " & r & " " & p.Type
                """, inForm: true, more: More);

            run.Errors.Should().BeEmpty();
            Printed(run).Should().Equal([">" + expected], $"it was {(before == "" ? "untouched" : "read")}");
        }
    }

    [AvaloniaFact]
    public void A_refused_icon_leaves_the_old_one()
    {
        var run = Run("""
            Dim p As New StdPicture, old As StdPicture
            Set old = Me.Icon
            Set Picture1.DragIcon = old
            On Error Resume Next
            Set Picture1.DragIcon = p
            Debug.Print ">" & Err.Number & (Picture1.DragIcon Is old)
            """, inForm: true, more: More);

        run.Errors.Should().BeEmpty();
        Printed(run).Should().Equal(">380True");
    }
}
