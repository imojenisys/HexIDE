// SPDX-License-Identifier: MIT
// Copyright (C) 2027 The HexIDE Authors

using System.Text.Json;

namespace HexIDE.VbLspServer.Tests;

public partial class TraceWireTests
{
    private const string HeldEdit = "Sub HeldEdit()\n    @@\nEnd Sub\n";
    private const string LastEdit = "Sub LastEdit()\nEnd Sub\n";

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_burst_only_reads_and_publishes_the_last_queued_text(bool repeatLastText, bool completionAtEachLetter)
    {
        var store = new GatedDocumentStore(HeldEdit);
        await using var h = await StartAsync("messages", store);
        await OpenAndSettleAsync(h, Uri, CleanDoc);
        await h.NextTraceAsync();

        try
        {
            await ChangeAsync(h, 2, HeldEdit);
            await store.Entered.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            for (var version = 3; version <= 78; version++)
            {
                await ChangeAsync(h, version, version == 78 || (repeatLastText && version == 77)
                    ? LastEdit : $"Sub Partial{version}()\n    @@\nEnd Sub\n");
                if (completionAtEachLetter)
                    await ReadLoopBarrierAsync(h);
            }
            await ReadLoopBarrierAsync(h);
        }
        finally { store.Release.TrySetResult(); }

        (await SymbolsAsync(h)).Should().Equal("LastEdit");
        store.Reads.Should().Equal(CleanDoc, HeldEdit, LastEdit);
        store.SymbolsBeforeLastEdit.Should().Equal("DoWork", "Other");
        var publish = h.DrainDiagnostics().Should().ContainSingle().Subject;
        publish.GetProperty("version").GetInt32().Should().Be(78);
        publish.GetProperty("diagnostics").GetArrayLength().Should().Be(0);
        h.DrainTrace().Should().ContainSingle().Which.GetProperty("message").GetString().Should().Contain("1 symbol");
    }

