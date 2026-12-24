using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Simple;
using HexIDE.Addins;
using HexIDE.Automation;
using HexIDE.Conversations;
using HexIDE.Debugging;
using HexIDE.Desktop.Server;
using HexIDE.Forms.ViewModels;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Tests.Infrastructure;
using HexIDE.Tests.Projects;

namespace HexIDE.Tests.DebugAdapter;

/// <summary>
/// Guard rows for the Run menus' toolchain entries (#7638): each gives the same answer on main, before toolchains that share
/// a header got a suffix. A round of #7638 broke all four, so this class uses only what main has too, and runs there as it is.
/// </summary>
public class ToolchainMenuGuardTests : IdeCompositionTestBase
{
    private const string Acme = "Make and start with Compiler (from Acme)";
    private readonly DebugLaunchService launches = new(new ExternalDebugService(new ConversationLog()), null, null);
    private readonly RunChoiceStore choices = new();
    private readonly IProjectManager projects = Substitute.For<IProjectManager>();
    private readonly IProjectRunnerService runner = Substitute.For<IProjectRunnerService>();
    private readonly IVb6ToolchainService builder = Substitute.For<IVb6ToolchainService>();
    private readonly ILocalizationService strings = Substitute.For<ILocalizationService>();
    private readonly ContributedProjects contributed = new();
    private readonly StandInRunEngine engine = new() { StartFailure = new RunFailure("Stopped at the engine", null) };
    private readonly ProjectDefinition project = TestHelpers.CreateProject("Invoices");
    private readonly RunWithMenuViewModel menu;
    private readonly List<string> started = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ToolchainMenuGuardTests()
    {
        projects.StartupProject.Returns(project);
        strings.GetString("Str.Menu.Run").Returns("_Run");
        strings.GetString("Str.Menu.Run.StartWith").Returns("Start _Once With");
        strings.GetString("Str.Menu.Run.RunWith.Interpreter").Returns("In the IDE");
        strings.GetString("Str.Menu.Run.RunWith.Launch").Returns("{0} (from {1})");
        strings.GetString("Str.Menu.Run.RunWith.LaunchFromId").Returns("{0} (from {1}, {2})");
        strings.GetString("Str.Menu.Run.RunWith.Unavailable").Returns("{0} (not available)");
        strings.GetString("Str.Menu.Run.RunWith.MakeAndStart").Returns("Make and start with {0}");
        strings.GetString("Str.Menu.ToolchainSuffix").Returns("{0} ({1})");
        runner.When(service => service.StartMakeAndStart(Arg.Any<IProjectToolchain>(), project))
            .Do(call => started.Add("toolchain " + call.Arg<IProjectToolchain>().Id));
        runner.When(service => service.StartContributedLaunch(Arg.Any<ContributedDebugLaunch>(), project))
            .Do(call => started.Add("launch " + call.Arg<ContributedDebugLaunch>().Key));
        menu = new RunWithMenuViewModel(launches, choices, projects, runner, strings, contributed, builder, engine);
    }

    // The path run_project names starts the toolchain F5 is set to, though an add-in's launch declines the project when asked
    // a second time: asking again, to name the path, let that path reach the launch.
    [AvaloniaFact]
    public async Task Run_project_asks_a_launch_once_and_its_path_starts_the_chosen_toolchain()
    {
        var queries = 0;
        using var first = Toolchain("from Acme", "Compiler");
        using var second = Toolchain("second", "Compiler");
        using var launch = Launch("Make and start with Compiler", "a", _ => ++queries != 2);
        choices.SetMakeAndStart(project, TestMakers.BasicProvider.Id, "from Acme");
        var service = new ProjectRunnerService(Substitute.For<IEventBus>(), projects, strings, Substitute.For<IDebugController>(),
            Substitute.For<IBreakpointService>(), new WatchService(), new RunScope(), engine, contributed, builder,
            debugLaunches: launches, runChoices: choices, statusBar: Substitute.For<IStatusBarService>(),
            runnerQuestion: new RunnerQuestion(Substitute.For<IWindowManager>(), strings));
        var tools = NoRunEngineReplySteps.ToolsOver(Composition, service, projects, strings);

        await WithRunMenu(async () =>
        {
            var reply = await tools.RunProjectAsync(Ct);
            var asked = queries;
            var path = reply.Error!.Split('\'').Single(part => part.StartsWith("Run/Start Once With/", StringComparison.Ordinal));
            menu.Refresh();
            var start = await tools.InvokeMenuItemAsync(path, Ct);

            start.Success.Should().BeTrue(start.Error);
            started.Should().Equal("toolchain from Acme");
            asked.Should().Be(1);
        });
    }

