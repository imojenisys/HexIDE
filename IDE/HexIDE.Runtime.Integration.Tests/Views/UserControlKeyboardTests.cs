using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #8195: VB6 SP6 native and p-code, with real keys. The orders and values below are from the issue's tables.
public class UserControlKeyboardTests
{
    private const string All = "UCn Form UCq Text1";
    private const string Single = "Form UCq Text1";
    private const string Empty = "Form UCe";

    [AvaloniaTheory]
    [InlineData("", "", 0, All, All, All, "abkc")]
    [InlineData("UCn", "KeyDown", 0, "UCn", "", All, "abc")]
    [InlineData("UCn", "KeyDown", 65, "UCn|Form UCq Text1", All, All, "abac")]
    [InlineData("UCn", "KeyPress", 0, All, "UCn", All, "abc")]
    [InlineData("UCn", "KeyPress", 120, All, "UCn|Form UCq Text1", All, "abxc")]
    [InlineData("UCn", "KeyUp", 0, All, All, "UCn", "abkc")]
    [InlineData("Form", "KeyDown", 0, "UCn Form", "", All, "abc")]
    [InlineData("Form", "KeyDown", 65, "UCn Form|UCq Text1", All, All, "abac")]
    [InlineData("Form", "KeyPress", 0, All, "UCn Form", All, "abc")]
    [InlineData("Form", "KeyUp", 0, All, All, "UCn Form", "abkc")]
    [InlineData("UCq", "KeyDown", 0, "UCn Form UCq", All, All, "abkc")]
    [InlineData("UCq", "KeyPress", 0, All, "UCn Form UCq", All, "abc")]
    [InlineData("UCq", "KeyPress", 120, All, "UCn Form UCq|Text1", All, "abxc")]
    public void Nested_preview_runs_each_handler_in_measured_order(string owner, string ev, int replacement,
        string down, string press, string up, string text)
    {
        using var run = new Run("UCn", owner, ev, replacement, formPreview: true, controlPreview: true);
        var box = run.PrepareText();
        run.Key(Key.K, "k");

        var ascii = ev == "KeyDown" && replacement == 65 ? 97 : 107;
        run.Check([.. Lines("KeyDown", down, 75, 0, replacement),
            .. Lines("KeyPress", press, ascii, replacement: replacement), .. Lines("KeyUp", up, 75, 0)]);
        box.Text.Should().Be(text);
    }

    [AvaloniaTheory]
    [InlineData(Key.K, RawInputModifiers.None, "KeyDown", 65, "Form UCq|Text1", Single, Single, 75, 107, "abkc", -1)]
    [InlineData(Key.K, RawInputModifiers.None, "KeyUp", 65, Single, Single, "Form UCq|Text1", 75, 107, "abkc", -1)]
    [InlineData(Key.Left, RawInputModifiers.None, "", 0, "UCq Text1", "", "UCq Text1", 37, 0, "abc", 1)]
    [InlineData(Key.Left, RawInputModifiers.None, "KeyDown", 0, "UCq", "", "UCq Text1", 37, 0, "abc", 2)]
    [InlineData(Key.Left, RawInputModifiers.None, "KeyDown", 39, "UCq|Text1", "", "UCq Text1", 37, 0, "abc", 3)]
    [InlineData(Key.Delete, RawInputModifiers.None, "", 0, "UCq Text1", "", "UCq Text1", 46, 0, "ab", -1)]
    [InlineData(Key.Delete, RawInputModifiers.Shift, "", 0, Single, "", Single, 46, 0, "ac", -1)]
    [InlineData(Key.PageUp, RawInputModifiers.None, "", 0, Single, "", Single, 33, 0, "abc", -1)]
    public void Nearest_preview_changes_what_the_box_hears(Key key, RawInputModifiers modifiers, string ev, int replacement,
        string down, string press, string up, int code, int ascii, string text, int caret)
    {
        using var run = new Run("UCq", "UCq", ev, replacement, formPreview: true, controlPreview: true);
        var box = run.PrepareText();
        run.Key(key, key == Key.K ? "k" : null, modifiers);

        var shift = modifiers == RawInputModifiers.Shift ? 1 : 0;
        run.Check([.. Lines("KeyDown", down, code, shift, replacement), .. Lines("KeyPress", press, ascii),
            .. Lines("KeyUp", up, code, shift, replacement)]);
        box.Text.Should().Be(text);
        if (caret >= 0)
            box.CaretIndex.Should().Be(caret);
    }

