using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/9134.
public class StdPictureTests : BaseVBTestFixture
{
    private const string Explicit = "Dim p As StdPicture\nSet p = New StdPicture";
    private const string Automatic = "Dim p As New StdPicture";

    [Theory]
    [InlineData(Explicit)]
    [InlineData(Automatic)]
    [InlineData("Dim p As stdole.StdPicture\nSet p = New stdole.StdPicture")]
    [InlineData("Dim p As New stdole.StdPicture")]
    public async Task A_new_picture_has_no_image(string create)
    {
        await Run(create + "\n" + """
            Debug.Print TypeName(p)
            Debug.Print p Is Nothing
            Debug.Print p.Type
            Debug.Print p.Handle
            Debug.Print p.Width
            Debug.Print p.Height
            """);
        AssertDebugLog(["Picture", false, -1, new(0L), new(0L), new(0L)]);
    }

    [Theory]
    [InlineData("StdPicture")]
    [InlineData("IPicture")]
    [InlineData("IPictureDisp")]
    [InlineData("stdole.StdPicture")]
    [InlineData("stdole.IPicture")]
    [InlineData("stdole.IPictureDisp")]
    public async Task TypeOf_recognises_a_new_picture(string type)
    {
        await Run($"""
            {Explicit}
            Dim q As New StdPicture
            Debug.Print TypeOf p Is {type}, TypeOf q Is {type}
            """);
        AssertDebugLog([true, true]);
    }

    [Theory]
    [InlineData("Other")]
    [InlineData("StdPicture")]
    public async Task A_new_picture_is_no_project_class(string type)
    {
        await RunClasses($"Dim p As New stdole.StdPicture\nDebug.Print TypeOf p Is {type}", (type, "Public Value As Long"));
        AssertDebugLog([false]);
    }

    [Theory]
    [InlineData(Explicit)]
    [InlineData(Automatic)]
    public async Task A_local_pictures_default_member_is_its_handle(string create)
    {
        await Run($"""
            Private Sub CheckPicture()
                {create}
                Debug.Print p = 0
                Debug.Print p & ""
                Debug.Print VarType(p)
            End Sub
            CheckPicture
            """);
        AssertDebugLog([true, "0", new(3L)]);
    }

    [Theory]
    [InlineData(Explicit)]
    [InlineData(Automatic)]
    public async Task Reading_hPal_fails(string create)
    {
        await Run(create + "\nOn Error Resume Next\nDebug.Print p.hPal\nDebug.Print Err.Number, Err.Description");
        AssertDebugLog([new(-2147467259L), "Method '~' of object '~' failed"]);
    }

    [Theory]
    [InlineData(Explicit, "Type")]
    [InlineData(Automatic, "Type")]
    [InlineData(Explicit, "Handle")]
    [InlineData(Automatic, "Handle")]
    public async Task Assigning_a_read_only_member_raises_438(string create, string member)
    {
        await Run($"{create}\nOn Error Resume Next\np.{member} = 1\nDebug.Print Err.Number");
        AssertDebugLog([new(438L)]);
    }

    [Theory]
    [InlineData("Dim p(1) As StdPicture\nSet p(1) = New StdPicture", "p(1)")]
    [InlineData("Dim p(1) As New StdPicture", "p(1)")]
    [InlineData("Dim p() As New StdPicture\nReDim p(1) As New StdPicture", "p(1)")]
    [InlineData("Private Type T\np As StdPicture\nEnd Type\nDim u As T\nSet u.p = New StdPicture", "u.p")]
    [InlineData("Private Type T\np As New StdPicture\nEnd Type\nDim u As T", "u.p")]
    [InlineData("Private Type T\np(1) As New stdole.StdPicture\nEnd Type\nDim u As T", "u.p(1)")]
    public async Task An_element_or_field_holds_the_picture(string code, string target)
    {
        await Run($"{code}\nDebug.Print TypeName({target})\nDebug.Print {target}.Type");
        AssertDebugLog(["Picture", -1]);
    }

    [Theory]
    [InlineData("With New StdPicture")]
    [InlineData("With New stdole.StdPicture")]
    [InlineData(Automatic + "\nWith p")]
    public async Task With_reads_the_picture(string start)
    {
        await Run($"{start}\nDebug.Print .Type\nEnd With");
        AssertDebugLog([-1]);
    }

    [Theory]
    [InlineData("ShowPicture New StdPicture")]
    [InlineData(Automatic + "\nShowPicture p")]
    public async Task A_picture_argument_receives_the_object(string call)
    {
        await Run($"""
            Private Sub ShowPicture(ByVal picture As StdPicture)
                Debug.Print TypeName(picture), picture.Type
            End Sub
            {call}
            """);
        AssertDebugLog(["Picture", -1]);
    }