    // Two launches share a header, and a toolchain's own caption reads as that header numbered: its path stays its own.
    [AvaloniaFact]
    public async Task Launches_that_share_a_header_do_not_take_a_toolchains_path()
    {
        using var a = Launch("Make and start with Compiler", "a");
        using var b = Launch("Make and start with Compiler", "b");
        using var toolchain = Toolchain("compiler", "Compiler (from Acme) 2");
        menu.Refresh();

        await WithRunMenu(async () =>
        {
            (await Invoke($"Start Once With/{Acme} 2")).Success.Should().BeTrue();
            (await Invoke("Start Once With/Make and start with Compiler (from Acme, a)")).Success.Should().BeTrue();
        });

        started.Should().Equal("toolchain compiler", "launch a/Make and start with Compiler");
    }

    [AvaloniaFact]
    public async Task A_toolchains_existing_suffix_keeps_its_path_when_a_launch_takes_a_long_name()
    {
        const string path = "Start Once With/Make and start with Compiler (from Acme, a)";
        using var first = Toolchain("from Acme, a", "Compiler");
        using var second = Toolchain("second", "Compiler");
        using var a = Launch("Make and start with Compiler", "a");
        menu.Refresh();

        await WithRunMenu(async () =>
        {
            (await Invoke(path)).Success.Should().BeTrue();
            started.Should().Equal("toolchain from Acme, a");

            using var b = Launch("Make and start with Compiler", "b");
            menu.Refresh();

            (await Invoke(path)).Success.Should().BeTrue();
            started.Should().Equal("toolchain from Acme, a", "toolchain from Acme, a");
            (await Invoke(path + " 2")).Success.Should().BeTrue();
            started.Should().Equal("toolchain from Acme, a", "toolchain from Acme, a", "launch a/Make and start with Compiler");
        });
    }

    [AvaloniaFact]
    public async Task A_toolchains_suffix_cannot_take_the_short_path_vacated_by_two_launches()
    {
        const string path = "Start Once With/" + Acme;
        using var first = Toolchain("from Acme", "Compiler");
        using var second = Toolchain("second", "Compiler");
        using var a = Launch("Make and start with Compiler", "a");
        menu.Refresh();

        await WithRunMenu(async () =>
        {
            (await Invoke(path)).Success.Should().BeTrue();
            started.Should().Equal("launch a/Make and start with Compiler");
            started.Clear();

            using var b = Launch("Make and start with Compiler", "b");
            menu.Refresh();

            var reply = await Invoke(path);
            started.Should().BeEmpty();
            reply.Success.Should().BeFalse();
        });
    }

    [AvaloniaTheory]
    [InlineData("_Compiler", "Compiler")]
    [InlineData("_Compiler", "_Compiler")]
    [InlineData("Compiler...", "Compiler...")]
    [InlineData("Compiler...", "Compiler")]
    public async Task Toolchain_paths_accept_the_displayed_header_the_written_header_and_omitted_ellipsis(string caption, string segment)
    {
        using var toolchain = Toolchain("compiler", caption);
        menu.Refresh();

        await WithRunMenu(async () =>
        {
            var reply = await Invoke("Start Once With/Make and start with " + segment);
            reply.Success.Should().BeTrue(reply.Error);
        });

        started.Should().Equal("toolchain compiler");
    }

