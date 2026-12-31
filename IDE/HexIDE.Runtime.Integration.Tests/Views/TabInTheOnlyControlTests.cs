using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// Tab where no other control can take the focus raises KeyDown and KeyPress in the control that has it, and no KeyUp (#9146). Every line is VB6's own, from real
/// keys (sw62). The oracle page is key-events-keydown-keypress-and-keyup.md.
/// </summary>
public class TabInTheOnlyControlTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    private const string Heard = "D9,0 P9 D16,1 D9,1 P9 U16";

    [AvaloniaTheory]
    [InlineData("TextBox", "")]
    [InlineData("TextBox", "MultiLine = -1")]
    [InlineData("ListBox", "")]
    [InlineData("ComboBox", "")]
    [InlineData("ComboBox", "Style = 1")]
    [InlineData("ComboBox", "Style = 2")]
    [InlineData("CheckBox", "")]
    [InlineData("CommandButton", "")]
    [InlineData("OptionButton", "")]
    public void It_is_the_controls_own_where_there_is_no_other(string type, string properties)
    {
        foreach (var sliced in new[] { false, true })
            Tabs(type, properties, sliced: sliced).Should().Be(Heard + " x");
    }

    [AvaloniaTheory]
    [InlineData("Enabled = 0")]
    [InlineData("Visible = 0")]
    [InlineData("TabStop = 0")]
    public void One_that_cannot_take_the_focus_does_not_count(string other) => Tabs("TextBox", "", other).Should().Be(Heard + " x");

    [AvaloniaTheory]
    [InlineData("TextBox", "Begin VB.Menu mnuFile\r\nCaption = \"&File\"\r\nBegin VB.Menu mnuOpen\r\nCaption = \"&Open\"\r\nEnd\r\nEnd")]
    [InlineData("ListBox", "Begin VB.Menu mnuFile\r\nCaption = \"&File\"\r\nEnd")]
    [InlineData("TextBox", "Begin VB.Label Label1\r\nCaption = \"&Name\"\r\nHeight = 300\r\nLeft = 120\r\nTop = 2500\r\nWidth = 900\r\nEnd")]
    public void A_menu_or_a_Label_is_no_place_to_go(string type, string beside) => Tabs(type, "", beside: beside).Should().Be(Heard + " x");

    [AvaloniaFact]
    public void What_is_selected_stays() =>
        Tabs("ComboBox", "Text = \"abc\"", keyDown: "If KeyCode = 9 And Shift = 0 Then Box1.SelStart = 1: Box1.SelLength = 1\r\nIf KeyCode = 88 Then Debug.Print Box1.SelStart & Box1.SelLength")
            .Should().Be(Heard + " x 11");

    [AvaloniaTheory]
    [InlineData("KeyCode = 0", "")]
    [InlineData("", "KeyAscii = 0")]
    [InlineData("", "KeyAscii = 90")]
    public void The_handlers_have_no_say(string keyDown, string keyPress)
    {
        foreach (var properties in new[] { "", "MultiLine = -1" })
            Tabs("TextBox", properties, keyDown: keyDown, keyPress: keyPress).Should().StartWith(Heard);
    }

    [AvaloniaFact]
    public void The_form_hears_it_first_with_KeyPreview() =>
        Tabs("TextBox", "", preview: true).Should().Be("FD9,0 D9,0 FP9 P9 FD16,1 D16,1 FD9,1 D9,1 FP9 P9 FU16 U16 x");

    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("ListBox")]
    [InlineData("ComboBox")]
    [InlineData("CommandButton")]
    public void It_goes_on_to_another_control_unheard(string type) => Tabs(type, "", "TabStop = -1", twoKeys: false).Should().Be("other");

    // From the last control Tab goes on to the first, past the menu bar, and Shift+Tab the other way.
    [AvaloniaTheory]
    [InlineData("TextBox", Menu)]
    [InlineData("ListBox", Menu)]
    [InlineData("ComboBox", Menu)]
    [InlineData("CommandButton", Menu)]
    [InlineData("TextBox", "")]
    public void It_goes_round_a_form_with_a_menu(string type, string beside)
    {
        Tabs(type, "", "TabStop = -1", beside, twoKeys: false, tabs: 2).Should().Be("x");
        Tabs(type, "", "TabStop = -1", beside, twoKeys: false, tabs: 3).Should().Be("other");
        Tabs(type, "", "TabStop = -1", beside, twoKeys: false, tabs: 1, tab: RawInputModifiers.Shift).Should().Be("other");
        Tabs(type, "", "TabStop = -1", beside, twoKeys: false, tabs: 2, tab: RawInputModifiers.Shift).Should().Be("x");
    }

    private const string Menu = "Begin VB.Menu mnuFile\r\nCaption = \"&File\"\r\nBegin VB.Menu mnuOpen\r\nCaption = \"&Open\"\r\nEnd\r\nEnd";

    // Tab, Shift+Tab, and then an x to see who has the focus.
    private static string Tabs(string type, string properties, string? other = null, string beside = "", string keyDown = "", string keyPress = "", bool preview = false, bool sliced = false, bool twoKeys = true,
        int tabs = 1, RawInputModifiers tab = RawInputModifiers.None)
    {
        var code = $"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3000
               ClientWidth = 4000
               KeyPreview = {(preview ? -1 : 0)}
               Begin VB.{type} Box1
                  Height = {(properties.Contains("MultiLine") || properties.Contains("Style = 1") ? 1200 : 315)}
                  Left = 120
                  {properties}
                  TabIndex = 0
                  Top = 120
                  Width = 2000
               End
               {(other is null ? "" : $"Begin VB.TextBox Other\r\nHeight = 315\r\nLeft = 120\r\nTabIndex = 1\r\nTop = 2000\r\nWidth = 2000\r\n{other}\r\nEnd")}
               {beside}
            End
            Attribute VB_Name = "Form1"
            Private Sub Box1_KeyDown(KeyCode As Integer, Shift As Integer)
            If KeyCode <> 88 Then Debug.Print "D" & KeyCode & "," & Shift Else Debug.Print "x"
            {keyDown}
            End Sub
            Private Sub Box1_KeyPress(KeyAscii As Integer)
            If KeyAscii <> 120 Then Debug.Print "P" & KeyAscii
            {keyPress}
            End Sub
            Private Sub Box1_KeyUp(KeyCode As Integer, Shift As Integer)
            If KeyCode <> 88 Then Debug.Print "U" & KeyCode
            End Sub
            {(preview ? """
            Private Sub Form_KeyDown(KeyCode As Integer, Shift As Integer)
            If KeyCode <> 88 Then Debug.Print "FD" & KeyCode & "," & Shift
            End Sub
            Private Sub Form_KeyPress(KeyAscii As Integer)
            If KeyAscii <> 120 Then Debug.Print "FP" & KeyAscii
            End Sub
            Private Sub Form_KeyUp(KeyCode As Integer, Shift As Integer)
            If KeyCode <> 88 Then Debug.Print "FU" & KeyCode
            End Sub
            """ : "")}
            {(other is null ? "" : "Private Sub Other_KeyDown(KeyCode As Integer, Shift As Integer)\r\nDebug.Print \"other\"\r\nEnd Sub")}
            """;
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, code.ReplaceLineEndings("\r\n"), new NullSink())!;
        project.AddForm(form);
        var printed = new List<string>();
        var errors = new List<Exception>();
        void OnFaulted(VBWindowContext _, Exception e) => errors.Add(e);
        Action<string> print = printed.Add;
        VBDebugConsole.Output += print;
        VBWindowContext.Faulted += OnFaulted;
        VBFormRuntime? window = null;
        try
        {
            VBLoader.RunForm(form, CancellationToken.None, out window, sliced ? new DebugController { TimeSliceMs = -1 } : null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            for (var i = 0; i < tabs; i++)
                Press(Key.Tab, tab);
            if (twoKeys)
            {
                window.KeyPress(Key.LeftShift, RawInputModifiers.Shift, PhysicalKey.None, null);
                Press(Key.Tab, RawInputModifiers.Shift);
                window.KeyRelease(Key.LeftShift, RawInputModifiers.None, PhysicalKey.None, null);
            }
            Press(Key.X, text: "x");
            errors.Should().BeEmpty();
            return string.Join(' ', printed);
        }
        finally
        {
            VBDebugConsole.Output -= print;
            VBWindowContext.Faulted -= OnFaulted;
            window?.Close();
            Dispatcher.UIThread.RunJobs();
        }

        void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None, string? text = null)
        {
            window!.KeyPress(key, modifiers, PhysicalKey.None, text);
            if (text is not null)
                window.KeyTextInput(text);
            window.KeyRelease(key, modifiers, PhysicalKey.None, text);
            Dispatcher.UIThread.RunJobs();
        }
    }
}
