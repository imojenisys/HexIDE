// SPDX-License-Identifier: MIT
// Copyright (C) 2027 The HexIDE Authors
// This file is part of HexIDE.

using System.Diagnostics;
using System.Text;
using Antlr4.Runtime;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

public class VbLineSpacingTests
{
    // The interpreter lexer reads these rows differently with VB6's spacing or spelling.
    // The value names the token kinds that differ, omitting the tokens they have in common.
    private static readonly Dictionary<string, (string Before, string After)> TokenChanges = new()
    {
        ["# If B Then"] = ("HASH IF", "MACRO_IF"),
        ["n=a< >b"] = ("LT GT", "NEQ"),
        ["n=a< =b"] = ("LT EQ", "LEQ"),
        ["n=a> =b"] = ("GT EQ", "GEQ"),
        ["n=1:Rem c"] = ("COMMENT", "COLON COMMENT"),
        ["n=&hff"] = ("AMPERSAND IDENTIFIER", "HEXLITERAL"),
        ["n=&o17"] = ("AMPERSAND IDENTIFIER", "OCTALLITERAL"),
        ["EndIf"] = ("IDENTIFIER", "END_IF"),
        ["Go To 10"] = ("IDENTIFIER TO", "GOTO"),
        ["Go Sub 10"] = ("IDENTIFIER SUB", "GOSUB"),
    };

    // The file records VB6 SP6 output, measured for #8329. A continuation group supplies context
    // for each of its physical rows. Rewrites outside blank gaps are checked by the invariant only.
    private static IEnumerable<(int Row, string[] Typed, string[] Expected, int Line, bool IsClass)> MeasuredRows()
    {
        var rows = File.ReadAllLines(Path.Join(AppContext.BaseDirectory, "TestData", "LineSpacing", "as-vb6-writes-it.tsv"))
            .Skip(1).Select(row => row.Split('\t').Select(field => field.Replace("<tab>", "\t")).ToArray()).ToArray();
        for (var start = 0; start < rows.Length;)
        {
            var end = start + 1;
            while (end < rows.Length && rows[end][0] == "multi+") end++;
            var typed = rows[start..end].Select(row => row[1]).ToArray();
            var expected = rows[start..end].Select(row => row[2]).ToArray();
            for (var i = start; i < end; i++)
                yield return (i + 2, typed, expected, i - start, rows[i][0].StartsWith("class", StringComparison.Ordinal));
            start = end;
        }
    }

    public static IEnumerable<TheoryDataRow<int, string[], string[], int, bool>> SpacingRows() =>
        MeasuredRows().Where(row => WithoutGaps(row.Typed[row.Line]).Equals(WithoutGaps(row.Expected[row.Line]), StringComparison.OrdinalIgnoreCase))
            .Select(row => new TheoryDataRow<int, string[], string[], int, bool>(row.Row, row.Typed, row.Expected, row.Line, row.IsClass));

    public static IEnumerable<TheoryDataRow<string[], int, bool>> RewriteRows() =>
        MeasuredRows().Where(row => !WithoutGaps(row.Typed[row.Line]).Equals(WithoutGaps(row.Expected[row.Line]), StringComparison.OrdinalIgnoreCase))
            .Select(row => new TheoryDataRow<string[], int, bool>(row.Typed, row.Line, row.IsClass));

    [Theory]
    [MemberData(nameof(SpacingRows))]
    public void MeasuredSpacing(int row, string[] typed, string[] expected, int line, bool isClass)
    {
        var spaced = CheckInvariants(typed, line, isClass);
        if (TokenChanges.TryGetValue(typed[line], out var kinds))
        {
            Kinds(string.Join('\n', typed)).Should().Contain(kinds.Before);
            Kinds(string.Join('\n', expected)).Should().Contain(kinds.After);
            spaced.Should().Be(typed[line]);
            return;
        }

        spaced.Should().BeEquivalentTo(expected[line], $"VB6 measured row {row}");
    }

    [Theory]
    [MemberData(nameof(RewriteRows))]
    public void RowsWithRewritesKeepTheirOriginalText(string[] typed, int line, bool isClass) =>
        CheckInvariants(typed, line, isClass);

    [Fact]
    public void RandomTokenSequencesKeepTheirTextAndMeaningAndAreIdempotent()
    {
        string[] words =
        [
            "a", "n", "12", "1.5", "' c  d", "Rem xy", "\"a  b\"", "[x y]", "&HFF&", "#1", "For", "To",
            "Not", "If", "Then", ".", "!", "&", "$", ",", ":", ";", "(", ")", "+", "-", "*", "=", "<", ">", "<>",
        ];
        string[] gaps = ["", " ", "  ", "\t", " \t "];
        var random = new Random(8329);
        for (var i = 0; i < 10_000; i++)
        {
            var line = string.Concat(Enumerable.Range(0, random.Next(1, 15))
                .Select(_ => gaps[random.Next(gaps.Length)] + words[random.Next(words.Length)]));
            var spaced = Apply([line], 0, false);
            WithoutGaps(spaced).Should().Be(WithoutGaps(line));
            Tokens(spaced).Should().Equal(Tokens(line));
            Apply([spaced], 0, false).Should().Be(spaced, $"the input was {line}");
        }
    }