    // F5's choice isn't installed. The path its checked, disabled entry shows doesn't reach another toolchain and make it F5's.
    [AvaloniaFact]
    public async Task The_unavailable_F5_choices_path_does_not_choose_another_toolchain()
    {
        using var first = Toolchain("first", "Compiler");
        using var second = Toolchain("second", "Compiler", ToolchainAvailability.NotInstalled);
        using var third = Toolchain("third", "Compiler (second) (not available)");
        choices.SetMakeAndStart(project, TestMakers.BasicProvider.Id, "second");
        menu.Refresh();
        var chosen = menu.Choices.Single(item => item.IsChecked);

        await WithRunMenu(async () =>
            (await Invoke("F5 Runs/" + MenuPath.StripAccessKey(chosen.Header))).Success.Should().BeFalse());

        chosen.Header.Should().Be("Compiler (not available)");
        choices.GetMakeAndStart(project)!.Value.Toolchain.Should().Be("second");
    }

    // A toolchain whose id holds a slash is chosen for F5 by the path its entry shows.
    [AvaloniaFact]
    public async Task A_toolchain_with_a_slash_in_its_id_is_chosen_by_its_displayed_path_under_F5_Runs()
    {
        using var first = Toolchain("cc/x64", "Compiler");
        using var second = Toolchain("second", "Compiler", ToolchainAvailability.NotInstalled);
        choices.SetMakeAndStart(project, TestMakers.BasicProvider.Id, "second");
        menu.Refresh();
        var installed = menu.Choices.Single(item => item.Header != "In the IDE" && item.Command.CanExecute(null));

        await WithRunMenu(async () =>
        {
            var reply = await Invoke("F5 Runs/" + MenuPath.StripAccessKey(installed.Header));
            reply.Success.Should().BeTrue(reply.Error);
        });

        choices.GetMakeAndStart(project)!.Value.Toolchain.Should().Be("cc/x64");
    }

    // Which launch each path starts, not only what the paths are called.
    [AvaloniaFact]
    public async Task Each_launchs_path_starts_that_launch()
    {
        using var debug = Launch("Debug", "a");
        using var profile = Launch("Profile", "b");
        menu.Refresh();

        await WithRunMenu(async () =>
        {
            foreach (var start in menu.Starts.ToArray())
                (await Invoke("Start Once With/" + MenuPath.StripAccessKey(start.Header))).Success.Should().BeTrue();
        });

        started.Should().Equal("launch a/Debug", "launch b/Profile");
    }

    [AvaloniaFact]
    public async Task A_path_for_a_launch_that_declines_the_project_cannot_start_a_different_launch()
    {
        using var first = Launch("Debug", "a_b", _ => false);
        using var second = Launch("Debug", "ab");
        menu.Refresh();

        await WithRunMenu(async () =>
        {
            var reply = await Invoke("Start Once With/Debug (from Acme, a_b)");
            started.Should().BeEmpty();
            reply.Success.Should().BeFalse();
        });
    }

    [AvaloniaTheory]
    [InlineData("a_b", "a__b", "a_b/Debug")]
    [InlineData("a__b", "a____b", "a__b/Debug")]
    [InlineData("a/b", "a/b", "a%2Fb/Debug")]
    public async Task A_launch_id_with_underscores_or_a_slash_is_literal_in_its_menu_path(string id, string writtenId, string key)
    {
        using var first = Launch("Debug", id);
        using var second = Launch("Debug", "ab");
        menu.Refresh();

        menu.Starts.Select(item => item.Header).Should().Equal($"Debug (from Acme, {writtenId})", "Debug (from Acme, ab)");
        await WithRunMenu(async () =>
        {
            (await Invoke($"Start Once With/Debug (from Acme, {id})")).Success.Should().BeTrue();
            (await Invoke("Start Once With/Debug (from Acme, ab)")).Success.Should().BeTrue();
            (await Invoke($"Start Once With/Debug (from Acme, {writtenId})")).Success.Should().BeTrue();
        });
        started.Should().Equal($"launch {key}", "launch ab/Debug", $"launch {key}");
    }

