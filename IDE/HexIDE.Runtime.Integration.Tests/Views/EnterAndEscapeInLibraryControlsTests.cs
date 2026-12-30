using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using static HexIDE.Runtime.Integration.Tests.Views.UserControlKeyTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9305, real keys on VB6 SP6, native and p-code.
public class EnterAndEscapeInLibraryControlsTests
{
    private const string RichText = "RichTextLib.RichTextBox";
    private const string SSTab = "TabDlg.SSTab";
    private const string TreeView = "MSComctlLib.TreeView";
    private const string FlexGrid = "MSFlexGridLib.MSFlexGrid";
    private const string MaskEdBox = "MSMask.MaskEdBox";

    private static readonly string[] OtherControls =
    [
        "VB.TextBox", "MSComctlLib.ListView", "MSComctlLib.TabStrip", "MSComctlLib.Slider",
        "MSComCtl2.MonthView", "VB.ListBox", "MSComCtl2.UpDown",
    ];

    private const string Buttons = """
        Private Sub OK_Click()
            Debug.Print "OK"
        End Sub
        Private Sub CancelButton_Click()
            Debug.Print "Cancel"
        End Sub
        Private Sub GoButton_Click()
            Debug.Print "Go"
        End Sub
        """;

    private static string KeyHandlers(string name) => $"""
        Private Sub {name}_KeyDown(KeyCode As Integer, Shift As Integer)
            Debug.Print "{name} down " & CStr(KeyCode) & " " & CStr(Shift)
        End Sub
        Private Sub {name}_KeyPress(KeyAscii As Integer)
            Debug.Print "{name} press " & CStr(KeyAscii)
        End Sub
        Private Sub {name}_KeyUp(KeyCode As Integer, Shift As Integer)
            Debug.Print "{name} up " & CStr(KeyCode) & " " & CStr(Shift)
        End Sub
        """;

    private static Run Dialog(string type, bool preview, string settings = "", string extra = "", string code = "",
        bool defaultButton = true)
    {
        var run = new Run("", blocks: Block(type, "Target", 0, extra: settings)
            + Block("VB.CommandButton", "OK", 1, extra: defaultButton ? "Default = -1" : "")
            + Block("VB.CommandButton", "CancelButton", 2, extra: "Cancel = -1")
            + Block("VB.CommandButton", "GoButton", 3, extra: "Caption = \"&Go\"")
            + extra, formCode: string.Join("\n", Buttons, KeyHandlers("Target"), KeyHandlers("Form"), code));
        AttachedProperties.SetKeyPreview(run.Window, preview);
        return run;
    }

    private static IEnumerable<string?> Log(Run run)
    {
        run.Faults.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
        run.CompileErrors.Should().BeEmpty();
        return run.Lib.Printed.Select(value => value.Value as string);
    }

    [AvaloniaFact]
    public void Enter_starts_a_second_line_without_sending_the_form()
    {
        using var run = Dialog(RichText, false, code: """
            Private Sub Form_Load()
                Target.Text = ""
            End Sub
            """);
        run.Named("Target").Focus().Should().BeTrue();
        run.Window.KeyTextInput("one");
        run.Key(Key.Enter);
        run.Window.KeyTextInput("two");
        Log(run).Should().NotContain("OK");
        ((VBRichTextBox)run.Named("Target")).Document.Text.Should().Be("one\r\ntwo");
    }

    public static TheoryData<string, string, bool, Key> DialogKeys()
    {
        var rows = new TheoryData<string, string, bool, Key>();
        foreach (var preview in new[] { false, true })
        foreach (var key in new[] { Key.Enter, Key.Escape })
        {
            rows.Add(RichText, "", preview, key);
            rows.Add(RichText, "MultiLine = -1", preview, key);
            rows.Add(RichText, "ReadOnly = -1", preview, key);
            rows.Add(RichText, "Locked = True", preview, key);
            rows.Add(RichText, "MultiLine = 0", preview, key);
            rows.Add(SSTab, "", preview, key);
            rows.Add(TreeView, "", preview, key);
            rows.Add("VB.TextBox", "MultiLine = -1", preview, key);
            rows.Add(FlexGrid, "", preview, key);
            rows.Add(MaskEdBox, "", preview, key);
            foreach (var type in OtherControls)
                rows.Add(type, "", preview, key);
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(DialogKeys))]
    public async Task Dialog_keys_follow_the_measured_control_route(string type, string settings, bool preview, Key key)
    {
        using var run = Dialog(type, preview, settings == "Locked = True" ? "" : settings);
        var target = run.Named("Target");
        if (target is VBRichTextBox)
        {
            await run.Code("Target.Text = \"one\"\nTarget.SelStart = 3");
            if (settings == "Locked = True")
                await run.Code("Target.Locked = True");
        }
        target.Focus().Should().BeTrue();
        if (target is VBTreeView tree)
        {
            var node = tree.Nodes.Add(text: "root");
            tree.Nodes.Add(node, 4, text: "child");
            tree.Nodes.SelectedItem = node;
        }

        run.Key(key);

        var expected = new List<string>();
        var ownEnter = key == Key.Enter && (type == SSTab || type == RichText && settings != "MultiLine = 0");
        var reportsKey = type is SSTab or RichText;
        var formReportsKey = ownEnter && type == SSTab && preview;
        var code = key == Key.Enter ? 13 : 27;
        if (formReportsKey) expected.Add("Form down 13 0");
        if (reportsKey) expected.Add($"Target down {code} 0");
        if (formReportsKey) expected.Add("Form press 13");
        expected.Add(ownEnter ? "Target press 13" : key == Key.Enter ? "OK" : "Cancel");
        if (formReportsKey) expected.Add("Form up 13 0");
        if (reportsKey) expected.Add($"Target up {code} 0");
        Log(run).Should().Equal(expected);

        if (target is VBRichTextBox box)
            box.Document.Text.Should().Be(ownEnter && settings is "" or "MultiLine = -1" ? "one\r\n" : "one");
        if (target is VBTreeView view)
        {
            view.Nodes.SelectedItem!.Expanded.Should().Be(key == Key.Enter);
            if (key == Key.Enter)
            {
                run.Key(key);
                view.Nodes.SelectedItem.Expanded.Should().BeFalse();
                Log(run).Should().Equal("OK", "OK");
            }
        }
    }

