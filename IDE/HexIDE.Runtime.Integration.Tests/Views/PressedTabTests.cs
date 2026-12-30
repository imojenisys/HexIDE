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
/// Which tab a click, a key or code selects where a handler on the way there adds, removes, hides or selects tabs itself (#9156). Every row is what VB6 SP6 wrote,
/// native and p-code alike: the events with the selection each of them saw, and the selection at the end.
/// </summary>
public class PressedTabTests
{
    private static string Read(string file) =>
        File.ReadAllText(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "PressedTab", file)).ReplaceLineEndings("\n");

    private static List<string> Did(string control, IEnumerable<string> rows, bool sliced) =>
        ComboBoxSelectionTests.Run(Read(control + "-form.txt"), (window, printed) =>
        {
            void Settle() { for (var i = 0; i < 40; i++) Dispatcher.UIThread.RunJobs(); }
            Control Named(string name) => window.GetVisualDescendants().OfType<Control>().First(control => VBProps.GetName(control) == name);
            void Ask(string text) { ((TextBox)Named("Ask")).Text = text; Settle(); }
            var x = 56;
            foreach (var row in rows)
            {
                Ask(row);
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                var strip = Named("K");
                if (row.EndsWith("key", StringComparison.Ordinal))
                {
                    strip.Focus();
                    Settle();
                    window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
                    window.KeyRelease(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
                }
                else if (!row.EndsWith("code", StringComparison.Ordinal) && (control == "sstab" || row.EndsWith("mouse", StringComparison.Ordinal)))
                {
                    // Not twice at one place, which is a double-click.
                    x = 120 - x;
                    var at = strip.TranslatePoint(new Point(control == "tabstrip" ? x : row.EndsWith("last", StringComparison.Ordinal) ? 300 : 180, 10), window)!.Value;
                    window.MouseDown(at, MouseButton.Left);
                    window.MouseUp(at, MouseButton.Left);
                }
                Settle();
                Ask("say");
                printed[^1] = row + ":" + printed[^1];
            }
        }, sliced);

    // On purpose: where MouseDown leaves no tab at the place that was pressed, or KeyDown none to go to, VB6 raises BeforeClick all the same and then shows no tab as selected.
    private static readonly Dictionary<string, string> OnPurpose = new()
    {
        ["MouseDown clear, mouse"] = " MouseDown(a/1 of 3) MouseUp(none of 0) Click(none of 0) -> none of 0",
        ["MouseDown refill, mouse"] = " MouseDown(a/1 of 3) MouseUp(x/1 of 1) Click(x/1 of 1) -> x/1 of 1",
        ["KeyDown clear, key"] = " KeyDown(a/1 of 3) -> none of 0",
        ["KeyDown refill, key"] = " KeyDown(a/1 of 3) -> x/1 of 1",
    };

    [AvaloniaTheory]
    [InlineData("tabstrip", false)]
    [InlineData("tabstrip", true)]
    [InlineData("sstab", false)]
    [InlineData("sstab", true)]
    public void The_tab_is_VB6s_whatever_a_handler_does_to_the_tabs(string control, bool sliced)
    {
        var expected = Read(control + "-vb6.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Replace(", err 0", "").Split(':', 2))
            .Select(parts => (Row: parts[0], Line: parts[0] + ":" + (control == "tabstrip" ? OnPurpose.GetValueOrDefault(parts[0], parts[1]) : parts[1]))).ToList();

        var did = Did(control, expected.Select(row => row.Row), sliced);

        string.Join("\n", did).Should().Be(string.Join("\n", expected.Select(row => row.Line)));
    }
}
