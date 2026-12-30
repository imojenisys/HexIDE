using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// Letters typed into a FileListBox or a DirListBox look for the item that starts with all of them, as in a sorted ListBox, and each one that finds an item raises Click (#9155).
/// Every line of TestData/Keys/filelist.txt is VB6's own, from real keys. The oracle page is key-events-keydown-keypress-and-keyup.md.
/// </summary>
public class LettersInFileListsTests
{
    private static readonly string[][] Rows = File.ReadAllLines(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "Keys", "filelist.txt"))
        .Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split('\t')).ToArray();

    public static TheoryData<string> Files() => [.. Rows.Where(row => row[1] == "FileListBox").Select(row => row[0])];
    public static TheoryData<string> Folders() => [.. Rows.Where(row => row[1] == "DirListBox").Select(row => row[0])];
    public static bool OnWindows => OperatingSystem.IsWindows();

    [AvaloniaTheory]
    [MemberData(nameof(Files))]
    public void Each_letter_finds_the_file_that_it_finds_in_VB6(string name) => Check(name);

    // The folders above the list's are in it too, and off Windows they can start with any letter.
    [AvaloniaTheory(Skip = "The folders above it have other names", SkipUnless = nameof(OnWindows))]
    [MemberData(nameof(Folders))]
    public void Each_letter_finds_the_folder_that_it_finds_in_VB6(string name) => Check(name);

    private static void Check(string name)
    {
        var row = Rows.Single(row => row[0] == name);
        var folder = Directory.CreateTempSubdirectory("hexide-letters-");
        try
        {
            foreach (var item in new[] { "42", "Apex", "apple", "apricot", "apt", "avocado", "banana", "blue", "cherry", "x40", "x41" })
                if (row[1] == "FileListBox")
                    File.WriteAllText(Path.Join(folder.FullName, item), "");
                else
                    folder.CreateSubdirectory(item);
            ComboBoxSelectionTests.Run($"""
                VERSION 5.00
                Begin VB.Form Form1
                   ClientHeight = 4000
                   ClientWidth = 4000
                   Begin VB.{row[1]} List
                      Height = 3000
                      Width = 3000
                   End
                End
                Attribute VB_Name = "Form1"
                Private Sub Form_Load()
                List.Path = "{folder.FullName}"
                {(row[2] == "" ? "" : $"List.ListIndex = {row[2]}")}
                End Sub
                Private Sub List_Click()
                Debug.Print List.ListIndex
                End Sub
                """, (window, printed) =>
            {
                long now = 100_000;
                window.GetVisualDescendants().OfType<VBListBox>().Single().Letters.Clock = () => now;
                var clicks = new List<string>();
                foreach (var key in row[3].Split(' ').Select(key => key.Split(':')))
                {
                    printed.Clear();
                    var code = int.Parse(key[0]);
                    if (code == 40)
                        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.None, null);
                    else
                    {
                        var letter = ((char)code).ToString().ToLowerInvariant();
                        window.KeyPress(code < 65 ? Key.D0 + code - '0' : Key.A + code - 'A', RawInputModifiers.None, PhysicalKey.None, letter);
                        window.KeyTextInput(letter);
                    }
                    Dispatcher.UIThread.RunJobs();
                    clicks.Add(printed.Count == 0 ? "-" : string.Join('+', printed.Select(line => line.Trim())));
                    now += int.Parse(key[1]);
                }
                string.Join(' ', clicks).Should().Be(row[4]);
            });
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