    // The short path reached only the first launch on main (https://github.com/hexide-io/HexIDE/issues/7720).
    [AvaloniaFact]
    public async Task Shared_launch_names_are_distinct_in_both_Run_menus_and_the_F5_question()
    {
        using var first = Launch("Make and start with Compiler", "acme/a_id");
        using var second = Launch("Make and start with Compiler", "acme.b");
        var windows = Substitute.For<IWindowManager>();
        string[]? asked = null;
        windows.ShowDialog(Arg.Any<IDialog>()).Returns(call =>
        {
            asked = ((ChooseRunnerViewModel)call.Arg<IDialog>()).Runners.Select(item => item.Header).ToArray();
            return Task.FromResult(false);
        });
        var service = new ProjectRunnerService(Substitute.For<IEventBus>(), projects, strings, Substitute.For<IDebugController>(),
            Substitute.For<IBreakpointService>(), new WatchService(), new RunScope(), engine, contributed, builder,
            debugLaunches: launches, runChoices: choices, runnerQuestion: new RunnerQuestion(windows, strings));
        string[] names = ["Make and start with Compiler (from Acme, acme/a_id)", "Make and start with Compiler (from Acme, acme.b)"];

        menu.Refresh();
        service.StartDefaultProject();

        menu.Starts.Select(item => MenuPath.StripAccessKey(item.Header)).Should().Equal(names);
        menu.Choices.Select(item => MenuPath.StripAccessKey(item.Header)).Should().Equal(["In the IDE", .. names]);
        asked.Should().Equal(["In the IDE", .. names]);
        await WithRunMenu(async () =>
        {
            (await Invoke("Start Once With/" + Acme)).Success.Should().BeFalse();
            foreach (var (name, launch) in names.Zip(launches.Launches))
            {
                (await Invoke("Start Once With/" + name)).Success.Should().BeTrue();
                (await Invoke("F5 Runs/" + name)).Success.Should().BeTrue();
                choices.Get(project).Should().Be(launch.Key);
            }
        });
        started.Should().Equal("launch acme%2Fa_id/Make and start with Compiler", "launch acme.b/Make and start with Compiler");
    }

    [AvaloniaFact]
    public async Task A_launch_keeps_its_long_name_when_the_other_launch_declines_the_project()
    {
        var claims = true;
        using var first = Launch("Make and start with Compiler", "a");
        using var second = Launch("Make and start with Compiler", "b", _ => claims);
        menu.Refresh();
        menu.Starts.Should().HaveCount(2);
        claims = false;

        menu.Refresh();

        menu.Starts.Select(item => item.Header).Should().Equal("Make and start with Compiler (from Acme, a)");
        menu.Choices.Select(item => item.Header).Should().Equal("In the IDE", "Make and start with Compiler (from Acme, a)");
    }

    [AvaloniaFact]
    public void A_launch_suffix_skips_a_third_launch_and_a_toolchains_existing_headers()
    {
        using var first = Launch("Make and start with Compiler", "a) (from Tools");
        using var second = Launch("Make and start with Compiler", "b");
        using var third = launches.Register(new AddinDebugLaunch("Make and start with Compiler (from Acme, a)")
        {
            CreateConfigurationAsync = (_, _) => throw new InvalidOperationException("not started in this test"),
        }, "c", "Tools");
        using var toolchain = Toolchain("compiler", "Compiler (from Acme, a) (from Tools) 2");

        menu.Refresh();

        menu.Starts.Select(item => item.Header).Should().Equal("Make and start with Compiler (from Acme, a) (from Tools) 3",
            "Make and start with Compiler (from Acme, b)", "Make and start with Compiler (from Acme, a) (from Tools)",
            "Make and start with Compiler (from Acme, a) (from Tools) 2");
    }

    [AvaloniaFact]
    public void Launch_suffixes_keep_clear_of_the_IDE_and_unavailable_choices_in_registration_order()
    {
        strings.GetString("Str.Menu.Run.RunWith.Interpreter").Returns("Debug (from Acme, a)");
        using var first = Launch("DEBUG", "a");
        using var second = Launch("Debug", "a");
        using var third = Launch("Debug", "(not available");

        menu.Refresh();

        menu.Choices.Select(item => item.Header).Should().Equal("Debug (from Acme, a)", "DEBUG (from Acme, a) 2",
            "Debug (from Acme, a) 3", "Debug (from Acme, (not available) 2");
    }