    [Fact]
    public async Task Requests_between_changes_read_the_preceding_text_and_its_symbols()
    {
        const string middle = "sub Middle()\nx = 1\nend sub\n";
        var store = new GatedDocumentStore(HeldEdit);
        await using var h = await StartAsync("off", store);
        await OpenAndSettleAsync(h, Uri, CleanDoc);
        Task<JsonElement> formatting;
        Task<IEnumerable<string?>> symbols;

        try
        {
            await ChangeAsync(h, 2, HeldEdit);
            await store.Entered.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            await ChangeAsync(h, 3, BrokenDoc);
            await ChangeAsync(h, 4, middle);
            formatting = h.Rpc.InvokeWithParameterObjectAsync<JsonElement>("textDocument/formatting",
                new { textDocument = new { uri = Uri }, options = new { tabSize = 4, insertSpaces = true } },
                cancellationToken: TestContext.Current.CancellationToken);
            symbols = SymbolsAsync(h);
            await ChangeAsync(h, 5, LastEdit);
            await ReadLoopBarrierAsync(h);
        }
        finally { store.Release.TrySetResult(); }

        var edits = await formatting.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        edits.EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("newText").GetString().Should().Contain("Sub Middle()").And.Contain("x = 1");
        (await symbols).Should().Equal("Middle");
        (await SymbolsAsync(h)).Should().Equal("LastEdit");
        store.Reads.Should().Equal(CleanDoc, HeldEdit, middle, LastEdit);
        h.DrainDiagnostics().Should().ContainSingle().Which.GetProperty("version").GetInt32().Should().Be(5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Close_clears_diagnostics_in_a_burst_and_reopen_can_start_at_version_one(bool reopen)
    {
        var store = new GatedDocumentStore(HeldEdit);
        await using var h = await StartAsync("off", store);
        await OpenAndSettleAsync(h, Uri, BrokenDoc);

        try
        {
            await ChangeAsync(h, 2, HeldEdit);
            await store.Entered.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            await ChangeAsync(h, 3, BrokenDoc);
            await h.Rpc.NotifyWithParameterObjectAsync("textDocument/didClose", new { textDocument = new { uri = Uri } });
            if (reopen)
                await OpenForSyncAsync(h, Uri, LastEdit);
            await ReadLoopBarrierAsync(h);
        }
        finally { store.Release.TrySetResult(); }

        (await SymbolsAsync(h)).Should().Equal(reopen ? ["LastEdit"] : Array.Empty<string>());
        var publishes = h.DrainDiagnostics();
        publishes.Should().HaveCount(reopen ? 2 : 1);
        publishes[0].GetProperty("diagnostics").GetArrayLength().Should().Be(0);
        publishes[0].TryGetProperty("version", out _).Should().BeFalse();
        if (reopen)
            publishes[1].GetProperty("version").GetInt32().Should().Be(1);
        store.Reads.Should().Equal(reopen ? [BrokenDoc, HeldEdit, LastEdit] : new[] { BrokenDoc, HeldEdit });
    }

    [Fact]
    public async Task A_queued_open_can_be_skipped_and_each_document_publishes_its_own_latest_text()
    {
        const string second = "vb6://module/Second";
        var store = new GatedDocumentStore(HeldEdit);
        await using var h = await StartAsync("off", store);

        try
        {
            await OpenForSyncAsync(h, Uri, HeldEdit);
            await store.Entered.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            await OpenForSyncAsync(h, second, BrokenDoc);
            await h.Rpc.NotifyWithParameterObjectAsync("textDocument/didChange", new
            {
                textDocument = new { uri = second, version = 2 },
                contentChanges = new[] { new { text = CleanDoc } },
            });
            await ChangeAsync(h, 2, LastEdit);
            await ReadLoopBarrierAsync(h);
        }
        finally { store.Release.TrySetResult(); }

        (await SymbolsAsync(h)).Should().Equal("LastEdit");
        store.Reads.Should().Equal(HeldEdit, CleanDoc, LastEdit);
        h.DrainDiagnostics().Select(p => (p.GetProperty("uri").GetString(), p.GetProperty("version").GetInt32()))
            .Should().Equal((second, 2), (Uri, 2));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(6)]
    public async Task A_single_change_publishes_without_another_message(int? version)
    {
        var store = new GatedDocumentStore(HeldEdit);
        await using var h = await StartAsync("off", store);
        await OpenAndSettleAsync(h, Uri, CleanDoc);
        object document = version is { } number ? new { uri = Uri, version = number } : new { uri = Uri };
        await h.Rpc.NotifyWithParameterObjectAsync("textDocument/didChange", new
        {
            textDocument = document,
            contentChanges = new[] { new { text = BrokenDoc } },
        });

        var publish = await h.NextDiagnosticsAsync();
        publish.GetProperty("diagnostics").GetArrayLength().Should().BeGreaterThan(0);
        publish.TryGetProperty("version", out var actual).Should().Be(version.HasValue);
        if (version.HasValue)
            actual.GetInt32().Should().Be(version.Value);
        store.Reads.Should().Equal(CleanDoc, BrokenDoc);
    }

    [Fact]
    public async Task A_pending_revision_keeps_the_version_of_cached_diagnostics_until_its_parse_finishes()
    {
        var store = new HeldStore(LastEdit);
        await using var h = await StartAsync("off", store);
        await OpenForSyncAsync(h, Uri, BrokenDoc);
        var prior = await h.NextDiagnosticsAsync();
        prior.GetProperty("diagnostics").GetArrayLength().Should().BeGreaterThan(0);

        try
        {
            await ChangeAsync(h, 6, LastEdit);
            var pending = await h.NextDiagnosticsAsync();
            pending.GetProperty("diagnostics").GetRawText().Should().Be(prior.GetProperty("diagnostics").GetRawText());
            pending.GetProperty("version").GetInt32().Should().Be(1);
        }
        finally { store.Release(); }

        var finished = await h.NextDiagnosticsAsync();
        finished.GetProperty("version").GetInt32().Should().Be(6);
        finished.GetProperty("diagnostics").GetArrayLength().Should().Be(0);
        (await SymbolsAsync(h)).Should().Equal("LastEdit");
    }

    [Fact]
    public async Task A_ranged_change_still_evicts_and_clears_diagnostics_with_a_replacement_waiting()
    {
        var store = new GatedDocumentStore(HeldEdit);
        await using var h = await StartAsync("off", store);
        await OpenAndSettleAsync(h, Uri, BrokenDoc);
        Task<IEnumerable<string?>> symbols;

        try
        {
            await ChangeAsync(h, 2, HeldEdit);
            await store.Entered.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            await h.Rpc.NotifyWithParameterObjectAsync("textDocument/didChange", new
            {
                textDocument = new { uri = Uri, version = 3 },
                contentChanges = new[] { new { range = new { }, text = "fragment" } },
            });
            symbols = SymbolsAsync(h);
            await ChangeAsync(h, 4, LastEdit);
            await ReadLoopBarrierAsync(h);
        }
        finally { store.Release.TrySetResult(); }

        (await symbols).Should().BeEmpty();
        (await SymbolsAsync(h)).Should().Equal("LastEdit");
        var publishes = h.DrainDiagnostics();
        publishes.Should().HaveCount(2);
        publishes[0].GetProperty("diagnostics").GetArrayLength().Should().Be(0);
        publishes[0].TryGetProperty("version", out _).Should().BeFalse();
        publishes[1].GetProperty("version").GetInt32().Should().Be(4);
    }

    private static Task OpenForSyncAsync(Harness h, string uri, string text) =>
        h.Rpc.NotifyWithParameterObjectAsync("textDocument/didOpen",
            new { textDocument = new { uri, languageId = "vb6", version = 1, text } });

    // Completion answers on the read loop during a parse. Its reply proves the preceding messages have arrived
    // at the scheduler before the test releases the worker. Symbols, on the worker, then fences the publications.
    private static Task<JsonElement> ReadLoopBarrierAsync(Harness h) =>
        h.Rpc.InvokeWithParameterObjectAsync<JsonElement>("textDocument/completion",
            new { textDocument = new { uri = Uri }, position = new { line = 0, character = 0 } })
            .WaitAsync(Timeout, TestContext.Current.CancellationToken);

    private sealed class GatedDocumentStore(string held) : DocumentStore
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<string> Reads { get; } = [];
        public string[] SymbolsBeforeLastEdit { get; private set; } = [];

        protected override async Task<(List<LspDiagnostic> Diagnostics, VisualBasic6Parser.StartRuleContext? Tree)?>
            AnalyzeAsync(string source, VbCompilationContext? compilation, ParseSlot slot)
        {
            await BeforeParseAsync(source);
            return VbDiagnosticsProvider.GetDiagnosticsAndTree(source, compilation);
        }

        protected override async Task<(List<LspDiagnostic> Diagnostics, VisualBasic6Parser.StartRuleContext? Tree, ParseReport Report)?>
            AnalyzeReportedAsync(string source, VbCompilationContext? compilation, ParseSlot slot)
        {
            await BeforeParseAsync(source);
            return VbDiagnosticsProvider.GetDiagnosticsAndTreeReported(source, compilation);
        }

        private async Task BeforeParseAsync(string source)
        {
            Reads.Add(source);
            if (source == LastEdit && Symbols.TryGetValue(Uri, out var symbols))
                SymbolsBeforeLastEdit = symbols.Select(symbol => symbol.Name).ToArray();
            if (source != held) return;
            Entered.TrySetResult();
            await Release.Task;
        }
    }
}
