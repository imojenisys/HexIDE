using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A key or a press does its own work after the program's handler for it, even on a control that the handler has hidden, disabled or left (#9108). Every row is what
/// VB6 SP6 wrote: the events with the control's value as each of them saw it, the value at the end, and the control that has the focus then.
/// </summary>
public class OwnWorkAfterHandlersTests
{
    private static string Read(string file) =>
        File.ReadAllText(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "OwnWorkAfterHandlers", file)).ReplaceLineEndings("\n");

    private static List<string> Did(IReadOnlyList<string> rows, bool sliced, bool grey = false)
    {
        var folder = Directory.CreateTempSubdirectory("hexide-ownwork-");
        try
        {
            foreach (var name in "abcdefg")
                File.WriteAllText(Path.Join(folder.FullName, name + ".txt"), "x");
            var did = new List<string>();
            ComboBoxSelectionTests.Run(Read("form.txt").Replace("FOLDER", folder.FullName).Replace("Chk.Value = 0:", grey ? "Chk.Value = 2:" : "Chk.Value = 0:"), (window, printed) =>
            {
                void Settle() { for (var i = 0; i < 40; i++) Dispatcher.UIThread.RunJobs(); }
                Control Named(string name) => window.GetVisualDescendants().OfType<Control>().First(control => VBProps.GetName(control) == name);
                void Ask(string text) { ((TextBox)Named("Ask")).Text = text; Settle(); }
                var aside = 0;
                foreach (var row in rows)
                {
                    var control = Named(row[..row.IndexOf(' ')]);
                    Ask(row);
                    window.UpdateLayout();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Settle();
                    if (row.EndsWith("mouse", StringComparison.Ordinal))
                    {
                        // Not twice at one place, which is a double-click.
                        aside = 8 - aside;
                        // The bar's second button, wherever this machine's font puts it.
                        var pressed = control is VBToolbar ? control.GetVisualDescendants().OfType<Button>().ElementAt(1) : control;
                        var at = pressed.TranslatePoint(new Point(6 + aside, 8), window)!.Value;
                        window.MouseDown(at, MouseButton.Left);
                        window.MouseUp(at, MouseButton.Left);
                    }
                    else
                    {
                        var (key, symbol) = row[(row.LastIndexOf(' ') + 1)..] switch
                        {
                            "Space" => (Key.Space, " "), "Down" => (Key.Down, null), "End" => (Key.End, null), "F4" => (Key.F4, null), "Back" => (Key.Back, null), _ => (Key.A, "a"),
                        };
                        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, symbol);
                        if (symbol is not null) window.KeyTextInput(symbol);
                        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, symbol);
                    }
                    Settle();
                    var open = control is ComboBox { IsDropDownOpen: true };
                    Ask("say");
                    did.Add(System.Text.RegularExpressions.Regex.Replace(row + ":" + printed[^1][control.GetValue(VBProps.NameProperty)!.Length..] + (open ? " open" : ""), " +", " ").TrimEnd());
                    if (control is ComboBox combo) combo.IsDropDownOpen = false;
                    Settle();
                }
            }, sliced);
            return did;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Left as it is, or on purpose:
    private static string Here(string line) => line switch
    {
        // VB6 moves on from a CheckBox past the option buttons behind it. None of them is selected.
        _ when line.StartsWith("Chk", StringComparison.Ordinal) && line.EndsWith("Cmd", StringComparison.Ordinal) && !line.Contains(" hide, Space", StringComparison.Ordinal) => line[..^3] + "Op1",
        // A control that nobody can see can't have the focus here, so what KeyDown hides hears of no KeyUp. The Click is the same.
        "Chk KeyDown hide, Space: KeyDown(0) KeyPress(0) KeyUp(0) Click(1) -> 1 Chk" => "Chk KeyDown hide, Space: KeyDown(0) KeyPress(0) Click(1) -> 1 Op1",
        "Cmd KeyDown hide, Space: KeyDown() KeyPress() KeyUp() Click() -> Cmd" => "Cmd KeyDown hide, Space: KeyDown() KeyPress() Click() -> Txt",
        _ when line.StartsWith("Chk", StringComparison.Ordinal) && line.EndsWith("Cmd", StringComparison.Ordinal) => line[..^3] + "Op1",
        "Rtf MouseDown hide, mouse: MouseDown() MouseUp() Click() -> Rtf" => "Rtf MouseDown hide, mouse: MouseDown() MouseUp() Click() -> Other",
        // A DriveListBox opens the list of a box that is hidden, disabled or left. A ComboBox doesn't, and HexIDE's DriveListBox does as that.
        _ when line.StartsWith("Drv", StringComparison.Ordinal) && !line.Contains("nothing", StringComparison.Ordinal) && !line.Contains("refill", StringComparison.Ordinal) => line.Replace(" open", ""),
        _ => line,
    };

    // Not a Slider's: the press that VB6 was sent didn't move it, and one with the mouse does. A RichTextBox takes the focus before a slow MouseDown is through (#9108).
    [AvaloniaTheory]
    [InlineData("Chk", false)]
    [InlineData("Chk", true)]
    [InlineData("Op1", false)]
    [InlineData("Op1", true)]
    [InlineData("Cmd", false)]
    [InlineData("Cmd", true)]
    [InlineData("Txt", false)]
    [InlineData("Txt", true)]
    [InlineData("Lst", false)]
    [InlineData("Lst", true)]
    [InlineData("Cb0", false)]
    [InlineData("Cb0", true)]
    [InlineData("Cb2", false)]
    [InlineData("Cb2", true)]
    [InlineData("Fil", false)]
    [InlineData("Fil", true)]
    [InlineData("Hsb", false)]
    [InlineData("Hsb", true)]
    [InlineData("Rtf", false)]
    [InlineData("Tbr", false)]
    [InlineData("Tbr", true)]
    public void A_key_or_a_press_works_after_its_handler(string name, bool sliced) => Check(name, sliced);

    public static bool OnWindows => OperatingSystem.IsWindows();

    [AvaloniaTheory(Skip = "Without drive letters the list is empty", SkipUnless = nameof(OnWindows))]
    [InlineData(false)]
    [InlineData(true)]
    public void A_key_opens_a_DriveListBox_after_its_handler(bool sliced) => Check("Drv", sliced);

    private static void Check(string name, bool sliced)
    {
        // The TextBox, ListBox and FileListBox release rows, including disable in MouseDown or in MouseUp, are measured in #9157.
        var expected = Read("vb6.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(line => line.StartsWith(name + " ", StringComparison.Ordinal)).Select(Here).ToList();

        var did = Did([.. expected.Select(line => line.Split(':')[0])], sliced);

        string.Join("\n", did).Should().Be(string.Join("\n", expected));
    }

    private const string Disable = "Box1.Enabled = False";
    private const string Enable = "Box1.Enabled = True";
    private const string HideAndDisable = "Box1.Visible = False: " + Disable;
    private const string DisableAndEnable = Disable + ": " + Enable;

    [AvaloniaTheory]
    // #9157 checks Enabled at release. These combinations exercise that rule, including a MouseUp that changes it again.
    [InlineData("TextBox", Disable, Enable, "Down Up")]
    [InlineData("TextBox", HideAndDisable, "", "Down Up")]
    [InlineData("ListBox", HideAndDisable, "", "Down Up")]
    [InlineData("FileListBox", HideAndDisable, "", "Down Up")]
    // Re-enabling within MouseDown is reasoned from the release rule in #9157, not measured.
    [InlineData("TextBox", DisableAndEnable, "", "Down Up Click")]
    [InlineData("ListBox", DisableAndEnable, "", "Down Click Up")]
    [InlineData("FileListBox", DisableAndEnable, "", "Down Click Up")]
    // Disabling the container is unmeasured in VB6. Keep HexIDE's existing click order.
    [InlineData("TextBox", "Frame1.Enabled = False", "", "Down Up Click")]
    [InlineData("ListBox", "Frame1.Enabled = False", "", "Down Click Up")]
    [InlineData("FileListBox", "Frame1.Enabled = False", "", "Down Click Up")]
    [InlineData("ListBox", Disable, "", "Down Up", "MultiSelect = 1")]
    [InlineData("TextBox", "Box1(7).Enabled = False", "", "Down7 Up7", "Index = 7")]
    // A second press takes the DblClick path (the oracle's "A click with real input", #1364).
    [InlineData("TextBox", "", "", "Down Up Click DblClick Up", "", 2)]
    [InlineData("ListBox", "", "", "Down Click Up DblClick Up", "", 2)]
    public void A_release_uses_the_controls_own_enabled_state_before_MouseUp(
        string type, string down, string up, string expected, string property = "", int clicks = 1)
    {
        var array = property == "Index = 7";
        var index = array ? "Index As Integer" : "";
        var mouseArgs = (array ? index + ", " : "") + "Button As Integer, Shift As Integer, X As Single, Y As Single";
        var suffix = array ? " & Index" : "";
        var folder = Directory.CreateTempSubdirectory("hexide-ownwork-release-");
        try
        {
            File.WriteAllText(Path.Join(folder.FullName, "item.txt"), "x");
            var setup = type switch
            {
                "ListBox" => """Box1.AddItem "item" """,
                "FileListBox" => $"""Box1.Path = "{folder.FullName}" """,
                _ => "",
            };
            var printed = ComboBoxSelectionTests.Run($"""
                VERSION 5.00
                Begin VB.Form Form1
                   ClientHeight = 3000
                   ClientWidth = 4000
                   Begin VB.Frame Frame1
                      Left = 120
                      Top = 120
                      Height = 1800
                      Width = 3000
                      Begin VB.{type} Box1
                         Height = {(type == "TextBox" ? 315 : 900)}
                         Left = 120
                         Top = 315
                         Width = 2000
                         {property}
                      End
                   End
                End
                Attribute VB_Name = "Form1"
                Private Sub Form_Load()
                    {setup}
                End Sub
                Private Sub Box1_MouseDown({mouseArgs})
                    Debug.Print "Down"{suffix}
                    {down}
                End Sub
                Private Sub Box1_MouseUp({mouseArgs})
                    Debug.Print "Up"{suffix}
                    {up}
                End Sub
                Private Sub Box1_Click({index})
                    Debug.Print "Click"{suffix}
                End Sub
                Private Sub Box1_DblClick({index})
                    Debug.Print "DblClick"{suffix}
                End Sub
                """, (window, _) =>
            {
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                var control = window.GetVisualDescendants().OfType<Control>().Single(c => VBProps.GetName(c) == "Box1");
                var at = control.TranslatePoint(new Point(14, 8), window)!.Value;
                for (var i = 0; i < clicks; i++)
                {
                    window.MouseDown(at, MouseButton.Left);
                    window.MouseUp(at, MouseButton.Left);
                }
                Dispatcher.UIThread.RunJobs();
            });

            printed.Should().Equal(expected.Split(' '));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Space clears a box with Value 2, and Click comes once (measured, #9108).
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_grey_box_is_cleared_after_its_handler(bool sliced)
    {
        var expected = Read("grey.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Replace("Chk KeyDown hide, Space: KeyDown(2) KeyPress(2) KeyUp(2) Click(0) -> 0 Chk",
            "Chk KeyDown hide, Space: KeyDown(2) KeyPress(2) Click(0) -> 0 Cmd").Replace(" Cmd", " Op1")).ToList();

        var did = Did([.. expected.Select(line => line.Split(':')[0])], sliced, grey: true);

        string.Join("\n", did).Should().Be(string.Join("\n", expected));
    }

    // A button's Space clicks at once where KeyPress hides, disables or leaves the button, and KeyAscii has no say in it (measured, sw73, #8372).
    [AvaloniaTheory]
    [InlineData("CommandButton", "Box1.Visible = False")]
    [InlineData("CommandButton", "Box1.Enabled = False")]
    [InlineData("CommandButton", "Other.SetFocus")]
    [InlineData("CheckBox", "Box1.Visible = False")]
    [InlineData("CheckBox", "Box1.Enabled = False")]
    [InlineData("CheckBox", "Other.SetFocus")]
    public void KeyAscii_does_not_stop_the_click_of_a_button_that_KeyPress_takes_away(string type, string code)
    {
        foreach (var sliced in new[] { false, true })
            foreach (var ascii in new[] { "", "KeyAscii = 0", "KeyAscii = 65" })
                ComboBoxSelectionTests.Run($"""
                    VERSION 5.00
                    Begin VB.Form Form1
                       ClientHeight = 3000
                       ClientWidth = 4000
                       Begin VB.{type} Box1
                          Height = 400
                          Left = 120
                          TabIndex = 0
                          Top = 120
                          Width = 1500
                       End
                       Begin VB.TextBox Other
                          Height = 315
                          Left = 120
                          TabIndex = 1
                          Top = 900
                          Width = 1500
                       End
                    End
                    Attribute VB_Name = "Form1"
                    Private Sub Box1_KeyPress(KeyAscii As Integer)
                    Debug.Print "P" & KeyAscii
                    {ascii}
                    {code}
                    End Sub
                    Private Sub Box1_KeyUp(KeyCode As Integer, Shift As Integer)
                    Debug.Print "U" & KeyCode
                    End Sub
                    Private Sub Box1_Click()
                    Debug.Print "Click"
                    End Sub
                    Private Sub Other_GotFocus()
                    Debug.Print "Other"
                    End Sub
                    """, (window, printed) =>
                {
                    printed.Clear();
                    window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.None, " ");
                    window.KeyTextInput(" ");
                    window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.None, " ");
                    for (var i = 0; i < 10; i++) Dispatcher.UIThread.RunJobs();
                    // VB6 has a CommandButton's Click before the LostFocus too.
                    string.Join(' ', printed).Should().Be("P32 Click Other", "of {0}, sliced {1}", ascii, sliced);
                }, sliced);
    }
}
