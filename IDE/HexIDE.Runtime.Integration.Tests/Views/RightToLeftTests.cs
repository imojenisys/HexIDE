using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Serialization;
using static HexIDE.Runtime.Integration.Tests.Views.UserControlKeyTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code, on British, Hebrew and Arabic Windows: #9198.
public class RightToLeftTests
{
    private const string Saved = "RightToLeft = -1  'True\n";

    public static IEnumerable<TheoryDataRow<string>> Targets()
    {
        foreach (var type in new[] { "Form", "Label", "CheckBox", "OptionButton", "ListBox", "ComboBox",
                     "TextBox", "CommandButton", "Frame", "PictureBox" })
            yield return new(type);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Targets))]
    public void Saved_True_reads_False(string type)
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        var target = type == "Form" ? "Me" : "x";
        using var run = new Run("", formSettings: Saved, blocks: type == "Form" ? "" : Block("VB." + type, target, 0, extra: Saved),
            formCode: $"Private Sub Form_Load()\nDebug.Print {target}.RightToLeft\nEnd Sub\n");
        run.Lib.Printed.Should().Equal(new Vb6Value(false));
        (type == "Form" ? run.Window : run.Named(target)).FlowDirection.Should().Be(FlowDirection.LeftToRight);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Targets))]
    public void Assignments_directly_through_Object_and_by_name_leave_it_False(string type)
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        var target = type == "Form" ? "Me" : "x";
        using var run = new Run("", blocks: type == "Form" ? "" : Block("VB." + type, target, 0), formCode: $"""
            Private Sub Form_Load()
                Dim o As Object
                Set o = {target}
                {target}.RightToLeft = True
                Debug.Print {target}.RightToLeft
                {target}.RightToLeft = False
                Debug.Print {target}.RightToLeft
                o.RightToLeft = True
                Debug.Print o.RightToLeft
                o.RightToLeft = False
                Debug.Print o.RightToLeft
                CallByName o, "RightToLeft", VbLet, True
                Debug.Print CallByName(o, "RightToLeft", VbGet)
                CallByName o, "RightToLeft", VbLet, False
                Debug.Print CallByName(o, "RightToLeft", VbGet)
            End Sub
            """);
        run.Faults.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
        run.Lib.Printed.Select(v => v.Value).Should().Equal(false, false, false, false, false, false);
    }

    [AvaloniaTheory]
    [InlineData("HScrollBar")]
    [InlineData("VScrollBar")]
    public void A_scroll_bar_refuses_True_and_takes_False(string type)
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        using var run = new Run("", blocks: Block("VB." + type, "bar", 0), formCode: """
            Private Sub Form_Load()
                Dim o As Object
                Set o = bar
                On Error Resume Next
                bar.RightToLeft = True
                Debug.Print Err.Number, bar.RightToLeft
                Err.Clear
                o.RightToLeft = True
                Debug.Print Err.Number, Err.Description, o.RightToLeft
                Err.Clear
                CallByName o, "RightToLeft", VbLet, True
                Debug.Print Err.Number, Err.Description, CallByName(o, "RightToLeft", VbGet)
                Err.Clear
                bar.RightToLeft = False
                Debug.Print Err.Number, bar.RightToLeft
            End Sub
            """);
        run.Lib.Printed.Select(v => v.Value).Should().Equal(-2147467259L, false, 7L, "Out of memory", false,
            7L, "Out of memory", false, 0L, false);
    }

    [AvaloniaTheory]
    [InlineData("Label", "\"abc\"", 13)]
    [InlineData("Label", "Null", 13)]
    [InlineData("Label", "2", 0)]
    [InlineData("Label", "\"True\"", 0)]
    [InlineData("HScrollBar", "\"abc\"", 13)]
    [InlineData("HScrollBar", "Null", 13)]
    [InlineData("HScrollBar", "2", 7)]
    [InlineData("HScrollBar", "\"True\"", 7)]
    public void Conversion_to_Boolean_comes_first(string type, string expression, long error)
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        using var run = new Run("", blocks: Block("VB." + type, "x", 0), formCode: $"""
            Private Sub Form_Load()
                Dim o As Object
                Set o = x
                On Error Resume Next
                o.RightToLeft = {expression}
                Debug.Print Err.Number, o.RightToLeft
                Err.Clear
                CallByName o, "RightToLeft", VbLet, {expression}
                Debug.Print Err.Number, o.RightToLeft
            End Sub
            """);
        run.Lib.Printed.Select(v => v.Value).Should().Equal(error, false, error, false);
    }

    [AvaloniaTheory]
    [InlineData("DriveListBox"), InlineData("DirListBox"), InlineData("FileListBox"), InlineData("Shape")]
    [InlineData("Line"), InlineData("Image"), InlineData("Timer"), InlineData("OLE")]
    public void A_control_without_the_property_still_raises_438(string type)
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        using var run = new Run("", blocks: Block("VB." + type, "x", 0), formCode: """
            Private Sub Form_Load()
                Dim o As Object, v As Variant
                Set o = x
                On Error Resume Next
                v = o.RightToLeft
                Debug.Print Err.Number
                Err.Clear
                o.RightToLeft = True
                Debug.Print Err.Number
            End Sub
            """);
        run.Faults.Should().BeEmpty();
        run.Lib.Printed.Should().Equal(new Vb6Value(438L), new Vb6Value(438L));
    }

    // Off Windows the program's culture stands in for the system locale, a HexIDE decision (#9198).
    [AvaloniaTheory]
    [InlineData(1033, 1037, "he-IL", false)]
    [InlineData(1037, 1033, "en-GB", true)]
    [InlineData(1025, 1033, "en-GB", true)]
    [InlineData(0, 0, "en-GB", false)]
    [InlineData(0, 0, "he-IL", true)]
    public void Only_the_system_locale_decides_on_Windows(int system, int language, string culture, bool enabled)
    {
        using var languages = WindowsLanguages.Use(system == 0 ? null : new(system, language, language));
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo(culture));
        using var run = new Run("", blocks: Block("VB.CheckBox", "Check1", 0, extra: Saved), formCode: """
            Private Sub Form_Load()
                Debug.Print Check1.RightToLeft
                Me.RightToLeft = True
                Debug.Print Me.RightToLeft
            End Sub
            """);
        run.Lib.Printed.Select(v => v.Value).Should().Equal(enabled, enabled);
        run.Window.FlowDirection.Should().Be(enabled ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
    }

    [AvaloniaFact]
    public void A_UserControls_own_property_ignores_both_the_ctl_and_the_assignment()
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        using var run = new Run(Saved, controlCode: """
            Private Sub UserControl_ReadProperties(PropBag As PropertyBag)
                Debug.Print UserControl.RightToLeft
                UserControl.RightToLeft = True
                Debug.Print RightToLeft
                RightToLeft = False
                Debug.Print UserControl.RightToLeft
            End Sub
            """);
        run.Faults.Should().BeEmpty();
        run.Lib.Printed.Select(v => v.Value).Should().Equal(false, false, false);
    }

    [AvaloniaTheory]
    [InlineData("Debug.Print UserControl.RightToLeft")]
    [InlineData("UserControl.RightToLeft = True")]
    public void The_UserControls_own_property_still_refuses_on_a_Hebrew_system(string statement)
    {
        using var languages = WindowsLanguages.Use(new(1037, 1033, 1033));
        using var run = new Run(Saved, controlCode: $"Private Sub UserControl_ReadProperties(PropBag As PropertyBag)\n{statement}\nEnd Sub\n");
        run.Faults.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
            .Which.Message.Should().Be("UserControl.RightToLeft is not implemented (#7123)");
    }

    [AvaloniaTheory]
    [InlineData("Form")]
    [InlineData("PictureBox")]
    [InlineData("Frame")]
    public void Ambient_reads_False_on_a_form_saved_with_True(string host)
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        var child = Block("P.Dial", "uc1", 0);
        using var run = new Run("", formSettings: Saved, blocks: host == "Form" ? child : Block("VB." + host, "x", 0, child),
            formCode: "Private Sub Form_Load()\nMe.RightToLeft = True\nDebug.Print Me.RightToLeft\nEnd Sub\n",
            controlCode: """
                Private Sub UserControl_ReadProperties(PropBag As PropertyBag)
                    Debug.Print Ambient.RightToLeft
                End Sub
                Private Sub UserControl_AmbientChanged(PropertyName As String)
                    Debug.Print PropertyName
                End Sub
                """);
        run.Faults.Should().BeEmpty();
        run.Lib.Printed.Should().Equal(new Vb6Value(false), new Vb6Value(false));
    }

    [AvaloniaTheory]
    [InlineData("CheckBox", "Caption = \"Check\"")]
    [InlineData("ComboBox", "Text = \"Text\"")]
    public void A_saved_True_looks_the_same_as_no_line(string type, string settings)
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        byte[] Picture(string line)
        {
            using var run = new Run("", blocks: Block("VB." + type, "x", 0, extra: line + settings));
            Dispatcher.UIThread.RunJobs();
            using var frame = run.Window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No rendered frame");
            using var stream = new MemoryStream();
            frame.Save(stream, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            return stream.ToArray();
        }
        Picture(Saved).Should().Equal(Picture(""));
    }

    [AvaloniaFact]
    public async Task Setting_the_form_does_not_move_its_controls()
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        using var run = new Run("", blocks: Block("VB.CommandButton", "Command1", 0),
            formCode: "Private Sub Form_Click()\nMe.RightToLeft = True\nEnd Sub\n");
        run.Window.SetRenderScaling(1.5);
        Dispatcher.UIThread.RunJobs();
        var button = run.Named("Command1");
        var before = button.TranslatePoint(default, run.Window)!.Value;
        await run.Context.ControlEvent("Form_Click");
        Dispatcher.UIThread.RunJobs();
        button.TranslatePoint(default, run.Window).Should().Be(before);
        button.FlowDirection.Should().Be(FlowDirection.LeftToRight);
    }

    [AvaloniaFact]
    public void The_designer_and_the_file_keep_True()
    {
        using var languages = WindowsLanguages.Use(new(1033, 1033, 1033));
        var form = Run.BuildForm("", "", "", "", false, Block("VB.CheckBox", "Check1", 0, extra: Saved), Saved, null, "Dial", null, "VB.Form");
        using var run = new Run(form);
        form.Components.Single(c => c.BaseClass is CheckBoxComponentClass).GetPropertyOrDefault(VBProperties.RightToLeftProperty).Should().BeTrue();
        var saved = new FormSerializer().Serialize(form, "Form1.frm").frmText;
        saved.ReplaceLineEndings("\n").Split('\n').Where(line => line.TrimStart().StartsWith("RightToLeft", StringComparison.Ordinal))
            .Should().HaveCount(2).And.OnlyContain(line => line.Contains("-1"));
    }
}
