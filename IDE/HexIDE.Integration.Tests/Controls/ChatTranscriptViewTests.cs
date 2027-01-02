using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Addins;
using HexIDE.AIChat.Views;
using HexIDE.Localization;

namespace HexIDE.Integration.Tests.Controls;

public sealed class ChatTranscriptViewTests : IDisposable
{
    private readonly string settingsDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    private readonly IHexIdeHost host = Substitute.For<IHexIdeHost>();
    private Window window = null!;
    private ChatViewModel chat = null!;
    private ScrollViewer scroller = null!;

    [AvaloniaTheory]
    [InlineData("growth")]
    [InlineData("resume")]
    [InlineData("finish")]
    public void The_tail_follows_after_layout(string change)
    {
        Show(height: 185);
        var reply = StreamingReply();
        Deliver(() => reply.AppendContent(Lines(40)));
        if (change == "resume")
        {
            Wheel(100);
            scroller.Offset.Y.Should().Be(0);
            Deliver(() => reply.AppendContent(Lines(10)));
            scroller.Offset.Y.Should().Be(0);
            Wheel(-100);
            AtEnd();
        }
        else if (change == "finish")
        {
            Deliver(() => reply.AppendContent("\n```vb\nOption Explicit\n```"));
            Wheel(-100);
        }

        var extent = scroller.Extent.Height;
        if (change == "finish")
            Deliver(() => reply.IsStreaming = false);
        else
            Deliver(() => reply.AppendContent(Lines(10)));
        scroller.Extent.Height.Should().NotBe(extent);
        AtEnd();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_chat_question_respects_the_reading_position(bool scrolledUp)
    {
        Show(height: 185);
        var reply = StreamingReply();
        Deliver(() => reply.AppendContent(Lines(40)));
        Wheel(-100);
        AtEnd();
        if (scrolledUp)
            Wheel(3);
        var reading = scroller.Offset.Y;
        var extent = scroller.Extent.Height;

        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", "Allow this edit?", isApproval: true)));

        scroller.Extent.Height.Should().BeGreaterThan(extent);
        if (scrolledUp)
            scroller.Offset.Y.Should().Be(reading);
        else
            AtEnd();
    }

    [AvaloniaFact]
    public async Task Adding_the_sent_message_brings_the_pane_back_to_the_end()
    {
        using var endpoint = new TcpListener(IPAddress.Loopback, 0);
        endpoint.Start();
        var address = (IPEndPoint)endpoint.LocalEndpoint;
        Directory.CreateDirectory(settingsDir);
        File.WriteAllText(Path.Combine(settingsDir, "chat-settings.json"),
            $$"""{"baseUrl":"http://127.0.0.1:{{address.Port}}/v1"}""");
        Show(height: 185);
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", Lines(40))));
        Wheel(-100);
        Wheel(3);
        var reading = scroller.Offset.Y;

        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        chat.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatViewModel.IsResponding) && !chat.IsResponding)
                stopped.TrySetResult();
        };
        try
        {
            var input = window.GetVisualDescendants().OfType<TextBox>().Single();
            input.Focus().Should().BeTrue();
            window.KeyTextInput("Next question");
            Press(Key.Enter, PhysicalKey.Enter);
            chat.Messages.Should().Contain(m => m.IsUser && m.RawContent == "Next question");
            scroller.Offset.Y.Should().BeGreaterThan(reading);
            AtEnd();
        }
        finally
        {
            if (chat.IsResponding)
            {
                chat.Stop();
                await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
        }
    }

    [AvaloniaTheory]
    [InlineData("user")]
    [InlineData("streaming")]
    [InlineData("finished")]
    [InlineData("code")]
    public async Task Mouse_selection_copies_via_the_platform_shortcut_and_context_menu(string kind)
    {
        Show();
        const string words = "Please select these words";
        if (kind == "streaming")
            Deliver(() => StreamingReply().AppendContent(words));
        else
            Deliver(() => chat.Messages.Add(new ChatMessageViewModel(kind == "user" ? "user" : "assistant",
                kind switch
                {
                    "code" => "```text\n" + words + "\n```",
                    "finished" => "Please **select** these words",
                    _ => words
                })));

        var block = VisibleText().OfType<SelectableTextBlock>().Single(b => Displayed(b) == words);
        var from = TextPosition(block, 7, 0.1);
        var to = TextPosition(block, 12, 0.9);
        await WaitForHit(block, from);
        await WaitForHit(block, to);
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        window.MouseUp(to, MouseButton.Left);
        block.SelectedText.Should().Be("select");

        var copy = Application.Current!.PlatformSettings!.HotkeyConfiguration.Copy[0];
        window.KeyPress(copy.Key, (RawInputModifiers)copy.KeyModifiers, PhysicalKey.C, "c");
        var clipboard = window.Clipboard!;
        (await clipboard.TryGetTextAsync()).Should().Be("select");

        await clipboard.ClearAsync();
        var menu = OpenMenu(block, TextPosition(block, 9, 0.5));
        var copyItem = menu.Items.OfType<MenuItem>().Single(item => item.Header is "_Copy" or "Copy");
        copyItem.IsEnabled.Should().BeTrue();
        copyItem.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        (await clipboard.TryGetTextAsync()).Should().Be("select");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_context_menu_copies_the_reply_as_received(bool streaming)
    {
        Show();
        const string raw = "**A reply**\r\n\r\n```vb\r\nOption Explicit\r\n\r\n```";
        if (streaming)
            Deliver(() => StreamingReply().AppendContent(raw));
        else
            Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", raw)));

        var block = VisibleText().First(b => Displayed(b).Contains("A reply", StringComparison.Ordinal));
        var menu = OpenMenu(block, TextPosition(block, 1, 0.5));
        menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Copy whole reply"))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        (await window.Clipboard!.TryGetTextAsync()).Should().Be(raw);
    }

    [AvaloniaTheory]
    [InlineData("\n", "Option Explicit\n")]
    [InlineData("\r\n", "Option Explicit \t\r\n\r\n")]
    public async Task Tab_reaches_Copy_and_Apply_and_both_use_the_same_code(string lineBreak, string code)
    {
        var editor = host.Editor;
        var document = new AddinDocument("Module1", "Module1.bas", "old", AddinDocumentKind.Module);
        editor.GetActiveDocument().Returns(document);
        editor.TryGetDocument("Module1", null).Returns(new AddinDocumentResult(document));
        var applied = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        editor.TrySetContent("Module1", Arg.Any<string>(), Arg.Is<string?>(project => project == null)).Returns(call =>
        {
            applied.TrySetResult(call.ArgAt<string>(1));
            return Task.FromResult(new AddinEditResult(true));
        });
        Show();
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", "```vb" + lineBreak + code + lineBreak + "```")));
        var block = VisibleText().OfType<SelectableTextBlock>().Single(b => Displayed(b) == code);
        block.Focus().Should().BeTrue();

        Press(Key.Tab, PhysicalKey.Tab);
        FocusedButton().Content.Should().Be("Copy");
        Press(Key.Space, PhysicalKey.Space);
        (await window.Clipboard!.TryGetTextAsync()).Should().Be(code);

        Press(Key.Tab, PhysicalKey.Tab);
        FocusedButton().Content.Should().Be("Apply");
        Press(Key.Space, PhysicalKey.Space);
        var approval = chat.Messages.Single(m => m.IsApproval);
        approval.Approve();
        (await applied.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).Should().Be(code);
    }

    [AvaloniaFact]
    public void Markdown_is_rendered_only_when_the_reply_finishes()
    {
        Show();
        var reply = StreamingReply();
        const string raw = "# Heading\n\n**bold** and __strong__, *italic* and _slant_, with `code` and ***both***.";
        Deliver(() => reply.AppendContent(raw));
        Displayed(VisibleText().Single()).Should().Be(raw);
        Deliver(() => reply.IsStreaming = false);

        var text = VisibleText();
        text.Select(Displayed).Should().Equal("Heading", "bold and strong, italic and slant, with code and both.");
        text[0].FontWeight.Should().Be(FontWeight.Bold);
        var runs = text[1].Inlines!.OfType<Run>().ToArray();
        foreach (var word in new[] { "bold", "strong" })
            runs.Single(run => run.Text == word).FontWeight.Should().Be(FontWeight.Bold);
        foreach (var word in new[] { "italic", "slant" })
            runs.Single(run => run.Text == word).FontStyle.Should().Be(FontStyle.Italic);
        runs.Single(run => run.Text == "code").FontFamily.Should().NotBe(text[1].FontFamily);
        var both = runs.Single(run => run.Text == "both");
        both.FontWeight.Should().Be(FontWeight.Bold);
        both.FontStyle.Should().Be(FontStyle.Italic);
    }

    [AvaloniaFact]
    public void Lists_follow_their_indent_and_a_thematic_break_draws_a_rule()
    {
        Show();
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", "- one\n  * two\n    + three\n  12. four\n---")));
        var rows = VisibleText();
        rows.Select(Displayed).Should().Equal("• one", "• two", "• three", "12. four");
        rows[0].Margin.Left.Should().BeLessThan(rows[1].Margin.Left);
        rows[1].Margin.Left.Should().BeLessThan(rows[2].Margin.Left);
        rows[3].Margin.Left.Should().Be(rows[1].Margin.Left);
        scroller.GetVisualDescendants().OfType<Border>().Should().Contain(b => b.Height == 1 && b.Bounds.Width > 0);
    }

    [AvaloniaFact]
    public async Task A_standalone_rule_can_be_copied_as_the_original_reply()
    {
        Show();
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", "---")));
        var rule = scroller.GetVisualDescendants().OfType<Border>().Single(b => b.Height == 1);
        var point = rule.TranslatePoint(new Point(rule.Bounds.Width / 2, rule.Bounds.Height / 2), window)!.Value;
        await WaitForHit(rule, point);
        var menu = OpenMenu(rule, point);
        menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Copy whole reply"))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        (await window.Clipboard!.TryGetTextAsync()).Should().Be("---");
    }

    [AvaloniaTheory]
    [InlineData("| **one** | two |\n| --- | --- |\n| three | four |")]
    [InlineData("**one** | two\n--- | ---\nthree | four")]
    [InlineData("> **quoted**\n> next line")]
    [InlineData("<b>**literal**</b>")]
    [InlineData("<div>\n**literal**\n</div>")]
    [InlineData("cmd_Add_Click, cmd*Add*Click, 2 * 3 * 4 and *unfinished")]
    [InlineData("![**alt**](https://example.invalid/image.png)")]
    public void Unsupported_markup_and_non_delimiters_stay_literal(string raw)
    {
        Show();
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", raw)));
        VisibleText().Select(Displayed).Should().Equal(raw);
    }

    [AvaloniaFact]
    public void Links_display_the_full_address_without_creating_a_link_or_image()
    {
        Show();
        const string address = "https://example.invalid/a_(b)?x=one&y=two";
        const string picture = "![alt](https://example.invalid/image.png)";
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", $"[details]({address}) {picture}")));
        var text = VisibleText().Single();
        Displayed(text).Should().Be($"details ({address}) {picture}");
        text.Inlines!.Should().OnlyContain(inline => inline is Run);
        scroller.GetVisualDescendants().Should().NotContain(v => v is HyperlinkButton || v is Image);
    }

    [AvaloniaFact]
    public void User_messages_keep_line_breaks_and_markdown_as_typed()
    {
        Show();
        const string raw = "# My text\r\n\r\n```\r\n**Example**\r\n```";
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("user", raw)));
        VisibleText().Select(Displayed).Should().Equal(raw);
    }

    [AvaloniaFact]
    public void Ten_thousand_marks_render_literally_with_under_a_second_of_cpu_time()
    {
        Show();
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", "Warm up **the renderer**.")));
        var raw = new string('*', 10000);
        using var process = Process.GetCurrentProcess();
        var cpuStart = process.TotalProcessorTime;
        var elapsed = Stopwatch.StartNew();
        Deliver(() => chat.Messages.Add(new ChatMessageViewModel("assistant", raw)));
        var cpu = process.TotalProcessorTime - cpuStart;
        Console.WriteLine($"Rendered 10,000 marks in {elapsed.Elapsed.TotalMilliseconds:F0} ms elapsed, {cpu.TotalMilliseconds:F0} ms CPU.");
        cpu.Should().BeLessThan(TimeSpan.FromSeconds(1));
        Displayed(VisibleText()[^1]).Should().Be(raw);
    }

    private void Show(double height = 450)
    {
        new LocalizationService().Apply("en");
        var view = new ChatView(host, settingsDir);
        window = new Window { Width = 420, Height = height, Content = view };
        window.SetRenderScaling(1.5);
        chat = (ChatViewModel)view.DataContext!;
        window.Show();
        scroller = view.FindControl<ScrollViewer>("Scroller")!;
        Dispatcher.UIThread.RunJobs();
    }

    private ChatMessageViewModel StreamingReply()
    {
        var reply = new ChatMessageViewModel("assistant") { IsStreaming = true };
        chat.Messages.Add(reply);
        return reply;
    }

    private static string Lines(int count) => string.Concat(Enumerable.Repeat("A line of the reply\n", count));

    private static void Deliver(Action update)
    {
        Dispatcher.UIThread.Post(update);
        Dispatcher.UIThread.RunJobs();
    }

    private void Wheel(int notches)
    {
        window.MouseWheel(new Point(80, 85), new Vector(0, notches));
        Dispatcher.UIThread.RunJobs();
    }

    private void AtEnd()
    {
        scroller.Extent.Height.Should().BeGreaterThan(scroller.Viewport.Height);
        scroller.Offset.Y.Should().BeApproximately(scroller.Extent.Height - scroller.Viewport.Height, 1);
    }

    private TextBlock[] VisibleText() => scroller.GetVisualDescendants().OfType<TextBlock>()
        .Where(b => b.IsEffectivelyVisible && Displayed(b).Length != 0).ToArray();

    private static string Displayed(TextBlock text) => text.Text ?? text.Inlines?.Text ?? string.Empty;

    private Point TextPosition(TextBlock block, int index, double fraction)
    {
        var box = block.TextLayout.HitTestTextPosition(index);
        return block.TranslatePoint(new Point(box.X + box.Width * fraction, box.Center.Y), window)!.Value;
    }

    private async Task WaitForHit(Control target, Point point)
    {
        // Headless layout can finish before the compositor has the bounds used to hit-test pointer input.
        for (var i = 0; i < 30 && !ReferenceEquals(window.InputHitTest(point), target); i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
        ReferenceEquals(window.InputHitTest(point), target).Should().BeTrue("the rendered control is ready for pointer input");
    }

    private ContextMenu OpenMenu(Control block, Point point)
    {
        window.MouseDown(point, MouseButton.Right);
        window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        block.ContextMenu.Should().NotBeNull();
        block.ContextMenu!.IsOpen.Should().BeTrue();
        return block.ContextMenu;
    }

    private void Press(Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
    }

    private Button FocusedButton() => window.FocusManager!.GetFocusedElement().Should().BeAssignableTo<Button>().Subject;

    public void Dispose()
    {
        window?.Close();
        if (Directory.Exists(settingsDir)) Directory.Delete(settingsDir, true);
    }
}
