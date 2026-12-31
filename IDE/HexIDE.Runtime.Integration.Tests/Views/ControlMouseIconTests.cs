using System.IO;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Serialization;
using static HexIDE.Runtime.Integration.Tests.Views.PictureThroughAFormTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code, #9379 (including the MSFlexGrid and add-on exceptions).
public class ControlMouseIconTests
{
    private static readonly string[] Intrinsic =
        ["PictureBox", "Image", "Label", "CommandButton", "TextBox", "Frame", "CheckBox", "OptionButton",
            "ListBox", "ComboBox", "HScrollBar", "VScrollBar", "DriveListBox", "DirListBox", "FileListBox"];
    private static readonly string[] AddOns =
        ["SSTab", "MSFlexGrid", "RichTextBox", "MaskEdBox", "DTPicker", "MonthView", "FlatScrollBar", "Slider",
            "ProgressBar", "TreeView", "ListView", "Toolbar", "StatusBar", "TabStrip"];

    public static TheoryData<string, string, string> Pictures
    {
        get
        {
            var rows = new TheoryData<string, string, string>();
            foreach (var name in Intrinsic.Concat(AddOns).Concat(["Form", "Screen"]))
                foreach (var verb in new[] { "Set ", "" })
                    foreach (var file in new[] { "x.ico", "c4a.cur" })
                        rows.Add(name, verb, file);
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Pictures))]
    public async Task An_icon_or_cursor_keeps_its_identity_and_a_bitmap_leaves_it_there(string name, string verb, string file)
    {
        var target = Target(name);
        var printed = await Run(name, $"""
            {target}.MousePointer = 99
            Debug.Print ">" & Err.Number & "|" & {target}.MousePointer
            Err.Clear
            Dim p As StdPicture
            Set p = {PictureFile(file)}
            {(name == "MSFlexGrid" && verb == "" ? $"Set {target}.MouseIcon = {PictureFile("tc4a.ico")}" : "")}
            {verb}{target}.MouseIcon = p
            Debug.Print ">" & Err.Number & "|" & ({target}.MouseIcon Is p)
            Err.Clear
            Debug.Print ">" & {target}.MouseIcon.Type
            {verb}{target}.MouseIcon = {PictureFile("x24.bmp")}
            Debug.Print ">" & Err.Number & "|" & ({target}.MouseIcon Is p) & "|" & {target}.MousePointer
            """);

        if (name == "MSFlexGrid" && verb == "")
            printed.Should().Equal(">0|99", ">438|False", ">3", ">438|False|99");
        else
            printed.Should().Equal(">0|99", ">0|True", ">3", ">380|True|99");
    }

    public static TheoryData<string, string, string> EmptyPictures
    {
        get
        {
            var rows = new TheoryData<string, string, string>();
            foreach (var name in Intrinsic.Concat(AddOns).Concat(["Form", "Screen"]))
                foreach (var verb in new[] { "Set ", "" })
                    foreach (var empty in new[] { "p", "LoadPicture()", "Nothing", "New StdPicture", "blank.Picture" })
                        rows.Add(name, verb, empty);
            return rows;
        }
    }

    // #9134 records the untouched New StdPicture exception on these four receivers.
    [AvaloniaTheory]
    [MemberData(nameof(EmptyPictures))]
    public async Task An_empty_picture_clears_the_icon(string name, string verb, string empty)
    {
        var target = Target(name);
        var reference = empty == "p" && AddOns.Contains(name) ? $" & \"|\" & ({target}.MouseIcon Is p)" : "";
        var printed = await Run(name, $"""
            Dim p As StdPicture
            Set p = LoadPicture()
            {(empty == "blank.Picture" ? "Dim blank As Object\nSet blank = Form1.Controls.Add(\"VB.PictureBox\", \"Blank\")" : "")}
            Set {target}.MouseIcon = {PictureFile("x.ico")}
            {verb}{target}.MouseIcon = {empty}
            Debug.Print ">" & Err.Number & "|" & {target}.MouseIcon.Type & "|" & ({target}.MouseIcon Is Nothing){reference}
            """);

        var expected = (name, verb, empty) switch
        {
            ("MSFlexGrid", "", _) => ">438|3|False",
            ("MSFlexGrid", _, "Nothing") => ">0|-1|False",
            ("Form" or "Screen" or "PictureBox" or "CommandButton", _, "New StdPicture") => ">380|3|False",
            _ => ">0|0|False",
        };
        printed.Should().Equal(expected + (reference.Length == 0 ? "" : "|False"));
    }

    public static TheoryData<string> SavedPictures => new(Intrinsic.Concat(AddOns));

    // #9379, point 5: a file whose picture bytes are retained supplies one object until the program sets it.
    [AvaloniaTheory]
    [MemberData(nameof(SavedPictures))]
    public async Task A_saved_icon_can_be_read_before_any_assignment(string name)
    {
        var file = File.ReadAllBytes(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "SavePicture", "x.ico"));
        // #6571 measured a StdPicture CLSID in the RichTextBox's record. DTPicker's existing fixture has a bare stream.
        var hasClsid = name != "DTPicker" && AddOns.Contains(name);
        byte[] clsid = hasClsid ? PanelPicture.PersistenceClsid.ToArray() : [];
        byte[] record = [.. BitConverter.GetBytes(file.Length + 8 + clsid.Length), .. clsid, .. BitConverter.GetBytes(PanelPicture.PersistenceTag),
            .. BitConverter.GetBytes(file.Length), .. file];
        var source = MembersOfEveryControlTests.FormWith(name, ["      MouseIcon = \"Form1.frx\":0000"]);
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(source, FrxDeserializer.Read(record, source));
        var printed = await ContainerRuntimeHarness.Run(context, environment, $"""
            Debug.Print x{name}.MouseIcon.Type, x{name}.MouseIcon Is x{name}.MouseIcon
            Set x{name}.MouseIcon = LoadPicture()
            Debug.Print x{name}.MouseIcon.Type
            """);

        printed.Select(value => value.Value).Should().Equal((short)3, true, (short)0);
    }

    public static TheoryData<string, string, string, bool> MissingMembers
    {
        get
        {
            var rows = new TheoryData<string, string, string, bool>();
            foreach (var name in new[] { "UpDown", "Animation" })
                foreach (var member in new[] { "MouseIcon", "MousePointer" })
                    foreach (var access in member == "MouseIcon" ? new[] { "Read", "Let", "Set" } : new[] { "Read", "Let" })
                        foreach (var late in new[] { false, true })
                            rows.Add(name, member, access, late);
            return rows;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(MissingMembers))]
    public async Task The_control_has_neither_mouse_property(string name, string member, string access, bool late)
    {
        var target = late ? $"o.{member}" : $"{Target(name)}.{member}";
        var statement = (access, member) switch
        {
            ("Set", _) => $"Set {target} = Nothing",
            ("Let", "MouseIcon") => $"{target} = LoadPicture()",
            ("Let", _) => $"{target} = 99",
            _ => $"Dim v\nv = {target}",
        };
        var setup = late ? $"Dim o As Object\nSet o = {Target(name)}\n" : "";
        var run = () => Run(name, $"{setup}{statement}\nDebug.Print \">\" & Err.Number");

        if (late)
            (await run()).Should().Equal(">438");
        else
            await run.Should().ThrowAsync<VBCompileErrorException>().WithMessage("*Method or data member not found*");
    }

    // #9011, ControlDragIcon.CopyToElement: a new element gets the live picture reference.
    [AvaloniaTheory]
    [InlineData("MaskEdBox")]
    [InlineData("TreeView")]
    [InlineData("TextBox")]
    [InlineData("MSFlexGrid")]
    public async Task A_new_array_element_gets_the_first_elements_icon(string name)
    {
        var target = Target(name);
        var printed = await MembersOfEveryControlTests.Run(name, $"""
            Dim p As StdPicture
            Set p = {PictureFile("x.ico")}
            Set {target}(0).MouseIcon = p
            Load {target}(1)
            Debug.Print ">" & ({target}(1).MouseIcon Is p)
            Set {target}(1).MouseIcon = LoadPicture()
            Debug.Print ">" & {target}(0).MouseIcon.Type & "|" & {target}(1).MouseIcon.Type
            """, "      Index = 0");

        printed.Should().Equal(">True", ">3|0");
    }

    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("TreeView")]
    [InlineData("TabStrip")]
    public async Task An_Object_receiver_takes_the_icon_without_Set(string name)
    {
        var printed = await Run(name, $"""
            Dim o As Object, p As StdPicture
            Set o = {Target(name)}
            Set p = {PictureFile("x.ico")}
            o.MouseIcon = p
            Debug.Print ">" & Err.Number & "|" & (o.MouseIcon Is p)
            o.MouseIcon = LoadPicture()
            Debug.Print ">" & Err.Number & "|" & o.MouseIcon.Type
            """);

        printed.Should().Equal(">0|True", ">0|0");
    }

    private static string Target(string name) => name switch
    {
        "Form" => "Form1",
        "Screen" => "Screen",
        _ => "Form1.x" + name,
    };

    private static async Task<IReadOnlyList<string>> Run(string name, string statements)
    {
        if (name is "Form" or "Screen")
        {
            var run = PictureThroughAFormTests.Run("On Error Resume Next\n" + statements);
            run.Errors.Should().BeEmpty();
            return Printed(run).ToArray();
        }
        return await MembersOfEveryControlTests.Run(name, statements);
    }
}
