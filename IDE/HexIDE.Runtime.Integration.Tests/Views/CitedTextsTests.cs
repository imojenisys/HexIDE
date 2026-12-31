using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using HexIDE.IDE;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A library control's texts that the form's companion holds, <c>Filter = $"Form1.frx":0000</c> (#6731). A program used to get that citation
/// as the text. The values are VB6 SP6's: oracle, "The in-box OCXs' strings in the .frx".
/// </summary>
public class CitedTextsTests
{
    private const string Citation = "$\"Form1.frx\":0000";
    private const string Dialog = "Begin MSComDlg.CommonDialog c\n@\nEnd\n";
    private const string Tabs = "Begin TabDlg.SSTab c\nHeight = 2000\nWidth = 3000\nTabs = 2\nTabsPerRow = 2\n@\nEnd\n";
    private const string Bar = "Begin MSComctlLib.StatusBar c\nAlign = 2\nHeight = 375\nWidth = 4800\n_Version = 393216\n"
        + "BeginProperty Panels {8E3867A5-8586-11D1-B16A-00C0F0283628}\nNumPanels = 1\n"
        + "BeginProperty Panel1 {8E3867AB-8586-11D1-B16A-00C0F0283628}\n@\nEndProperty\nEndProperty\nEnd\n";
    private const string Tools = "Begin MSComctlLib.Toolbar c\nAlign = 1\nHeight = 660\nWidth = 4800\nButtonWidth = 1005\nButtonHeight = 1005\n_Version = 393216\n";
    private const string Button = Tools + "BeginProperty Buttons {66833FE8-8583-11D1-B16A-00C0F0283628}\nNumButtons = 1\n"
        + "BeginProperty Button1 {66833FEA-8583-11D1-B16A-00C0F0283628}\n@\nEndProperty\nEndProperty\nEnd\n";
    private const string Menu = Tools + "BeginProperty Buttons {66833FE8-8583-11D1-B16A-00C0F0283628}\nNumButtons = 1\n"
        + "BeginProperty Button1 {66833FEA-8583-11D1-B16A-00C0F0283628}\nStyle = 5\n"
        + "BeginProperty ButtonMenus {66833FEC-8583-11D1-B16A-00C0F0283628}\nNumButtonMenus = 1\n"
        + "BeginProperty ButtonMenu1 {66833FEE-8583-11D1-B16A-00C0F0283628}\n@\nEndProperty\nEndProperty\nEndProperty\nEndProperty\nEnd\n";
    private const string Strip = "Begin MSComctlLib.TabStrip c\nHeight = 1500\nWidth = 3000\n_Version = 393216\n"
        + "BeginProperty Tabs {1EFB6598-857C-11D1-B16A-00C0F0283628}\nNumTabs = 1\n"
        + "BeginProperty Tab1 {1EFB659A-857C-11D1-B16A-00C0F0283628}\n@\nImageVarType = 2\nEndProperty\nEndProperty\nEnd\n";
    private const string Columns = "Begin MSComctlLib.ListView c\nHeight = 1500\nWidth = 3000\nView = 3\n_Version = 393217\nNumItems = 1\n"
        + "BeginProperty ColumnHeader(1) {BDD1F052-858B-11D1-B16A-00C0F0283628}\n@\nObject.Width = 2646\nEndProperty\nEnd\n";
    private const string Tree = "Begin MSComctlLib.TreeView c\nHeight = 1500\nWidth = 3000\n_Version = 393217\n@\nEnd\n";
    private const string Picker = "Begin MSComCtl2.DTPicker c\nHeight = 375\nWidth = 1500\n_Version = 393216\n@\nEnd\n";
    private const string Grid = "Begin MSFlexGridLib.MSFlexGrid c\nHeight = 1500\nWidth = 3000\n_Version = 393216\n@\nEnd\n";

    /// <summary>The control, the property as its file has it, and as a program reads it.</summary>
    public static TheoryData<string, string, string> Properties => new()
    {
        { Dialog, "DefaultExt", "c.DefaultExt" }, { Dialog, "DialogTitle", "c.DialogTitle" }, { Dialog, "FileName", "c.FileName" },
        { Dialog, "Filter", "c.Filter" }, { Dialog, "FontName", "c.FontName" }, { Dialog, "HelpFile", "c.HelpFile" },
        { Dialog, "HelpKey", "c.HelpKey" }, { Dialog, "InitDir", "c.InitDir" },
        { Tabs, "TabCaption(0)", "c.TabCaption(0)" }, { Tabs, "TabCaption(1)", "c.TabCaption(1)" },
        { Bar, "Text", "c.Panels(1).Text" }, { Bar, "Key", "c.Panels(1).Key" }, { Bar, "Object.Tag", "c.Panels(1).Tag" },
        { Bar, "Object.ToolTipText", "c.Panels(1).ToolTipText" },
        { Tools + "@\nEnd\n", "HelpFile", "c.HelpFile" },
        { Button, "Caption", "c.Buttons(1).Caption" }, { Button, "Key", "c.Buttons(1).Key" }, { Button, "Description", "c.Buttons(1).Description" },
        { Button, "Object.ToolTipText", "c.Buttons(1).ToolTipText" }, { Button, "Object.Tag", "c.Buttons(1).Tag" },
        { Menu, "Text", "c.Buttons(1).ButtonMenus(1).Text" }, { Menu, "Key", "c.Buttons(1).ButtonMenus(1).Key" },
        { Menu, "Object.Tag", "c.Buttons(1).ButtonMenus(1).Tag" },
        { Strip, "Caption", "c.Tabs(1).Caption" }, { Strip, "Key", "c.Tabs(1).Key" }, { Strip, "Object.Tag", "c.Tabs(1).Tag" },
        { Strip, "Object.ToolTipText", "c.Tabs(1).ToolTipText" },
        { Columns, "Text", "c.ColumnHeaders(1).Text" }, { Columns, "Key", "c.ColumnHeaders(1).Key" }, { Columns, "Object.Tag", "c.ColumnHeaders(1).Tag" },
        { Tree, "PathSeparator", "c.PathSeparator" }, { Picker, "CustomFormat", "c.CustomFormat" },
        { Grid, "FormatString", "c.FormatString" },
    };

    private sealed class NullSink : IDeserializeErrorSink { public void LogError(string _) { } }

    private static string Source(string controls, string code = "") =>
        ("VERSION 5.00\nBegin VB.Form Form1\nClientHeight = 4500\nClientWidth = 6000\n" + controls + "End\nAttribute VB_Name = \"Form1\"\n" + code)
        .ReplaceLineEndings("\r\n");

    private static byte[] Record(string text) => [.. BitConverter.GetBytes(text.Length), .. Encoding.Latin1.GetBytes(text)];

    private static FormDefinition Read(string source, byte[] companion, ProjectDefinition? project = null,
        IReadOnlyDictionary<string, ComponentBaseClass>? own = null) =>
        new FormDeserializer().Deserialize(project ?? new ProjectDefinition(VBProjectType.EXE, "P"), source, new NullSink(),
            FrxDeserializer.Read(companion, source), own, normalizeTabIndexes: true, companionEncoding: new Vb6TextEncoding(1252))!;

    /// <summary>What a program prints of <paramref name="expression"/> as its form loads.</summary>
    private static string ValueOf(string source, byte[] companion, string expression, ProjectDefinition? project = null,
        IReadOnlyDictionary<string, ComponentBaseClass>? own = null)
    {
        project ??= new ProjectDefinition(VBProjectType.EXE, "P");
        project.AddForm(Read(source + $"Private Sub Form_Load()\r\nDebug.Print \"[\" & {expression} & \"]\"\r\nEnd Sub\r\n", companion, project, own));
        var printed = "";
        Exception? fault = null;
        void OnWritten(string text) => printed += text;
        void OnFault(VBWindowContext context, Exception error) => fault ??= error;
        using var cancel = new CancellationTokenSource();
        VBDebugConsole.Written += OnWritten;
        VBWindowContext.Faulted += OnFault;
        VBWindowContext.RunTimeError += OnFault;
        VBWindowContext.CompileError += OnFault;
        try
        {
            _ = VBLoader.RunMadeProgram(project, cancel.Token, out _);
            Pump();
        }
        finally
        {
            cancel.Cancel();
            Pump();
            VBDebugConsole.Written -= OnWritten;
            VBWindowContext.Faulted -= OnFault;
            VBWindowContext.RunTimeError -= OnFault;
            VBWindowContext.CompileError -= OnFault;
        }
        if (fault is not null)
            ExceptionDispatchInfo.Throw(fault);
        return printed.TrimEnd('\r', '\n');   // a line left open would be the start of the next test's
    }

    private static void Pump()
    {
        for (var i = 0; i < 10; i++)
            Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTheory]
    [MemberData(nameof(Properties))]
    public void A_program_reads_the_whole_text(string control, string property, string expression)
    {
        foreach (var text in new[] { "ab\r\ncd", "", "abcd", new string('x', 131), "abéde" })
        {
            var source = Source(control.Replace("@", $"{property} = {Citation}"));
            ValueOf(source, Record(text), expression).Should().Be($"[{text}]");
        }
    }

    // A line written twice: the last one counts, whichever of the two is the citation.
    [AvaloniaTheory]
    [InlineData(Dialog, "Filter", "c.Filter")]
    [InlineData(Strip, "Caption", "c.Tabs(1).Caption")]
    public void The_later_of_two_lines_counts(string control, string property, string expression)
    {
        ValueOf(Source(control.Replace("@", $"{property} = {Citation}\n{property} = \"later\"")), Record("cited"), expression).Should().Be("[later]");
        ValueOf(Source(control.Replace("@", $"{property} = \"first\"\n{property} = {Citation}")), Record("cited"), expression).Should().Be("[cited]");
    }

    // A quote inside a text is doubled, and nothing but a line's own $ makes a citation.
    [AvaloniaTheory]
    [MemberData(nameof(Properties))]
    public void A_quoted_text_that_spells_a_citation_stays_that_text(string control, string property, string expression) =>
        ValueOf(Source(control.Replace("@", $"{property} = \"$\"\"Form1.frx\"\":0000\"")), [], expression).Should().Be($"[{Citation}]");

    /// <summary>Every form VB6 saved with one of these controls, by its folder and name.</summary>
    public static TheoryData<string> SavedForms()
    {
        var saved = Path.Join(HexIDE.Integration.Tests.RepoTree.Root(), "corpus", "inbox-controls", "saved");
        return new(Directory.EnumerateFiles(saved, "*.frm", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => Path.GetRelativePath(saved, file).Replace('\\', '/')).Where(file => Moved(file).Texts > 0));
    }

    // The same form with each of its controls' own texts in the companion, as VB6 has a longer one. A name isn't one of them: another
    // control's, or a font's. SimpleText, the RichTextBox's file, and the Tag and tip that VB gives every control have readers of their own.
    private static (string Source, byte[] Companion, string Quoted, byte[] QuotedsOwn, int Texts) Moved(string file)
    {
        var path = Path.Join(HexIDE.Integration.Tests.RepoTree.Root(), "corpus", "inbox-controls", "saved", file);
        var quoted = File.ReadAllText(path, Encoding.Latin1);
        var companion = File.Exists(Path.ChangeExtension(path, ".frx")) ? File.ReadAllBytes(Path.ChangeExtension(path, ".frx")) : [];
        var records = FrxDeserializer.Read(companion, quoted);
        var moved = new List<byte>();
        var texts = 0;
        var types = new Stack<string>();
        var lines = quoted.Split("\r\n");
        for (var i = 0; i < lines.Length; i++)
        {
            var words = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words is ["Begin", _, ..] or ["BeginProperty", ..])
                types.Push(words[0] == "Begin" ? words[1] : words[1] == "Font" ? "Font" : types.Peek());
            else if (words is ["End"] or ["EndProperty"])
                types.Pop();
            if (words is not [var name, "=", ..] || types.Count == 0)
                continue;
            var value = lines[i].IndexOf('=') + 4;
            var stem = $"\"{Path.GetFileNameWithoutExtension(file)}.frx\":{moved.Count:X4}";
            if (FrxDeserializer.Citation(lines[i][value..]) is { } cited)
            {
                lines[i] = lines[i][..value] + (words[2][0] == '$' ? "$" : "") + stem;
                moved.AddRange(records[cited.Offset]);
            }
            else if (words[2][0] == '"' && !types.Peek().StartsWith("VB.", StringComparison.Ordinal) && types.Peek() is not ("Font" or "RichTextLib.RichTextBox")
                && name is not ("ImageList" or "Icons" or "SmallIcons" or "ColHdrIcons" or "BuddyControl" or "SimpleText" or "Tag" or "ToolTipText"))
            {
                moved.AddRange(Record((string)VBLoader.DesignTimeValue(lines[i][value..]).Value!));
                lines[i] = lines[i][..value] + "$" + stem;
                texts++;
            }
        }
        return (string.Join("\r\n", lines), [.. moved], quoted, companion, texts);
    }

    [AvaloniaTheory]
    [MemberData(nameof(SavedForms))]
    public void A_form_that_VB6_saved_reads_the_same_with_its_texts_in_the_companion_and_goes_back_as_it_was(string file)
    {
        var (source, companion, quoted, quotedsOwn, _) = Moved(file);
        var records = FrxDeserializer.Read(companion, source);
        var (inLines, _) = new VbFrmFormatDeserializer().Deserialize(quoted);
        var (inRecords, _) = new VbFrmFormatDeserializer().Deserialize(source);
        foreach (var (expected, actual) in inLines.SubComponents.Zip(inRecords.SubComponents))
        {
            CitedTexts.Read(actual, records, null).Should().BeEmpty();
            Texts(actual.Properties).Should().Equal(Texts(expected.Properties), actual.Name);
            actual.PropertyAssignments.Select(p => p.Key + "=" + (p.Value as string)).Where(text => !text.EndsWith('='))
                .Should().NotContain(text => text.Contains("$\"", StringComparison.Ordinal));
        }

        var form = Read(source, companion);
        form.CanSaveFaithfully.Should().Be(Read(quoted, quotedsOwn).CanSaveFaithfully);
        var saved = new FormSerializer().Serialize(form, Path.GetFileName(file));
        saved.frmText.Should().Be(source);
        saved.frxContent.Should().Equal(companion);
        // It loads where the quoted one does, and refuses for the same reason where that one does.
        Refusal(source, companion).Should().Be(Refusal(quoted, quotedsOwn));

        static string? Refusal(string text, byte[] records)
        {
            var project = new ProjectDefinition(VBProjectType.EXE, "P");
            project.AddForm(Read(text, records, project));
            using var cancel = new CancellationTokenSource();
            try
            {
                _ = VBLoader.RunMadeProgram(project, cancel.Token, out _);
                return null;
            }
            catch (NotImplementedException error)
            {
                return error.Message;
            }
            finally
            {
                cancel.Cancel();
                Pump();
            }
        }

        static IEnumerable<string> Texts(Dictionary<string, object> bag, string of = "") => bag.SelectMany(entry => entry.Value switch
        {
            Dictionary<string, object> group => Texts(group, of + entry.Key + "."),
            string text when FormDeserializer.WholeCompanionCitation(text) is { Start: 0 } => [],   // a picture's, elsewhere in this file
            var value => [$"{of}{entry.Key} = {value}"],
        });
    }

    [AvaloniaFact]
    public void An_ImageLists_keys_and_tags_are_read_beside_their_pictures()
    {
        var (source, companion, _, _, _) = Moved("listview/Form1.frm");

        ValueOf(source, companion, "ImageList1.ListImages(1).Key & \"/\" & ImageList1.ListImages(1).Tag & \"/\" & ImageList1.ListImages(2).Key & \"/\" & ImageList1.ListImages(3).Tag")
            .Should().Be("[red/t1/blue/t3]");
    }

    [AvaloniaFact]
    public void A_UserControls_own_dialog_reads_its_companion()
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var source = ("VERSION 5.00\nBegin VB.UserControl Dial\nClientHeight = 1000\nClientWidth = 1000\n"
            + "Begin MSComDlg.CommonDialog c\nFilter = $\"Dial.ctx\":0000\nEnd\nEnd\nAttribute VB_Name = \"Dial\"\nPublic Function F() As String\nF = c.Filter\nEnd Function\n")
            .ReplaceLineEndings("\r\n");
        var designer = Read(source, Record("ab\r\ncd"), project);
        var module = new ModuleDefinition(project, "Dial", ModuleKind.UserControl);
        module.UpdateCode(source[source.IndexOf("Attribute", StringComparison.Ordinal)..]);
        module.UpdateFormPart(designer);
        project.AddModule(module);
        var own = new Dictionary<string, ComponentBaseClass> { ["P.Dial"] = UserControlComponentClass.ForModule("P.Dial", designer, new Dictionary<string, ComponentBaseClass>()) };

        ValueOf(Source("Begin P.Dial d\nHeight = 1000\nWidth = 1000\nEnd\n"), [], "d.F", project, own).Should().Be("[ab\r\ncd]");
    }

    public static TheoryData<string, string, string> BadRecords()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var (control, property, named) in new[] { (Dialog, "Filter", "Filter"), (Bar, "Text", "Panel1.Text"), (Tabs, "TabCaption(0)", "TabCaption(0)"),
            (Button, "Object.Tag", "Button1.Tag"), (Menu, "Text", "ButtonMenu1.Text"), (Strip, "Caption", "Tab1.Caption"),
            (Columns, "Text", "ColumnHeader(1).Text"), (Tree, "PathSeparator", "PathSeparator"), (Picker, "CustomFormat", "CustomFormat"), (Grid, "FormatString", "FormatString") })
            rows.Add(control, property, named);
        return rows;
    }

    // VB6 opens none of these forms: "Input past end of file", in its IDE and in a build. HexIDE's designer does open them.
    [AvaloniaTheory]
    [MemberData(nameof(BadRecords))]
    public void A_text_that_cant_be_read_stops_the_run_by_its_name_before_any_code(string control, string property, string named)
    {
        var good = "Begin MSComDlg.CommonDialog other\nFilter = $\"Form1.frx\":0000\nEnd\n";
        foreach (var (companion, cited, cause) in new (byte[], string, string)[]
        {
            ([.. Record("good"), 200, 0, 0, 0, .. "short"u8], "0008", "the record is malformed"),   // a length past the file's end
            (Record("good"), "0800", "the .frx file has no record there"),                           // an offset past it
        })
        {
            var source = Source(good + control.Replace("@", $"{property} = $\"Form1.frx\":{cited}"),
                "Private Sub Form_Initialize()\nDebug.Print \"Initialize\"\nEnd Sub\nPrivate Sub Form_Load()\nDebug.Print \"Load\"\nEnd Sub\n");
            var project = new ProjectDefinition(VBProjectType.EXE, "P");
            project.AddForm(Read(source, companion, project));
            using var cancel = new CancellationTokenSource();
            var printed = new List<string>();
            VBDebugConsole.Output += printed.Add;
            try
            {
                Action start = () => _ = VBLoader.RunMadeProgram(project, cancel.Token, out _);
                start.Should().Throw<NotImplementedException>().WithMessage($"HexIDE can't read c's {named} from the form's .frx file: {cause}.");
            }
            finally
            {
                VBDebugConsole.Output -= printed.Add;
                cancel.Cancel();
            }
            printed.Should().BeEmpty();
        }
    }

    [AvaloniaFact]
    public void Two_that_cant_be_read_are_both_named()
    {
        var source = Source("Begin MSComDlg.CommonDialog d\nFilter = $\"Form1.frx\":0100\nInitDir = $\"Form1.frx\":0200\nEnd\n"
            + Strip.Replace("@", "Key = $\"Form1.frx\":0300"));
        var run = () => ValueOf(source, Record("x"), "1");

        run.Should().Throw<NotImplementedException>().Which.Message.Split('\n').Should().Equal(
            "HexIDE can't read d's Filter from the form's .frx file: the .frx file has no record there.",
            "HexIDE can't read d's InitDir from the form's .frx file: the .frx file has no record there.",
            "HexIDE can't read c's Tab1.Key from the form's .frx file: the .frx file has no record there.");
    }

    // These are made from the text that the form keeps of them, and the line isn't in it: a program read an empty tip.
    [AvaloniaTheory]
    [InlineData("MSComCtl2.UpDown")]
    [InlineData("MSComCtl2.Animation")]
    [InlineData("MSComCtl2.DTPicker")]
    [InlineData("MSComCtl2.MonthView")]
    [InlineData("MSComctlLib.Toolbar")]
    public void A_carried_control_whose_record_is_missing_stops_the_run(string type)
    {
        var run = () => ValueOf(Source($"Begin {type} c\nHeight = 1200\nWidth = 1800\nToolTipText = $\"Form1.frx\":0100\nEnd\n"), Record("x"), "c.ToolTipText");

        run.Should().Throw<NotImplementedException>().WithMessage("HexIDE can't read c's ToolTipText from the form's .frx file: the .frx file has no record there.");
    }

    // Where it's there, the form runs. Some of them read it, and with the others a program that asks for the tip is told so (#9011).
    [AvaloniaTheory]
    [InlineData("MSComCtl2.UpDown", false)]
    [InlineData("MSComCtl2.Animation", false)]
    [InlineData("MSComCtl2.DTPicker", false)]
    [InlineData("MSComctlLib.TreeView", false)]
    [InlineData("MSComCtl2.MonthView", true)]
    [InlineData("MSComctlLib.Toolbar", true)]
    public void A_long_tip_doesnt_stop_the_run(string type, bool isRead)
    {
        var source = Source($"Begin {type} c\nHeight = 1200\nWidth = 1800\nToolTipText = {Citation}\nEnd\n");

        ValueOf(source, Record("tip"), "c.Height").Should().NotBe("[]");
        var read = () => ValueOf(source, Record("tip"), "c.ToolTipText");
        if (isRead)
            read().Should().Be("[tip]");
        else
            read.Should().Throw<NotImplementedException>().WithMessage("HexIDE can't read c's ToolTipText from the form's .frx file: HexIDE doesn't read this property from a record (#9330).");
    }

    // A readable one, an empty one, and one whose text HexIDE can't read: each goes back to the file as it was.
    [AvaloniaTheory]
    [InlineData("ab\r\ncd")]
    [InlineData("")]
    [InlineData("a\0b")]
    public void A_save_puts_the_record_back_under_every_control(string text)
    {
        foreach (var row in Properties)
        {
            var (control, property, _) = row.Data;
            var source = Source(control.Replace("@", $"{property} = {Citation}"));
            var saved = new FormSerializer().Serialize(Read(source, Record(text)), "Form1.frm");
            var line = saved.frmText.Split("\r\n").Single(l => l.Contains("Form1.frx", StringComparison.Ordinal));
            line.Split('=', StringSplitOptions.TrimEntries).Should().Equal([property, Citation], "{0} of {1}", property, control);
            saved.frxContent.Should().Equal(Record(text));
        }
    }

    // A save adds the control's own size where its form has none (#9241). Those of the last three are put into the text that the form keeps of them.
    [AvaloniaTheory]
    [InlineData(Strip, "Caption", 5292, 2646)]
    [InlineData(Tabs, "TabCaption(0)", 5292, 3519)]
    [InlineData(Tree, "PathSeparator", 5292, 2646)]
    [InlineData(Columns, "Text", 5292, 2646)]
    [InlineData(Grid, "FormatString", 5292, 2646)]
    [InlineData(Picker, "CustomFormat", 2646, 661)]
    [InlineData("Begin MSComctlLib.ImageCombo c\nHeight = 330\nWidth = 1500\n_Version = 393216\n@\nEnd\n", "Text", 2646, 582)]
    [InlineData("Begin MSComCtl2.UpDown c\nHeight = 1500\nWidth = 255\n_Version = 393216\n@\nEnd\n", "BuddyControl", 450, 2646)]
    public void A_save_that_adds_the_size_keeps_the_record_and_its_line(string control, string property, int x, int y)
    {
        var source = Source(control.Replace("@", $"{property} = {Citation}"));

        var saved = new FormSerializer().Serialize(Read(source, Record("ab\r\ncd")), "Form1.frm");

        Values(saved.frmText, property).Should().Equal(Citation);
        Values(saved.frmText, "_ExtentX").Should().Equal(x.ToString());
        Values(saved.frmText, "_ExtentY").Should().Equal(y.ToString());
        saved.frxContent.Should().Equal(Record("ab\r\ncd"));
        var again = new FormSerializer().Serialize(Read(saved.frmText, saved.frxContent!), "Form1.frm");
        again.frmText.Should().Be(saved.frmText);
        again.frxContent.Should().Equal(saved.frxContent);

        static string[] Values(string text, string name) => [.. text.Split("\r\n").Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(line => line is [var named, _] && named == name).Select(line => line[1])];
    }

    // Showing a page writes the SSTab's own lines anew. A caption that HexIDE couldn't read became "Tab 0" there.
    [AvaloniaTheory]
    [InlineData(6)]
    [InlineData(200)]
    public void Another_page_shown_in_the_designer_leaves_a_cited_caption_alone(int length)
    {
        byte[] companion = [.. BitConverter.GetBytes(length), .. "ab\r\ncd"u8];
        var form = Read(Source(Tabs.Replace("@", $"TabCaption(0) = {Citation}")), companion);

        SSTabDesignerPages.For(form.Components.Single(c => c.BaseClass is SSTabComponentClass)).Select(1, []);

        var saved = new FormSerializer().Serialize(form, "Form1.frm");
        saved.frmText.Split("\r\n").Where(l => l.Contains("TabCaption(0)", StringComparison.Ordinal)).Should().ContainSingle()
            .Which.Split('=', StringSplitOptions.TrimEntries).Should().Equal("TabCaption(0)", Citation);
        saved.frxContent.Should().StartWith(companion);
    }

    // The form's own reader takes a property that HexIDE models, and it knows which of those VB6 was measured for (#9330).
    [AvaloniaFact]
    public void A_property_that_the_form_reads_itself_isnt_read_here()
    {
        var run = () => ValueOf(Source($"Begin MSComctlLib.StatusBar c\nHeight = 375\nWidth = 1500\nSimpleText = {Citation}\nEnd\n"), Record("read"), "c.SimpleText");

        run.Should().Throw<NotImplementedException>()
            .WithMessage("HexIDE can't read c's SimpleText from the form's .frx file: HexIDE doesn't read this property from a record (#9330).");
    }

    // For a reader of raw lines that comes later and doesn't ask CitedTexts: a program gets the refusal and never the citation.
    [Fact]
    public void A_raw_line_never_gives_its_citation()
    {
        var read = () => VBLoader.DesignTimeValue(Citation, "c", "Later");

        read.Should().Throw<NotImplementedException>()
            .WithMessage("HexIDE can't read c's Later from the form's .frx file: HexIDE doesn't read this property from a record (#9330).");
        VBLoader.DesignTimeValue("\"$\"\"Form1.frx\"\":0000\"", "c", "Later").Value.Should().Be(Citation, "that's a text in quotes");
    }

    [AvaloniaFact]
    public void A_TextBox_hides_its_text_with_a_character_from_the_companion()
    {
        var source = Source($"Begin VB.TextBox c\nHeight = 375\nWidth = 1500\nPasswordChar = {Citation}\nEnd\n");

        ValueOf(source, Record("*"), "c.PasswordChar").Should().Be("[*]");
        var run = () => ValueOf(source, [200, 0, 0, 0, 42], "c.PasswordChar");
        run.Should().Throw<NotImplementedException>().WithMessage("HexIDE can't read c's PasswordChar from the form's .frx file: the record is malformed.");
    }

    [AvaloniaTheory]
    [InlineData("Format")]
    [InlineData("Mask")]
    [InlineData("PromptChar")]
    public void A_save_puts_a_MaskEdBoxs_record_back(string property)
    {
        var source = Source($"Begin MSMask.MaskEdBox c\nHeight = 375\nWidth = 1500\n_Version = 393216\n{property} = {Citation}\nEnd\n");
        var saved = new FormSerializer().Serialize(Read(source, Record("ab\r\ncd")), "Form1.frm");

        saved.frmText.Split("\r\n").Single(l => l.Contains("Form1.frx", StringComparison.Ordinal)).Split('=', StringSplitOptions.TrimEntries)
            .Should().Equal(property, Citation);
        saved.frxContent.Should().Equal(Record("ab\r\ncd"));
    }
}