    [AvaloniaTheory]
    [InlineData("UCq", "UCq Text1", Key.Right, RawInputModifiers.Shift, 39, 1)]
    [InlineData("UCq", "UCq Text1", Key.Left, RawInputModifiers.Control, 37, 2)]
    [InlineData("UCq", "UCq Text1", Key.Home, RawInputModifiers.Shift, 36, 1)]
    [InlineData("UCq", "UCq Text1", Key.End, RawInputModifiers.Control, 35, 2)]
    [InlineData("UCe", "UCe", Key.Left, RawInputModifiers.Shift, 37, 1)]
    [InlineData("UCe", "UCe", Key.Down, RawInputModifiers.Control, 40, 2)]
    public void Outer_preview_does_not_see_keys_kept_by_the_target(string kind, string order, Key key,
        RawInputModifiers modifiers, int code, int shift)
    {
        using var run = new Run(kind, formPreview: true, controlPreview: true);
        if (kind == "UCq")
            _ = run.PrepareText();
        run.Key(key, modifiers: modifiers);
        run.Check([.. Lines("KeyDown", order, code, shift), .. Lines("KeyUp", order, code, shift)]);
    }

    [AvaloniaTheory]
    [InlineData(Key.K, "k", 75, 107, Empty, Empty, Empty)]
    [InlineData(Key.Enter, null, 13, 13, Empty, Empty, Empty)]
    [InlineData(Key.Escape, null, 27, 27, Empty, Empty, Empty)]
    [InlineData(Key.Space, " ", 32, 32, Empty, Empty, Empty)]
    [InlineData(Key.Back, null, 8, 8, Empty, Empty, Empty)]
    [InlineData(Key.Left, null, 37, 0, "UCe", "", "UCe")]
    [InlineData(Key.Up, null, 38, 0, "UCe", "", "UCe")]
    [InlineData(Key.Right, null, 39, 0, "UCe", "", "UCe")]
    [InlineData(Key.Down, null, 40, 0, "UCe", "", "UCe")]
    [InlineData(Key.Home, null, 36, 0, Empty, "", Empty)]
    [InlineData(Key.End, null, 35, 0, Empty, "", Empty)]
    [InlineData(Key.PageUp, null, 33, 0, Empty, "", Empty)]
    [InlineData(Key.Insert, null, 45, 0, Empty, "", Empty)]
    [InlineData(Key.Delete, null, 46, 0, Empty, "", Empty)]
    [InlineData(Key.F1, null, 112, 0, Empty, "", Empty)]
    [InlineData(Key.K, "k", 75, 0, "Form", "", Empty, "Form", "KeyDown", 0)]
    [InlineData(Key.K, "k", 75, 107, Empty, "Form|UCe", Empty, "Form", "KeyPress", 120)]
    [InlineData(Key.K, "k", 75, 107, Empty, Empty, Empty, "UCe", "KeyDown", 0)]
    public void Focused_UserControl_raises_its_own_keys(Key key, string? typed, int code, int ascii,
        string down, string press, string up, string owner = "", string ev = "", int replacement = 0)
    {
        using var run = new Run("UCe", owner, ev, replacement, formPreview: true);
        run.Focused.Should().BeOfType<VBUserControl>();
        run.Key(key, typed);
        run.Check([.. Lines("KeyDown", down, code, 0), .. Lines("KeyPress", press, ascii, replacement: replacement),
            .. Lines("KeyUp", up, code, 0)]);
    }

    [AvaloniaFact]
    public void Ctrl_A_in_a_UserControl_raises_KeyPress_1()
    {
        using var run = new Run("UCe", formPreview: true);
        run.Down(Key.LeftCtrl, RawInputModifiers.Control);
        run.Key(Key.A, modifiers: RawInputModifiers.Control);
        run.Up(Key.LeftCtrl, RawInputModifiers.None);
        run.Check([.. Lines("KeyDown", Empty, 17, 2), .. Lines("KeyDown", Empty, 65, 2), .. Lines("KeyPress", Empty, 1),
            .. Lines("KeyUp", Empty, 65, 2), .. Lines("KeyUp", Empty, 17, 0)]);
    }

