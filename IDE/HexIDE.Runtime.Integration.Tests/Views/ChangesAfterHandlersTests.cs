using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// Where a control raises an event for a change, the change is made once the program's handler is through (#9131): an aligned PictureBox after Form_Resize, the file that
/// a FileListBox selects after PatternChange, and the tabs that an SSTab loses after Click. The programs and what they wrote are VB6 SP6's, native and p-code alike.
/// </summary>
public class ChangesAfterHandlersTests
{
    private static string Read(string file) =>
        File.ReadAllText(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "ChangesAfterHandlers", file)).ReplaceLineEndings("\n");

    // The folder's own name isn't the one VB6 ran in.
    private static string Known(string line) => line.StartsWith("after path:", StringComparison.Ordinal) ? line[..line.LastIndexOf(' ')] : line;

    private static string[] Did(string program, bool sliced)
    {
        var folder = Directory.CreateTempSubdirectory("hexide-changes-");
        try
        {
            var files = folder.CreateSubdirectory("files").FullName;
            foreach (var name in new[] { "a.txt", "b.txt", "c.frm" })
                File.WriteAllText(Path.Join(files, name), "x");
            var form = Read(program + "-form.txt").Replace("App.Path & \"\\files\"", $"\"{files}\"").Replace("App.Path", $"\"{folder.FullName}\"");
            return ComboBoxSelectionTests.Run(form, (window, printed) =>
            {
                var button = window.GetVisualDescendants().OfType<Button>().First(control => VBProps.GetName(control) == "Command1");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (var until = DateTime.UtcNow.AddSeconds(20); DateTime.UtcNow < until && (printed.Count == 0 || printed[^1] != "end");)
                    Dispatcher.UIThread.RunJobs();
            }, sliced).Select(Known).ToArray();
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [AvaloniaTheory]
    [InlineData("waiting", false)]
    [InlineData("waiting", true)]
    [InlineData("changing", false)]
    [InlineData("changing", true)]
    public void The_change_waits_for_the_handler(string program, bool sliced)
    {
        // On purpose: VB6 leaves tab 3 in front of an SSTab that has only two, if Click goes back to it. HexIDE goes to the first one again, with its Click.
        var expected = Read(program + "-vb6.txt").Replace("after tabback: 3 of 2 in 1", "Tab1_Click tabback from 3: 0 of 2 in 1\nafter tabback: 0 of 2 in 1")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Known);

        string.Join("\n", Did(program, sliced)).Should().Be(string.Join("\n", expected));
    }
}
