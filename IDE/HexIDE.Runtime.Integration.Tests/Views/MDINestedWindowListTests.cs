using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Runtime.BuiltinControls;
using static HexIDE.Runtime.Integration.Tests.Views.MDIChildRuntimeTests;
using static HexIDE.Runtime.Integration.Tests.Views.MDIWindowListTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code: the WindowList table and notes in #9358.
public sealed class MDINestedWindowListTests : IDisposable
{
    // On a Mac the menus stand in the system's bar, and a child with menus is refused there (#5313).
    private readonly bool systemMenuBar = FormNativeMenu.UseSystemMenuBar;

    public MDINestedWindowListTests() => FormNativeMenu.UseSystemMenuBar = false;

    public void Dispose() => FormNativeMenu.UseSystemMenuBar = systemMenuBar;

    private const string ShowPair = """
        Dim second As Form1
        Form1.Caption = "Kid"
        Form1.Show
        Set second = New Form1
        second.Caption = "Second"
        second.Show
        DoEvents
        """;

    private const string ClickHandlers = """
        Private Sub mnuWin_Click()
            Debug.Print "menu|Win"
        End Sub
        Private Sub mnuList_Click()
            Debug.Print "menu|List"
            mnuA.Visible = False
            mnuB.Visible = False
        End Sub
        """;