    [AvaloniaTheory]
    [InlineData("Debug", "DEBUG", "Debug", "DEBUG")]
    [InlineData("De_bug", "Debug", "Debug", "Debug")]
    [InlineData("Debug__now", "Debug___now", "Debug_now", "Debug_now")]
    public async Task Launch_names_use_the_menus_case_and_access_key_comparison(string first, string second, string shownFirst, string shownSecond)
    {
        using var a = Launch(first, "a");
        using var b = Launch(second, "b");
        menu.Refresh();

        await WithRunMenu(async () =>
        {
            (await Invoke($"Start Once With/{shownFirst} (from Acme, a)")).Success.Should().BeTrue();
            (await Invoke($"Start Once With/{shownSecond} (from Acme, b)")).Success.Should().BeTrue();
        });
        started.Should().Equal($"launch a/{first}", $"launch b/{second}");
    }

    [AvaloniaFact]
    public async Task A_single_toolchain_sharing_a_launch_header_gets_its_own_path()
    {
        using var toolchain = Toolchain("compiler", "Compiler (from Acme)");
        using var launch = Launch("Make and start with Compiler", "a");
        menu.Refresh();
        string[] names = [Acme, Acme + " (compiler)"];

        menu.Starts.Select(item => item.Header).Should().Equal(names);
        menu.Choices.Select(item => item.Header).Should().Equal(["In the IDE", .. names]);
        await WithRunMenu(async () =>
        {
            foreach (var name in names)
                (await Invoke("Start Once With/" + name)).Success.Should().BeTrue();
        });
        started.Should().Equal("launch a/Make and start with Compiler", "toolchain compiler");
    }

    private IDisposable Toolchain(string id, string caption, ToolchainAvailability availability = ToolchainAvailability.Installed)
    {
        var key = "Str.MakeProject." + id;
        strings.GetString(key).Returns(caption);
        var owner = TestMakers.BasicProvider;
        var toolchain = Substitute.For<IProjectToolchain>();
        toolchain.Id.Returns(id);
        toolchain.CaptionKey.Returns(key);
        toolchain.BuildInput.Returns(ToolchainBuildInput.ProjectInPlace);
        toolchain.CanStartWhatItMade.Returns(true);
        toolchain.Availability.Returns(availability);
        return contributed.Toolchains.Register(toolchain, Vb6ProjectType.Id, owner, owner.Id);
    }

    private IDisposable Launch(string title, string addin, Func<AddinProjectInfo, bool>? claims = null) =>
        launches.Register(new AddinDebugLaunch(title)
        {
            Claims = claims ?? (_ => true),
            CreateConfigurationAsync = (_, _) => throw new InvalidOperationException("not started in this test"),
        }, addin, "Acme");

    private static Task<MutateResult> Invoke(string path) => new HexIdeTools(null!).InvokeMenuItemAsync("Run/" + path, Ct);

    private async Task WithRunMenu(Func<Task> use)
    {
        var run = new MenuItem
        {
            Header = "_Run",
            Items =
            {
                new MenuItem { Header = "Start _Once With", ItemsSource = menu.Starts },
                new MenuItem { Header = "F5 R_uns", ItemsSource = menu.Choices },
            },
        };
        var window = new Window { Content = new Menu { Items = { run } } };
        var app = Application.Current!;
        var theme = new SimpleTheme();
        var lifetime = Substitute.For<IClassicDesktopStyleApplicationLifetime>();
        lifetime.MainWindow.Returns(window);
        var field = typeof(Application).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(candidate => candidate.FieldType == typeof(IApplicationLifetime));
        var previous = field.GetValue(app);
        field.SetValue(app, lifetime);
        app.Styles.Add(theme);
        try
        {
            window.Show();
            await use();
        }
        finally
        {
            window.Close();
            app.Styles.Remove(theme);
            field.SetValue(app, previous);
        }
    }
}