    [Fact]
    public void RepositorySourcesKeepTheirTokens()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Join(root.FullName, "LspServer"))) root = root.Parent!;
        foreach (var path in VbFiles(root))
        {
            var original = File.ReadAllText(path.FullName).ReplaceLineEndings("\n");
            var lines = original.Split('\n');
            for (var i = 0; i < lines.Length;)
            {
                var end = i + 1;
                while (end < lines.Length && lines[end - 1].TrimEnd().EndsWith(" _", StringComparison.Ordinal)) end++;
                var statement = lines[i..end];
                for (var j = 0; j < statement.Length; j++)
                    lines[i + j] = Apply(statement, j, !path.Extension.Equals(".bas", StringComparison.OrdinalIgnoreCase));
                i = end;
            }
            Tokens(string.Join('\n', lines)).Should().Equal(Tokens(original), $"the source was {path.Name}");
        }
    }

    private static IEnumerable<FileInfo> VbFiles(DirectoryInfo directory)
    {
        foreach (var path in directory.EnumerateFiles())
            if (path.Extension.ToLowerInvariant() is ".bas" or ".cls" or ".frm" or ".ctl")
                yield return path;

        foreach (var child in directory.EnumerateDirectories())
        {
            if (child.Name.StartsWith('.') || child.Name is "bin" or "obj" or "artifacts" or "TestResults"
                || child.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            foreach (var path in VbFiles(child)) yield return path;
        }
    }

    private static string Apply(string[] statement, int line, bool isClass)
    {
        var original = statement[line];
        var builder = new StringBuilder(original);
        foreach (var edit in VbLineSpacing.SpaceLine(statement, line, isClass).Reverse())
        {
            original.AsSpan(edit.Offset, edit.Length).ContainsAnyExcept(' ', '\t').Should().BeFalse();
            edit.Text.AsSpan().ContainsAnyExcept(' ', '\t').Should().BeFalse();
            builder.Remove(edit.Offset, edit.Length).Insert(edit.Offset, edit.Text);
        }
        return builder.ToString();
    }

    private static string CheckInvariants(string[] typed, int line, bool isClass)
    {
        var spaced = Apply(typed, line, isClass);
        var changed = typed.ToArray();
        changed[line] = spaced;
        WithoutGaps(spaced).Should().Be(WithoutGaps(typed[line]));
        Tokens(string.Join('\n', changed)).Should().Equal(Tokens(string.Join('\n', typed)));
        Apply(changed, line, isClass).Should().Be(spaced);
        return spaced;
    }

    private static string WithoutGaps(string line)
    {
        var result = new StringBuilder();
        var lexer = new VB6Lexer(new AntlrInputStream(line));
        lexer.RemoveErrorListeners();
        var comments = lexer.GetAllTokens().Where(t => t.Type == VB6Lexer.COMMENT)
            .Select(t => t.StartIndex + (line[t.StartIndex] == ':' ? 1 : 0)).ToHashSet();
        var quoted = false;
        var bracketed = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (!bracketed && c == '"') quoted = !quoted;
            if (!quoted && c == '[') bracketed = true;
            if (!quoted && !bracketed && (c == '\'' || comments.Contains(i)))
                return result.Append(line.AsSpan(i)).ToString();
            if (quoted || bracketed || c is not (' ' or '\t')) result.Append(c);
            if (!quoted && c == ']') bracketed = false;
        }
        return result.ToString();
    }

    private static string Kinds(string source) => string.Join(' ', Tokens(source).Select(t => VB6Lexer.DefaultVocabulary.GetSymbolicName(t.Kind)));

    private static IEnumerable<(int Kind, int Channel, string Text)> Tokens(string source)
    {
        var lexer = new VB6Lexer(new AntlrInputStream(source));
        lexer.RemoveErrorListeners();
        foreach (var token in lexer.GetAllTokens())
        {
            if (token.Type == VB6Lexer.WS && !token.Text.Contains('_')) continue;
            var text = token.Type is VB6Lexer.STRINGLITERAL or VB6Lexer.COMMENT or VB6Lexer.BRACKETED_BANG_KEY
                ? token.Text : token.Text.Replace(" ", "").Replace("\t", "");
            yield return (token.Type, token.Channel, text);
        }
    }
}

// The formatter is synchronous on the editor thread. Measure it on its own, without other tests using the
// interpreter concurrently. In the full suite with parallel tests the same workload took 1.84 ms in this lane.
[CollectionDefinition(DisableParallelization = true)]
public sealed class VbLineSpacingTimingCollection;

[Collection(typeof(VbLineSpacingTimingCollection))]
public class VbLineSpacingTimingTests(ITestOutputHelper output)
{
    [Fact]
    public void AThousandCharacterLineTakesLessThanAMillisecond()
    {
        var line = "n=" + string.Join('+', Enumerable.Repeat("1234", 199)) + "+123";
        string[] statement = [line];
        VbLineSpacing.SpaceLine(statement, 0, false).Should().HaveCount(400);
        // Warm the lexer and JIT before measuring. Use the median to reduce the effect of scheduling and GC.
        for (var i = 0; i < 500; i++) VbLineSpacing.SpaceLine(statement, 0, false);
        var times = new TimeSpan[31];
        for (var i = 0; i < times.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            VbLineSpacing.SpaceLine(statement, 0, false);
            times[i] = Stopwatch.GetElapsedTime(start);
        }
        Array.Sort(times);
        var median = times[times.Length / 2];
        output.WriteLine($"Warm median for {line.Length} characters and 400 gap edits: {median.TotalMilliseconds:F3} ms.");
        median.Should().BeLessThan(TimeSpan.FromMilliseconds(1));
    }
}