    [AvaloniaTheory]
    [InlineData(false, 1, false, false)] // MDI form, Win{Casc, List}
    [InlineData(false, 1, true, false)] // MDI form, Win{Casc, List{A, B}}
    [InlineData(false, 2, false, false)] // MDI form, Win{More{List}}
    [InlineData(true, 0, true, false)] // Child, Win{Casc}
    [InlineData(true, 1, false, false)] // Child, Win{Casc, List}
    [InlineData(true, 1, true, false)] // Child, Win{Casc, List{A, B}}
    [InlineData(true, 1, false, true)] // Parent on its bar, child below its own
    [InlineData(false, 1, false, true)] // The outer menu and its only item both have a list
    public void Saved_window_lists_fill_on_open(bool childOwnsMenus, int depth, bool ownItems, bool parentList)
    {
        var authored = !ownItems ? "" : depth == 0 ? Menu("Casc") : Menu("A") + Menu("B");
        var list = depth == 0 ? Menu("Win", authored, windowList: true) : Menu("List", authored, windowList: true);
        if (depth == 1)
            list = Menu("Win", (parentList && !childOwnsMenus ? "" : Menu("Casc")) + list,
                windowList: parentList && !childOwnsMenus);
        else if (depth == 2)
            list = Menu("Win", Menu("More", list));

        var run = Run(ShowPair, mdiBlocks: !childOwnsMenus ? list : parentList ? Menu("Parent", windowList: true) : "",
            designerLines: childOwnsMenus ? list : "", input: window =>
            {
                var win = BarMenu(window, "&Win");
                var target = depth switch
                {
                    0 => win,
                    1 => Submenu(win, "&List"),
                    _ => Submenu(Submenu(win, "&More"), "&List")
                };
                target.HasSubMenu.Should().BeTrue();
                var saved = !ownItems ? [] : depth == 0 ? new[] { "_Casc" } : new[] { "_A", "_B" };
                VisibleItems(target).Should().Equal(saved);

                Open(win);
                if (depth == 2)
                    Open(Submenu(win, "&More"));
                if (depth > 0)
                    Open(target);
                var prefix = ownItems ? saved.Append("-") : saved;
                VisibleItems(target).Should().Equal([.. prefix, "_1 Kid", "_2 Second (checked)"]);
                if (parentList && !childOwnsMenus)
                    VisibleItems(win).Should().Equal("_List", "-", "_1 Kid", "_2 Second (checked)");
            });

        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void A_list_without_children_is_already_an_empty_submenu()
    {
        var run = Run("MDIForm1.Show\r\nDoEvents", mdiBlocks: Menu("Win", Menu("List", windowList: true)), input: window =>
        {
            var win = BarMenu(window, "&Win");
            var list = Submenu(win, "&List");
            list.HasSubMenu.Should().BeTrue();
            Open(win);
            Open(list);
            VisibleItems(list).Should().BeEmpty();
        });

        run.Errors.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_nested_list_raises_each_Click_and_can_activate_a_child(bool useAccessKey)
    {
        var run = Run(ShowPair, mdiBlocks: Menu("Win", Menu("List", Menu("A") + Menu("B"), windowList: true)),
            mdiEvents: ClickHandlers + "\r\n" + """
                Private Sub FocusKid()
                    Form1.SetFocus
                End Sub
                """, input: window =>
            {
                var win = BarMenu(window, "&Win");
                Open(win);
                var list = Submenu(win, "&List");
                Open(list);
                VisibleItems(list).Should().Equal("_1 Kid", "_2 Second (checked)");

                if (useAccessKey)
                    window.KeyPressQwerty(PhysicalKey.Digit1, RawInputModifiers.None);
                else
                    Click(Submenu(list, "&1 Kid"));
                Dispatcher.UIThread.RunJobs();
                win.IsSubMenuOpen.Should().BeFalse();
                window.Context.MdiWorkspace!.ActiveChild!.Caption.Should().Be("Kid");

                Open(win);
                Open(list);
                VisibleItems(list).Should().Equal("_1 Kid (checked)", "_2 Second");
                Click(Submenu(list, "&2 Second"));
                window.Context.MdiWorkspace.ActiveChild!.Caption.Should().Be("Second");

                window.ExecuteSub("FocusKid");
                Dispatcher.UIThread.RunJobs();
                Open(win);
                Open(list);
                VisibleItems(list).Should().Equal("_1 Kid (checked)", "_2 Second");
            });

        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line.StartsWith("menu|", StringComparison.Ordinal))
            .Should().Equal("menu|Win", "menu|List", "menu|Win", "menu|List", "menu|Win", "menu|List");
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_shared_bar_follows_each_instance_and_drops_hidden_and_closed_children(bool hideActive)
    {
        var run = Run("MDIForm1.Show\r\nDoEvents", mdiBlocks: Menu("Parent", windowList: true),
            designerLines: Menu("Win", Menu("List", windowList: true)), mdiEvents: """
                Private second As Form1
                Private Sub ShowPair()
                    Form1.Caption = "Kid"
                    Form1.Show
                    Set second = New Form1
                    second.Caption = "Second"
                    second.Show
                End Sub
                Private Sub FocusKid()
                    Form1.SetFocus
                End Sub
                Private Sub HideSecond()
                    second.Hide
                End Sub
                Private Sub ShowSecond()
                    second.Show
                End Sub
                Private Sub CloseSecond()
                    Unload second
                End Sub
                Private Sub CloseKid()
                    Unload Form1
                End Sub
                """, input: window =>
            {
                var parent = BarMenu(window, "&Parent");
                Read(parent).Should().BeEmpty();
                Execute("ShowPair");
                var second = BarMenu(window, "&Win");
                Read(second, "&List").Should().Equal("_1 Kid", "_2 Second (checked)");
                Execute("FocusKid");
                var first = BarMenu(window, "&Win");
                first.Should().NotBeSameAs(second);
                Read(first, "&List").Should().Equal("_1 Kid (checked)", "_2 Second");

                if (hideActive)
                {
                    Execute("ShowSecond");
                    BarMenu(window, "&Win").Should().BeSameAs(second);
                    Execute("HideSecond");
                    BarMenu(window, "&Win").Should().BeSameAs(first);
                    Read(first, "&List").Should().Equal("_1 Kid (checked)");
                    Execute("ShowSecond");
                    BarMenu(window, "&Win").Should().BeSameAs(second);
                    Read(second, "&List").Should().Equal("_1 Kid", "_2 Second (checked)");
                }
                else
                {
                    Execute("CloseKid");
                    BarMenu(window, "&Win").Should().BeSameAs(second);
                    Read(second, "&List").Should().Equal("_1 Second (checked)");
                }

                Execute("CloseSecond");
                if (hideActive)
                {
                    BarMenu(window, "&Win").Should().BeSameAs(first);
                    Read(first, "&List").Should().Equal("_1 Kid (checked)");
                    Execute("CloseKid");
                }
                BarMenu(window, "&Parent").Should().BeSameAs(parent);
                Read(parent).Should().BeEmpty();

                void Execute(string name)
                {
                    window.ExecuteSub(name);
                    Dispatcher.UIThread.RunJobs();
                }
            });

        run.Errors.Should().BeEmpty();
    }

    private static string Menu(string caption, string children = "", bool windowList = false) => $"""
           Begin VB.Menu mnu{caption}
              Caption = "&{caption}"
              {(windowList ? "WindowList = -1" : "")}
        {children}
           End

        """;

    private static MenuItem BarMenu(VBFormRuntime window, string caption) =>
        Submenu(((DockPanel)window.Content!).Children.OfType<VBMenuBar>().Single(), caption);

    private static MenuItem Submenu(ItemsControl parent, string caption) =>
        parent.Items.OfType<MenuItem>().Single(item => Equals(item.Header, caption));

    private static void Open(MenuItem menu)
    {
        Click(menu);
        menu.IsSubMenuOpen.Should().BeTrue();
    }

    private static string[] Read(MenuItem menu, string? sub = null)
    {
        Open(menu);
        var target = sub is null ? menu : Submenu(menu, sub);
        if (sub is not null)
            Open(target);
        var items = VisibleItems(target);
        menu.Close();
        return items;
    }
}