    [AvaloniaTheory]
    [InlineData(RichText, KeyModifiers.Shift)]
    [InlineData(RichText, KeyModifiers.Control)]
    [InlineData("VB.TextBox", KeyModifiers.Shift)]
    [InlineData("VB.TextBox", KeyModifiers.Control)]
    public async Task Modified_Enter_stays_with_the_text_control(string type, KeyModifiers modifiers)
    {
        using var run = Dialog(type, false, "MultiLine = -1");
        await run.Code("Target.Text = \"one\"\nTarget.SelStart = 3");
        run.Named("Target").Focus().Should().BeTrue();

        run.Key(Key.Enter, modifiers);

        var shift = modifiers == KeyModifiers.Shift ? 1 : 2;
        Log(run).Should().Equal($"Target down 13 {shift}", $"Target press {(shift == 1 ? 13 : 10)}", $"Target up 13 {shift}");
        await run.Code("Debug.Print Target.Text");
        Log(run).Last().Should().Be("one\r\n");
    }

    [AvaloniaFact]
    public void Enter_without_a_Default_still_reaches_the_RichTextBox()
    {
        using var run = Dialog(RichText, true, defaultButton: false);
        run.Named("Target").Focus().Should().BeTrue();

        run.Key(Key.Enter);

        Log(run).Should().Equal("Target down 13 0", "Target press 13", "Target up 13 0");
    }

    public static TheoryData<string, bool, bool> AccessKeySources()
    {
        var rows = new TheoryData<string, bool, bool>();
        foreach (var preview in new[] { false, true })
        {
            foreach (var type in new[] { RichText, SSTab, FlexGrid, MaskEdBox })
                rows.Add(type, preview, true);
            foreach (var type in OtherControls.Append(TreeView))
                rows.Add(type, preview, false);
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(AccessKeySources))]
    public void Buttons_letter_delivers_only_the_measured_key_events(string type, bool preview, bool reportsKey)
    {
        using var run = Dialog(type, preview);
        run.Named("Target").Focus().Should().BeTrue();
        var button = run.Named("GoButton");
        var focusAtPrint = new List<bool>();
        run.Lib.BeforePrint = () => focusAtPrint.Add(button.IsFocused);

        run.Key(Key.G, KeyModifiers.Alt);

        var expected = new List<string>();
        if (reportsKey) expected.Add("Target down 71 4");
        expected.Add("Go");
        if (reportsKey && preview) expected.Add("Form up 71 4");
        Log(run).Should().Equal(expected);
        focusAtPrint[expected.IndexOf("Go")].Should().BeTrue();
    }

    [AvaloniaFact]
    public void Labels_letter_keeps_forwarding_focus()
    {
        using var run = Dialog(RichText, false, extra: Block("VB.Label", "Label1", 4, extra: "Caption = \"&Next\"")
            + Block("VB.TextBox", "Text1", 5));
        run.Named("Target").Focus().Should().BeTrue();

        run.Key(Key.N, KeyModifiers.Alt);

        run.Named("Text1").IsFocused.Should().BeTrue();
        Log(run).Should().BeEmpty();
    }

    // Escape discards an edit in each control's oracle page, under "Label editing".
    [AvaloniaTheory]
    [InlineData(TreeView, "Target.Nodes.Add , , , \"Old\"")]
    [InlineData("MSComctlLib.ListView", "Target.ListItems.Add , , \"Old\"")]
    public async Task Escape_leaves_the_label_editor_before_Cancel_can_take_it(string type, string addItem)
    {
        using var run = Dialog(type, false);
        await run.Code(addItem);
        var control = run.Named("Target");
        if (control is VBListView list)
            list.SelectedItem = list.Items.Entries.Single();
        control.Focus().Should().BeTrue();
        await run.Code("Target.StartLabelEdit");
        control.GetVisualDescendants().OfType<TextBox>().Single().IsFocused.Should().BeTrue();

        run.Key(Key.Escape);

        control.GetVisualDescendants().OfType<TextBox>().Count().Should().Be(0);
        Log(run).Should().NotContain("Cancel");
    }
}
