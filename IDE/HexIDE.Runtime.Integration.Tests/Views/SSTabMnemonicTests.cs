using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using static HexIDE.Runtime.Integration.Tests.Views.UserControlKeyTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class SSTabMnemonicTests
{
    private static string Tab(string name = "SSTab1", int index = 2, string settings = "", string child = "") =>
        Block("TabDlg.SSTab", name, index, child, "Tabs = 2\nTabCaption(1) = \"T&wo\"\n" + settings);

    private static string Form(string blocks, string code, string name = "Form1", bool preview = false) => $$"""
        VERSION 5.00
        Begin VB.Form {{name}}
            Caption = "{{name}}"
            ClientWidth = 6000
            ClientHeight = 5000
            KeyPreview = {{(preview ? -1 : 0)}}
            {{Block("VB.TextBox", "Text1", 0)}}
            {{blocks}}
        End
        Attribute VB_Name = "{{name}}"
        Public Sub Focus_Text1()
            Text1.SetFocus
        End Sub
        {{code}}
        """;

    private static VBSSTab Tabs(Window window, string name = "SSTab1") =>
        window.GetVisualDescendants().OfType<VBSSTab>().Single(c => VBProps.GetName(c) == name);

    private static void AltW(Window window)
    {
        window.KeyPressQwerty(PhysicalKey.W, RawInputModifiers.Alt);
        window.KeyReleaseQwerty(PhysicalKey.W, RawInputModifiers.Alt);
        OptionTabStopTests.Pump();
    }

    // VB6 SP6, native and p-code: #8036 and validate-and-leaving-a-control.md, "Alt+W, SSTab1's second tab".
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void From_a_text_box_Validate_precedes_Click_and_the_focus_events(bool preview)
    {
        using var run = OptionTabStopTests.Start(Form(Tab(), """
            Private Sub Text1_KeyDown(KeyCode As Integer, Shift As Integer)
                If KeyCode = 18 Then Debug.Print "Text1 Alt"
                If KeyCode = 87 Then Debug.Print "Text1 KeyDown"
                KeyCode = 0
            End Sub
            Private Sub Form_KeyDown(KeyCode As Integer, Shift As Integer)
                If KeyCode = 18 Then Debug.Print "Form Alt"
                If KeyCode = 87 Then
                    Debug.Print "Form KeyDown"
                    KeyCode = 0
                End If
            End Sub
            Private Sub Text1_Validate(Cancel As Boolean)
                Debug.Print "Validate " & ActiveControl.Name
            End Sub
            Private Sub SSTab1_Click(PreviousTab As Integer)
                Debug.Print "Click " & PreviousTab & " " & SSTab1.Tab & " " & ActiveControl.Name
            End Sub
            Private Sub Text1_LostFocus()
                Debug.Print "LostFocus " & ActiveControl.Name
            End Sub
            Private Sub SSTab1_GotFocus()
                Debug.Print "GotFocus " & ActiveControl.Name
            End Sub
            """, preview: preview));
        run.SetFocus("Text1");

        run.Window.KeyPress(Key.LeftAlt, RawInputModifiers.Alt, PhysicalKey.AltLeft, null);
        AltW(run.Window);
        run.Window.KeyRelease(Key.LeftAlt, RawInputModifiers.None, PhysicalKey.AltLeft, null);

        run.Errors.Should().BeEmpty();
        string[] events = ["Text1 Alt", "Validate Text1", "Click 0 1 SSTab1", "LostFocus SSTab1", "GotFocus SSTab1"];
        run.Printed.Should().Equal(preview ? ["Form Alt", .. events] : events);
        Tabs(run.Window).IsFocused.Should().BeTrue();
    }

    [AvaloniaTheory]
    [InlineData("SSTab1.Visible", "")]
    [InlineData("SSTab1.Enabled", "")]
    [InlineData("SSTab1.TabVisible(1)", "")]
    [InlineData("SSTab1.TabEnabled(1)", "")]
    [InlineData("Frame1.Visible", "VB.Frame")]
    [InlineData("Frame1.Enabled", "VB.Frame")]
    [InlineData("Outer.Tab", "TabDlg.SSTab")]
    public void Only_an_enabled_visible_tab_in_a_showing_container_answers(string property, string container)
    {
        var tab = Tab(settings: container == "TabDlg.SSTab" ? "Top = 330" : "");
        var blocks = container switch
        {
            "VB.Frame" => Block(container, "Frame1", 1, tab, "Height = 3000\nWidth = 3000"),
            "TabDlg.SSTab" => Block(container, "Outer", 1, tab, """
                Height = 3000
                Width = 3000
                Tab(0).ControlEnabled = -1
                Tab(0).ControlCount = 1
                Tab(0).Control(0) = "SSTab1"
                """),
            _ => tab,
        };
        using var run = OptionTabStopTests.Start(Form(blocks, $$"""
            Public Sub BlockTab()
                {{property}} = {{(container == "TabDlg.SSTab" ? "1" : "False")}}
            End Sub
            Public Sub AllowTab()
                {{property}} = {{(container == "TabDlg.SSTab" ? "0" : "True")}}
            End Sub
            """));
        run.SetFocus("Text1");
        run.Call("BlockTab");
        AltW(run.Window);
        var target = Tabs(run.Window);
        target.Tab.Should().Be(0);
        target.IsFocused.Should().BeFalse();

        run.Call("AllowTab");
        AltW(run.Window);
        run.Errors.Should().BeEmpty();
        target.Tab.Should().Be(1);
        target.IsFocused.Should().BeTrue();
    }

    [AvaloniaTheory]
    [InlineData("VB.CommandButton", "Marked")]
    [InlineData("VB.Label", "Text2")]
    public void An_existing_button_or_label_binding_takes_precedence(string type, string focused)
    {
        using var run = OptionTabStopTests.Start(Form(
            Tab(index: 1) + Block(type, "Marked", 2, extra: "Caption = \"&Wrong\"") + Block("VB.TextBox", "Text2", 3), """
            Public Sub HideMarked()
                Marked.Visible = False
            End Sub
            """));
        run.SetFocus("Text1");
        AltW(run.Window);
        var target = Tabs(run.Window);
        target.Tab.Should().Be(0);
        run.Window.GetVisualDescendants().OfType<Control>()
            .Single(c => VBProps.GetName(c) == focused).IsFocused.Should().BeTrue();

        run.SetFocus("Text1");
        run.Call("HideMarked");
        AltW(run.Window);
        target.Tab.Should().Be(1);
    }

    [AvaloniaFact]
    public void A_menu_keeps_its_letter_and_an_open_menu_keeps_the_keyboard()
    {
        var before = FormNativeMenu.UseSystemMenuBar;
        FormNativeMenu.UseSystemMenuBar = false;
        try
        {
            using var run = OptionTabStopTests.Start(Form(Tab() + """
                Begin VB.Menu mnuWindow
                    Caption = "&Window"
                    Begin VB.Menu mnuItem
                        Caption = "Item"
                    End
                End
                """, """
                Public Sub ChangeMenuLetter()
                    mnuWindow.Caption = "&Menu"
                End Sub
                """));
            run.SetFocus("Text1");
            var window = run.Window;
            window.KeyPressQwerty(PhysicalKey.AltLeft, RawInputModifiers.Alt);
            AltW(window);
            window.KeyReleaseQwerty(PhysicalKey.AltLeft, RawInputModifiers.None);
            var menu = window.GetVisualDescendants().OfType<VBMenuBar>().Single();
            menu.Items.OfType<MenuItem>().Single().IsSubMenuOpen.Should().BeTrue();
            var target = Tabs(window);
            target.Tab.Should().Be(0);
            run.Call("ChangeMenuLetter");
            AltW(window);
            target.Tab.Should().Be(0);

            menu.Close();
            run.SetFocus("Text1");
            AltW(window);
            target.Tab.Should().Be(1);
        }
        finally { FormNativeMenu.UseSystemMenuBar = before; }
    }

    // Two SSTabs sharing a key were unmeasured. #8036 specifies the first in the form's tab order.
    [AvaloniaFact]
    public void Two_SSTabs_share_the_letter_in_tab_order()
    {
        using var run = OptionTabStopTests.Start(Form(Tab("Later", 2) + Tab("Earlier", 1), ""));
        run.SetFocus("Text1");
        AltW(run.Window);
        Tabs(run.Window, "Earlier").Tab.Should().Be(1);
        Tabs(run.Window, "Later").Tab.Should().Be(0);
    }

    [AvaloniaFact]
    public void A_loaded_control_array_element_can_answer_after_repeated_unload()
    {
        using var run = OptionTabStopTests.Start(Form(Tab(settings: "Index = 0"), """
            Public Sub ReloadTabs()
                SSTab1(0).Visible = False
                Dim n As Integer
                For n = 1 To 20
                    Load SSTab1(1)
                    Unload SSTab1(1)
                Next
                Load SSTab1(1)
                SSTab1(1).Visible = True
                SSTab1(1).TabCaption(1) = "T&wo"
            End Sub
            Private Sub SSTab1_Click(Index As Integer, PreviousTab As Integer)
                Debug.Print Index & " " & PreviousTab
            End Sub
            """));
        run.Call("ReloadTabs");
        run.SetFocus("Text1");
        AltW(run.Window);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("1 0");
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void Another_form_does_not_dispatch_the_mnemonic_to_this_form(int modal)
    {
        VBFormRuntime? other = null;
        using var opened = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((window, _) =>
        {
            if (window.Title == "Form2")
                other = window;
        });
        using var run = OptionTabStopTests.Start(Form(Tab(), $$"""
            Public Sub OpenOther()
                Form2.Show {{modal}}
            End Sub
            """), second: Form("", """
            Public Sub CloseMe()
                Unload Me
            End Sub
            """, "Form2"));
        run.Call("OpenOther");
        other.Should().NotBeNull();
        other!.ExecuteSub("Focus_Text1");
        OptionTabStopTests.Pump();
        AltW(other);
        var target = Tabs(run.Window);
        target.Tab.Should().Be(0);
        if (modal == 1)
        {
            ((VBFormRuntime)run.Window).HeldBy.Should().BeSameAs(other);
            AltW(run.Window);
            target.Tab.Should().Be(0);
        }

        other.ExecuteSub("CloseMe");
        OptionTabStopTests.Pump();
        run.SetFocus("Text1");
        AltW(run.Window);
        run.Errors.Should().BeEmpty();
        target.Tab.Should().Be(1);
    }

    [AvaloniaFact]
    public void One_press_clicks_once_after_twenty_form_unloads()
    {
        VBFormRuntime? other = null;
        using var opened = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((window, _) =>
        {
            if (window.Title == "Form2")
                other = window;
        });
        using var run = OptionTabStopTests.Start(Form("", """
            Public Sub ReloadOther()
                Dim n As Integer
                For n = 1 To 20
                    Load Form2
                    Unload Form2
                Next
                Form2.Show
            End Sub
            """), second: Form(Tab(), """
            Private Sub SSTab1_Click(PreviousTab As Integer)
                Debug.Print "Click " & PreviousTab
            End Sub
            """, "Form2"));
        run.Call("ReloadOther");
        other.Should().NotBeNull();
        other!.ExecuteSub("Focus_Text1");
        OptionTabStopTests.Pump();
        AltW(other);
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("Click 0");
    }
}