    [AvaloniaTheory]
    [InlineData(Key.K, RawInputModifiers.None, "k", "UCe", 75, 107)]
    [InlineData(Key.F2, RawInputModifiers.None, null, "UCe", 113, 0)]
    [InlineData(Key.Tab, RawInputModifiers.Control, null, "UCe", 9, 0)]
    [InlineData(Key.Tab, RawInputModifiers.None, null, "", 0, 0)]
    public void A_UserControls_own_keys_do_not_require_preview(Key key, RawInputModifiers modifiers, string? typed, string order, int code, int ascii)
    {
        using var run = new Run("UCe");
        run.Key(key, typed, modifiers);
        var shift = modifiers == RawInputModifiers.Control ? 2 : 0;
        run.Check([.. Lines("KeyDown", order, code, shift), .. Lines("KeyPress", ascii == 0 ? "" : order, ascii),
            .. Lines("KeyUp", order, code, shift)]);
        if (key == Key.Tab && modifiers == RawInputModifiers.None)
            run.Focused.Should().BeOfType<VBCommandButton>();
    }

    [AvaloniaFact]
    public void Down_on_a_windowless_UserControl_raises_no_keys()
    {
        using var run = new Run("UCe", formPreview: true, controlPreview: true, windowless: true);
        run.Focused.Should().BeOfType<VBUserControl>();
        run.Key(Key.Down);
        run.Check([]);
    }

    [AvaloniaTheory]
    [InlineData(true, "UCq Text1")]
    [InlineData(false, "Text1")]
    public void The_UserControl_previews_its_TextBox_only_when_enabled(bool preview, string order)
    {
        using var run = new Run("UCq", controlPreview: preview);
        var box = run.PrepareText();
        run.Key(Key.K, "k");
        run.Check([.. Lines("KeyDown", order, 75, 0), .. Lines("KeyPress", order, 107), .. Lines("KeyUp", order, 75, 0)]);
        box.Text.Should().Be("abkc");
    }

    [AvaloniaTheory]
    [InlineData("", "UCb Command1", "UCb Command1", true, Key.Space)]
    [InlineData("KeyDown", "UCb", "UCb Command1", false, Key.Space)]
    [InlineData("KeyPress", "UCb Command1", "UCb", true, Key.Space)]
    [InlineData("", "", "", true, Key.Enter)]
    [InlineData("", "", "", false, Key.Down)]
    public void A_CommandButton_clicks_after_Space_KeyUp_and_owns_Enter(string ev, string down, string press, bool clicks, Key key)
    {
        using var run = new Run("UCb", "UCb", ev, controlPreview: true);
        run.Focused.Should().BeOfType<VBCommandButton>();
        run.Key(key, key == Key.Space ? " " : null);
        run.Check([.. Lines("KeyDown", down, 32, 0), .. Lines("KeyPress", press, 32),
            .. Lines("KeyUp", key == Key.Space ? "UCb Command1" : "", 32, 0), .. (clicks ? new[] { "Command1 Click" } : [])]);
    }

    private static IEnumerable<string> Lines(string ev, string order, int code, int? shift = null, int replacement = 0)
    {
        var groups = order.Split('|');
        return groups.SelectMany((group, i) => group.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(name => $"{name} {ev} {(i == 0 ? code : replacement)}{(shift is { } mask ? $" {mask}" : "")}"));
    }

    private sealed class Run : IDisposable
    {
        private readonly CancellationTokenSource cancel = new();
        private readonly List<string> printed = [];
        private readonly List<Exception> errors = [];
        private readonly VBFormRuntime window;

        public Run(string kind, string owner = "", string ev = "", int replacement = 0, bool formPreview = false,
            bool controlPreview = false, bool windowless = false)
        {
            VBDebugConsole.Output += printed.Add;
            VBWindowContext.Faulted += Faulted;
            VBWindowContext.RunTimeError += Faulted;
            VBWindowContext.CompileError += Faulted;
            _ = VBLoader.RunForm(BuildForm(kind, owner, ev, replacement, formPreview, controlPreview, windowless), cancel.Token, out window);
            Dispatcher.UIThread.RunJobs();
            errors.Should().BeEmpty();
            printed.Clear();
        }

        public IInputElement? Focused => window.FocusManager!.GetFocusedElement();

        public VBTextBox PrepareText()
        {
            var box = Focused.Should().BeOfType<VBTextBox>().Which;
            window.Context.ExecuteSub("Prepare");
            Dispatcher.UIThread.RunJobs();
            box.CaretIndex.Should().Be(2);
            return box;
        }

