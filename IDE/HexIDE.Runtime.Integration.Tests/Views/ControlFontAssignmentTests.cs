using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code, https://github.com/hexide-io/HexIDE/issues/9381.
public class ControlFontAssignmentTests
{
    private static readonly string[] Intrinsic =
    [
        "VB.Label", "VB.TextBox", "VB.CommandButton", "VB.CheckBox", "VB.OptionButton",
        "VB.ComboBox", "VB.ListBox", "VB.Frame", "VB.PictureBox",
        "VB.DriveListBox", "VB.DirListBox", "VB.FileListBox",
    ];

    private static readonly string[] Common =
        ["MSComctlLib.StatusBar", "TabDlg.SSTab", "MSComctlLib.TabStrip", "MSComctlLib.TreeView", "MSComctlLib.ListView"];

    private static readonly string[] ResetToForm =
        ["MSFlexGridLib.MSFlexGrid", "MSMask.MaskEdBox", "MSComCtl2.DTPicker", "MSComCtl2.MonthView"];

    private static bool TakesFontByLet(string kind) => kind is "MSComCtl2.DTPicker" or "MSComCtl2.MonthView";

    public static TheoryData<string, string, string> SharedFonts()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var kind in Intrinsic.Concat(Common).Concat(ResetToForm))
            foreach (var source in new[] { "New StdFont", "Form1.Font", "Form1.Text1.Font" })
            {
                rows.Add(kind, source, "Set ");
                if (TakesFontByLet(kind))
                    rows.Add(kind, source, "");
            }
        return rows;
    }

    public static TheoryData<string, string> NameOnly()
    {
        var rows = new TheoryData<string, string>();
        foreach (var kind in Intrinsic.Concat(Common).Concat(ResetToForm).Where(kind => !TakesFontByLet(kind)))
        {
            rows.Add(kind, "f");
            // The TreeView's direct scalar put still refuses (#9031).
            if (kind != "MSComctlLib.TreeView")
                rows.Add(kind, "\"Arial\"");
        }
        return rows;
    }

    public static TheoryData<string, bool> NothingAssignments()
    {
        var rows = new TheoryData<string, bool>();
        foreach (var kind in Intrinsic)
            rows.Add(kind, false);
        foreach (var kind in ResetToForm)
            rows.Add(kind, true);
        return rows;
    }

    private static string Form(string kind) => $$"""
        VERSION 5.00
        Begin VB.Form Form1
           ClientWidth = 4800
           ClientHeight = 3900
           BeginProperty Font
              Name = "Tahoma"
              Size = 12
              Charset = 0
              Weight = 700
              Italic = 0
              Underline = 0
              Strikethrough = 0
           EndProperty
           Begin {{kind}} Control1
              Height = 2370
              Width = 2700
              TabIndex = 0
           End
           Begin VB.TextBox Text1
              Height = 375
              Top = 3000
              Width = 2000
              TabIndex = 1
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private static async Task<object?[]> Run(string kind, string code)
    {
        var values = await ContainerRuntimeHarness.RunSubMain(Form(kind), $$"""
            Sub Main()
                {{code.ReplaceLineEndings("\r\n")}}
                Unload Form1
            End Sub
            """.ReplaceLineEndings("\r\n") + "\r\n");
        return values.Select(v => v.Value).ToArray();
    }

    [AvaloniaTheory]
    [MemberData(nameof(SharedFonts))]
    public async Task Whole_font_puts_share_in_both_directions(string kind, string source, string set)
    {
        (await Run(kind, $$"""
            Dim f As StdFont
            Set f = {{source}}
            {{set}}Form1.Control1.Font = f
            Debug.Print Form1.Control1.Font Is f
            f.Italic = True
            Debug.Print Form1.Control1.Font.Italic
            Form1.Control1.Font.Italic = False
            Debug.Print f.Italic
            """)).Should().Equal(true, true, false);
    }

    [AvaloniaTheory]
    [MemberData(nameof(NothingAssignments))]
    public async Task Nothing_applies_the_control_reset_rule_without_affecting_the_other_owner(string kind, bool resets)
    {
        (await Run(kind, $$"""
            Dim f As New StdFont, expected As StdFont
            f.Name = "Arial"
            f.Size = 18
            Set Form1.Text1.Font = f
            Set Form1.Control1.Font = f
            On Error Resume Next
            Set Form1.Control1.Font = Nothing
            Debug.Print Err.Number
            Debug.Print Form1.Control1.Font Is f
            Debug.Print Form1.Text1.Font Is f
            Set expected = {{(resets ? "Form1.Font" : "f")}}
            Debug.Print Form1.Control1.Font.Name = expected.Name
            Debug.Print Form1.Control1.Font.Size = expected.Size
            Debug.Print Form1.Control1.Font.Bold = expected.Bold
            f.Italic = True
            Debug.Print Form1.Text1.Font.Italic
            Debug.Print Form1.Control1.Font.Italic
            """)).Should().Equal(resets ? 0L : 380L, !resets, true, true, true, true, true, !resets);
    }

    [AvaloniaTheory]
    [MemberData(nameof(NameOnly))]
    public async Task Scalar_put_changes_only_the_name(string kind, string source)
    {
        (await Run(kind, $$"""
            Dim f As New StdFont, original As New StdFont
            f.Name = "Arial"
            f.Size = 18
            original.Name = "Tahoma"
            original.Size = 12
            original.Bold = True
            Set Form1.Control1.Font = original
            Form1.Control1.Font = {{source}}
            Debug.Print Form1.Control1.Font Is original
            Debug.Print Form1.Control1.Font.Name, Form1.Control1.Font.Size, Form1.Control1.Font.Bold
            """)).Should().Equal(true, "Arial", 12m, true);
    }

    [AvaloniaTheory]
    [InlineData("MSComCtl2.DTPicker", "\"Arial\"")]
    [InlineData("MSComCtl2.DTPicker", "family")]
    [InlineData("MSComCtl2.MonthView", "\"Arial\"")]
    [InlineData("MSComCtl2.MonthView", "family")]
    public async Task A_String_cannot_be_let_to_a_calendar_font(string kind, string source)
    {
        var (_, _, ctx, env) = ContainerRuntimeHarness.Spawn(Form(kind));
        var run = () => ContainerRuntimeHarness.Run(ctx, env, $$"""
            Dim family As String
            family = "Arial"
            Control1.Font = {{source}}
            """.ReplaceLineEndings("\r\n") + "\r\n");
        await run.Should().ThrowAsync<VBCompileErrorException>().WithMessage("*Type mismatch");
    }

    [AvaloniaTheory]
    [InlineData("MSMask.MaskEdBox")]
    [InlineData("MSComCtl2.DTPicker")]
    public async Task A_shared_font_reaches_the_controls_text_metrics(string kind)
    {
        var (_, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(Form(kind));
        var control = ContainerRuntimeHarness.Child(canvas, "Control1");
        await ContainerRuntimeHarness.Run(ctx, env, """
            Set Control1.Font = Text1.Font
            Text1.Font.Size = 18
            Text1.Font.Bold = True
            """.ReplaceLineEndings("\r\n") + "\r\n");
        var font = AttachedProperties.GetFont(control);
        font.Should().Be(AttachedProperties.GetFont(ContainerRuntimeHarness.Child(canvas, "Text1")));
        if (control is VBMaskEdBox mask)
        {
            mask.FontSize.Should().Be(font!.Value.ToFontSize());
            mask.FontWeight.Should().Be(font.Value.ToFontWeight());
        }
    }
}