    [Theory]
    [InlineData("Object")]
    [InlineData("Variant")]
    [InlineData("Picture")]
    [InlineData("IPictureDisp")]
    public async Task Set_hands_on_the_picture(string type)
    {
        await Run($"""
            Dim target As {type}, p As New StdPicture
            Set target = New StdPicture
            Debug.Print TypeName(target), target.Type
            Set target = p
            Debug.Print TypeName(target), target.Type
            """);
        AssertDebugLog(["Picture", -1, "Picture", -1]);
    }

    [Theory]
    [InlineData("Dim p As Object\nSet p = New Picture")]
    [InlineData("Dim p As Object\nSet p = New IPictureDisp")]
    [InlineData("Dim p As Object\nSet p = New stdole.Picture")]
    [InlineData("Dim p As Object\nSet p = New stdole.IPictureDisp")]
    [InlineData("Dim p As New Picture")]
    [InlineData("Dim p As New IPictureDisp")]
    [InlineData("Dim p As New stdole.Picture")]
    [InlineData("Dim p As New stdole.IPictureDisp")]
    [InlineData("Private Type T\np As New Picture\nEnd Type\nDim u As T")]
    [InlineData("Private Type T\np(1) As New stdole.IPictureDisp\nEnd Type\nDim u As T")]
    public async Task Neither_picture_interface_can_be_constructed(string code)
    {
        var run = () => Run(code);
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().EndWith("Invalid use of New keyword");
    }

    [Theory]
    [InlineData(Explicit)]
    [InlineData(Automatic)]
    public async Task SavePicture_writes_an_empty_file(string create)
    {
        var path = Path.Join(Path.GetTempPath(), Guid.NewGuid() + ".bmp");
        try
        {
            await Run($"{create}\nSavePicture p, \"{path}\"");
            new FileInfo(path).Length.Should().Be(0);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(Explicit)]
    [InlineData(Automatic)]
    public async Task A_project_class_keeps_the_bare_name(string create)
    {
        await RunClasses(create + "\np.ShowName", ("StdPicture", "Public Sub ShowName()\nDebug.Print \"mine\"\nEnd Sub"));
        AssertDebugLog(["mine"]);
    }

    [Theory]
    [InlineData("Dim p As Object\nSet p = New stdole.StdPicture")]
    [InlineData("Dim p As New stdole.StdPicture")]
    public async Task The_library_name_still_selects_the_picture(string create)
    {
        await RunClasses(create + "\nDebug.Print p.Type", ("StdPicture", "Public Other As Long"));
        AssertDebugLog([-1]);
    }

    [Fact]
    public async Task LoadPicture_still_gives_type_zero()
    {
        await Run("Dim p As StdPicture\nSet p = LoadPicture()\nDebug.Print p.Type");
        AssertDebugLog([0]);
    }

    [Fact]
    public async Task Clipboard_accepts_an_empty_new_picture()
    {
        // #4682, 31 December: New StdPicture puts no picture on the clipboard, without error.
        await Run($"{Explicit}\nOn Error Resume Next\nClipboard.SetData p\nDebug.Print Err.Number");
        AssertDebugLog([new Vb6Value(0L)]);
    }

    // Once anything has read it, it's what LoadPicture() gives.
    [Fact]
    public async Task SavePicture_refuses_one_that_has_been_read()
    {
        var path = Path.Join(Path.GetTempPath(), Guid.NewGuid() + ".bmp");
        await Run($"{Explicit}\nDim e As Long\ne = p.Type\nOn Error Resume Next\nSavePicture p, \"{path}\"\nDebug.Print Err.Number");
        AssertDebugLog([new Vb6Value(380L)]);
        File.Exists(path).Should().BeFalse();
    }

    [Fact]
    public async Task TypeName_leaves_it_as_it_is()
    {
        await Run($"{Explicit}\nDebug.Print TypeName(p), p.Type, p.Type");
        AssertDebugLog(["Picture", (short)-1, (short)0]);
    }

    [Theory]
    [InlineData(Explicit, "", 48, 48)]
    [InlineData(Explicit, "e = p.Type", 48, 48)]
    [InlineData("Dim p As StdPicture\nSet p = LoadPicture()", "", 48, 0)]
    public async Task A_PropertyBag_stores_it(string create, string before, int stored, int beside)
    {
        await Run($"""
            {create}
            Dim e As Long, bag As New PropertyBag, other As New PropertyBag, b() As Byte
            {before}
            bag.WriteProperty "p", p
            b = bag.Contents
            Debug.Print UBound(b) + 1, bag.ReadProperty("p").Type, bag.ReadProperty("p") Is p
            other.WriteProperty "p", p, Nothing
            b = other.Contents
            Debug.Print UBound(b) + 1
            """);
        AssertDebugLog([new Vb6Value((long)stored), (short)0, false, new Vb6Value((long)beside)]);
    }
}
