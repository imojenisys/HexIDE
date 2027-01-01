using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Media;
using AvaloniaEdit;
using HexIDE.Controls;
using HexIDE.IDE;

namespace HexIDE.Integration.Tests.Controls;

public class BracketDepthRenderingTests
{
    [AvaloniaFact]
    public void ColoursFollowDepthEditsResourcesAndOption()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.ColorBracketsByDepth.Returns(true);
        var editor = new TextEditor { Text = "(((()))) )", Foreground = Brushes.Black };
        editor.Resources["BracketDepth1Brush"] = Brushes.Blue;
        editor.Resources["BracketDepth2Brush"] = Brushes.Green;
        editor.Resources["BracketDepth3Brush"] = Brushes.Purple;
        editor.Resources["BracketUnmatchedBrush"] = Brushes.Red;
        using var colorizer = new BracketDepthColorizer(editor, editor, settings, new HexIDE.Runtime.Interpreter.InterpreterBrackets());
        editor.TextArea.TextView.LineTransformers.Add(colorizer);
        var window = new Window { Width = 500, Height = 200, Content = editor };
        try
        {
            window.Show();
            IBrush?[] Colours()
            {
                Dispatcher.UIThread.RunJobs();
                editor.Measure(new Size(500, 200));
                editor.Arrange(new Rect(0, 0, 500, 200));
                editor.UpdateLayout();
                var view = editor.TextArea.TextView;
                view.EnsureVisualLines();
                return view.VisualLines.Single().Elements
                    .SelectMany(e => Enumerable.Repeat(e.TextRunProperties.ForegroundBrush, e.DocumentLength)).ToArray();
            }
            Colours().Should().Equal(Brushes.Blue, Brushes.Green, Brushes.Purple, Brushes.Blue,
                Brushes.Blue, Brushes.Purple, Brushes.Green, Brushes.Blue, Brushes.Black, Brushes.Red);
            editor.Text = "(";
            Colours().Should().Equal(Brushes.Red);
            editor.Text = "()";
            Colours().Should().Equal(Brushes.Blue, Brushes.Blue);
            editor.Resources["BracketDepth1Brush"] = Brushes.Orange;
            Colours().Should().Equal(Brushes.Orange, Brushes.Orange);
            settings.ColorBracketsByDepth.Returns(false);
            settings.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(settings,
                new PropertyChangedEventArgs(nameof(ISettingsService.ColorBracketsByDepth)));
            Colours().Should().Equal(Brushes.Black, Brushes.Black);
        }
        finally { window.Close(); }
    }

    // #8672: after an edit only the lines whose brackets pair anew are drawn again. Whatever is typed, the colours have to be those of a
    // window that reads everything afresh.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void After_any_edit_the_colours_are_those_of_the_whole_text_read_afresh(int seed)
    {
        var settings = Substitute.For<ISettingsService>();
        settings.ColorBracketsByDepth.Returns(true);
        var random = new Random(seed);
        using var edited = new Shown(settings, "Foo (1, (2))\r\n  (\r\nx = ((3)\r\n)\r\nEnd");

        for (var step = 0; step < 150; step++)
        {
            for (var edits = random.Next(1, 4); edits > 0; edits--)
            {
                var document = edited.Editor.Document;
                var at = random.Next(document.TextLength + 1);
                var gone = random.Next(3) == 0 ? Math.Min(random.Next(6), document.TextLength - at) : 0;
                document.Replace(at, gone, random.GetItems(["a", "(", ")", "()", ")(", "\"", "' ", "\r\n", "(\r\n)", " "], 1)[0]);
                if (random.Next(2) == 0) Dispatcher.UIThread.RunJobs();
            }
            using var afresh = new Shown(settings, edited.Editor.Text);
            edited.Colours().Should().Equal(afresh.Colours(), "step {0} with seed {1} left {2}", step, seed, edited.Editor.Text);
        }
    }

    private sealed class Shown : IDisposable
    {
        private readonly BracketDepthColorizer colorizer;
        private readonly Window window;
        public TextEditor Editor { get; }

        public Shown(ISettingsService settings, string text)
        {
            Editor = new TextEditor { Text = text, Foreground = Brushes.Black };
            Editor.Resources["BracketDepth1Brush"] = Brushes.Blue;
            Editor.Resources["BracketDepth2Brush"] = Brushes.Green;
            Editor.Resources["BracketDepth3Brush"] = Brushes.Purple;
            Editor.Resources["BracketUnmatchedBrush"] = Brushes.Red;
            colorizer = new BracketDepthColorizer(Editor, Editor, settings, new HexIDE.Runtime.Interpreter.InterpreterBrackets());
            Editor.TextArea.TextView.LineTransformers.Add(colorizer);
            window = new Window { Width = 800, Height = 4000, Content = Editor };
            window.Show();
            Colours();
        }

        public string[] Colours()
        {
            Dispatcher.UIThread.RunJobs();
            Editor.UpdateLayout();
            var view = Editor.TextArea.TextView;
            view.EnsureVisualLines();
            return view.VisualLines.Select(line => line.FirstDocumentLine.LineNumber + ":" + string.Concat(line.Elements.SelectMany(element =>
                Enumerable.Repeat(element.TextRunProperties.ForegroundBrush == Brushes.Blue ? '1' : element.TextRunProperties.ForegroundBrush == Brushes.Green ? '2'
                    : element.TextRunProperties.ForegroundBrush == Brushes.Purple ? '3' : element.TextRunProperties.ForegroundBrush == Brushes.Red ? '!' : '.',
                    element.DocumentLength)))).ToArray();
        }

        public void Dispose()
        {
            window.Close();
            colorizer.Dispose();
        }
    }
}