        public void Down(Key key, RawInputModifiers modifiers, string? symbol = null)
        {
            window.KeyPress(key, modifiers, PhysicalKey.None, symbol);
            Dispatcher.UIThread.RunJobs();
        }

        public void Up(Key key, RawInputModifiers modifiers)
        {
            window.KeyRelease(key, modifiers, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
        }

        public void Key(Key key, string? typed = null, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            Down(key, modifiers, typed);
            if (typed is not null)
            {
                window.KeyTextInput(typed);
                Dispatcher.UIThread.RunJobs();
            }
            Up(key, modifiers);
        }

        public void Check(string[] expected)
        {
            errors.Should().BeEmpty();
            printed.Should().Equal(expected);
        }

        private void Faulted(VBWindowContext context, Exception error) => errors.Add(error);

        public void Dispose()
        {
            cancel.Cancel();
            Dispatcher.UIThread.RunJobs();
            VBDebugConsole.Output -= printed.Add;
            VBWindowContext.Faulted -= Faulted;
            VBWindowContext.RunTimeError -= Faulted;
            VBWindowContext.CompileError -= Faulted;
            cancel.Dispose();
        }
    }

    private static FormDefinition BuildForm(string kind, string owner, string ev, int replacement, bool formPreview, bool controlPreview, bool windowless)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var registry = new Dictionary<string, ComponentBaseClass>();
        string Handlers(string prefix, string label) => string.Concat(new[] { "KeyDown", "KeyPress", "KeyUp" }.Select(name =>
        {
            var arg = name == "KeyPress" ? "KeyAscii" : "KeyCode";
            var shift = name != "KeyPress";
            var change = label == owner && name == ev ? $"\n{arg} = {replacement}" : "";
            return $"Private Sub {prefix}_{name}({arg} As Integer{(shift ? ", Shift As Integer" : "")})\n"
                + $"Debug.Print \"{label} {name} \" & {arg}{(shift ? " & \" \" & Shift" : "")}{change}\nEnd Sub\n";
        }));
        void Control(string name, string blocks, string code = "")
        {
            code = $"Attribute VB_Name = \"{name}\"\n" + Handlers("UserControl", name) + code;
            var definition = new FormDeserializer().Deserialize(project,
                $"VERSION 5.00\nBegin VB.UserControl {name}\nClientWidth = 2400\nClientHeight = 1200\n"
                + $"KeyPreview = {(controlPreview ? -1 : 0)}\n{(windowless ? "Windowless = -1\n" : "")}{blocks}End\n{code}",
                new UserControlKeyTests.Sink(), extraComponents: registry)!;
            var module = new ModuleDefinition(project, name, ModuleKind.UserControl);
            module.UpdateCode(code);
            module.UpdateFormPart(definition);
            project.AddModule(module);
            registry["P." + name] = UserControlComponentClass.ForModule("P." + name, definition, registry);
        }

        if (kind is "UCq" or "UCn")
            Control("UCq", UserControlKeyTests.Block("VB.TextBox", "Text1", 0, extra: "Text = \"abc\""), Handlers("Text1", "Text1")
                + "Public Sub Prepare()\nText1.SelStart = 2\nEnd Sub\n");
        if (kind == "UCn")
            Control("UCn", UserControlKeyTests.Block("P.UCq", "Inner", 0), "Public Sub Prepare()\nInner.Prepare\nEnd Sub\n");
        if (kind == "UCe")
            Control("UCe", "");
        if (kind == "UCb")
            Control("UCb", UserControlKeyTests.Block("VB.CommandButton", "Command1", 0), Handlers("Command1", "Command1")
                + "Private Sub Command1_Click()\nDebug.Print \"Command1 Click\"\nEnd Sub\n");

        var form = new FormDeserializer().Deserialize(project, "VERSION 5.00\nBegin VB.Form Form1\nClientWidth = 6000\nClientHeight = 4000\n"
            + $"KeyPreview = {(formPreview ? -1 : 0)}\n" + UserControlKeyTests.Block("P." + kind, "Outer", 0)
            + UserControlKeyTests.Block("VB.CommandButton", "NextControl", 1)
            + "End\nAttribute VB_Name = \"Form1\"\n" + Handlers("Form", "Form")
            + (kind is "UCq" or "UCn" ? "Public Sub Prepare()\nOuter.Prepare\nEnd Sub\n" : ""),
            new UserControlKeyTests.Sink(), extraComponents: registry)!;
        project.AddForm(form);
        return form;
    }
}
