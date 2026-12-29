using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using HexIDE.Forms.Views;
using HexIDE.Lsp;
using HexIDE.Lsp.Messages;
using HexIDE.Tools.ObjectBrowser;

namespace HexIDE.Tests.ViewModels;

public class CompletionPresentationTests
{
    private static CompletionItem Read(string fields) => JsonSerializer.Deserialize<CompletionItem>(
        "{\"label\":\"label\",\"kind\":1," + fields + "}", LspJsonContext.Default.Options)!;

    [AvaloniaTheory]
    [InlineData("\"documentation\":\"documentation\"")]
    [InlineData("\"documentation\":{\"kind\":\"markdown\",\"value\":\"documentation\"}")]
    public void DescriptionIncludesDetailAndDocumentation(string fields)
    {
        var data = new VbCompletionData(Read("\"detail\":\"signature\"," + fields), (_, _) => false);
        data.Description.Should().Be("signature\n\ndocumentation");
    }

    [AvaloniaTheory]
    [InlineData(2, OBMemberKind.Method)]
    [InlineData(3, OBMemberKind.Method)]
    [InlineData(4, OBMemberKind.Method)]
    [InlineData(5, OBMemberKind.Property)]
    [InlineData(6, OBMemberKind.Property)]
    [InlineData(7, OBClassKind.ClassModule)]
    [InlineData(8, OBClassKind.ClassModule)]
    [InlineData(9, OBClassKind.Module)]
    [InlineData(10, OBMemberKind.Property)]
    [InlineData(12, OBMemberKind.Constant)]
    [InlineData(13, OBClassKind.Enum)]
    [InlineData(14, null)]
    [InlineData(20, OBMemberKind.EnumMember)]
    [InlineData(21, OBMemberKind.Constant)]
    [InlineData(22, OBClassKind.ClassModule)]
    [InlineData(23, OBMemberKind.Event)]
    [InlineData(24, OBMemberKind.Method)]
    public void ProtocolKindsShowObjectBrowserIcons(int kind, object? browserKind)
    {
        var item = JsonSerializer.Deserialize<CompletionItem>($"{{\"label\":\"member\",\"kind\":{kind}}}",
            LspJsonContext.Default.Options)!;
        Enum.IsDefined(item.Kind).Should().BeTrue();
        var data = new VbCompletionData(item, (_, _) => false);
        data.Image.Should().BeSameAs(browserKind switch
        {
            OBMemberKind member => OBMemberViewModel.IconFor(member),
            OBClassKind type => OBClassViewModel.IconFor(type),
            null => null,
            _ => throw new ArgumentOutOfRangeException(nameof(browserKind))
        });
        var label = data.Content.Should().BeOfType<TextBlock>().Which;
        label.Text.Should().Be("member");
        label.Margin.Should().Be(new Thickness(4, 0, 0, 0));
    }

    [AvaloniaFact]
    public void FilterTextIsUsedWithoutChangingTheLabelOrInsertedText()
    {
        var data = new VbCompletionData(Read("\"filterText\":\"needle\""), (_, _) => false);
        data.Text.Should().Be("needle");
        data.ToString().Should().Be("label");
        var area = new AvaloniaEdit.Editing.TextArea { Document = new AvaloniaEdit.Document.TextDocument("nee") };
        data.Complete(area, new AvaloniaEdit.Document.TextSegment { StartOffset = 0, Length = 3 }, EventArgs.Empty);
        area.Document.Text.Should().Be("label");
    }

    [AvaloniaTheory]
    [InlineData("", "B,A", null)]
    [InlineData("B", "B,A", "B")]
    [InlineData("nee", "B,A", "A")]
    [InlineData("unmatched", "B,A", null)]
    public void ListUsesOrdinalServerRankingAndMatchingPreselection(string prefix, string visible, string? selected)
    {
        var theme = new Avalonia.Themes.Simple.SimpleTheme();
        var editorTheme = new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://AvaloniaEdit/"))
        {
            Source = new Uri("avares://AvaloniaEdit/Themes/Simple/AvaloniaEdit.xaml")
        };
        Application.Current!.Styles.Add(theme);
        Application.Current.Styles.Add(editorTheme);
        var editor = new TextEditor { Text = prefix };
        editor.CaretOffset = prefix.Length;
        var host = new Window { Content = editor, Width = 500, Height = 300 };
        host.Show();
        var popup = new CompletionWindow(editor.TextArea);
        try
        {
            host.UpdateLayout();
            var items = JsonSerializer.Deserialize<CompletionItem[]>("""
                [{"label":"A","kind":1,"sortText":"b","preselect":true,"filterText":"needle"},
                 {"label":"B","kind":1,"sortText":"a"}]
                """, LspJsonContext.Default.Options)!;
            CodeEditorView.FillCompletionList(popup, items, (_, _) => false);
            popup.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            popup.CompletionList.CompletionData.Select(data => data.ToString()).Should().Equal("B", "A");
            popup.CompletionList.CurrentList.Select(data => data.ToString()).Should().Equal(visible.Split(','));
            // Parenthesised: `SelectedItem?.ToString().Should()` would skip the assertion whenever nothing is selected.
            (popup.CompletionList.SelectedItem?.ToString()).Should().Be(selected);
        }
        finally
        {
            popup.Close();
            host.Close();
            Application.Current.Styles.Remove(editorTheme);
            Application.Current.Styles.Remove(theme);
        }
    }

    // #3613: ordinal order lists `Xor` ahead of `x`, and a first-prefix rule selected it, so Space wrote `Xor` over a
    // typed, declared `x`. A whole-word match, ignoring case, now comes first; the old rule decides the rest.
    [AvaloniaTheory]
    [InlineData("x", "Xor,x", null, "x")]
    [InlineData("X", "Xor,x", null, "x")]
    [InlineData("tot", "Total,tot", null, "tot")]
    [InlineData("tot", "total", null, "total")]
    [InlineData("x", "xa,x", "xa", "x")]
    [InlineData("x", "X,x", null, "X")]
    [InlineData("x", "X,x", "x", "x")]
    [InlineData("xo", "Xor,x", null, "Xor")]
    [InlineData("zq", "Xor,x", null, null)]
    [InlineData("", "Xor,x", null, null)]
    public void WholeWordMatchIsSelectedAheadOfAnEarlierPrefixMatch(string word, string labels, string? preselect, string? selected)
    {
        var theme = new Avalonia.Themes.Simple.SimpleTheme();
        var editorTheme = new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://AvaloniaEdit/"))
        {
            Source = new Uri("avares://AvaloniaEdit/Themes/Simple/AvaloniaEdit.xaml")
        };
        Application.Current!.Styles.Add(theme);
        Application.Current.Styles.Add(editorTheme);
        var editor = new TextEditor { Text = word };
        editor.CaretOffset = word.Length;
        var host = new Window { Content = editor, Width = 500, Height = 300 };
        host.Show();
        var popup = new CompletionWindow(editor.TextArea);
        try
        {
            host.UpdateLayout();
            var items = labels.Split(',')
                .Select(label => new CompletionItem(label, CompletionItemKind.Variable) { Preselect = label == preselect ? true : null })
                .ToArray();
            CodeEditorView.FillCompletionList(popup, items, (_, _) => false);
            popup.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            (popup.CompletionList.SelectedItem?.ToString()).Should().Be(selected);
        }
        finally
        {
            popup.Close();
            host.Close();
            Application.Current.Styles.Remove(editorTheme);
            Application.Current.Styles.Remove(theme);
        }
    }
}
