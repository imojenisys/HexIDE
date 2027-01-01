using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HexIDE.IDE;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Tests;

public class TabStripSerializationTests
{
    private sealed class Sink : IDeserializeErrorSink
    {
        public List<string> Errors { get; } = [];
        public void LogError(string error) => Errors.Add(error);
    }

    private static string CorpusPath
    {
        get
        {
            var dir = RepoTree.Root();
            var root = Path.Join(dir, "corpus", "inbox-controls");
            return Path.Join(root, "saved", "tabstrip", "Form1.frm");
        }
    }

    private static FormDefinition? Read(string source, bool companion = false) => new FormDeserializer().Deserialize(
        new ProjectDefinition(VBProjectType.EXE, "P"), source, new Sink(),
        companion ? FrxDeserializer.Read(File.ReadAllBytes(Path.ChangeExtension(CorpusPath, ".frx")), source) : null);

    [Fact]
    public void The_measured_save_and_its_ImageList_companion_round_trip()
    {
        var source = Vb6TextFile.ReadAllText(CorpusPath);
        var form = Read(source, true)!;
        form.CanSaveFaithfully.Should().BeTrue();
        var (text, companion) = new FormSerializer().Serialize(form, "Form1.frm");
        text.ReplaceLineEndings("\n").Should().Be(source.ReplaceLineEndings("\n"));
        companion.Should().Equal(File.ReadAllBytes(Path.ChangeExtension(CorpusPath, ".frx")));
    }

    private const string Head = "VERSION 5.00\nBegin VB.Form Form1 \n   Begin MSComctlLib.TabStrip ts \n      Height = 1500\n      Width = 3000\n      _ExtentX = 5292\n      _ExtentY = 2646\n";
    private const string Tail = "   End\nEnd\nAttribute VB_Name = \"Form1\"\n";

    // VB6 SP6's block from #9167. Give TabIndex 8 its eight predecessors (#4843).
    private static string SavedForm()
    {
        var buttons = string.Concat(Enumerable.Range(0, 8).Select(i =>
            $"   Begin VB.CommandButton Command{i} \n      Height          =   375\n"
            + $"      TabIndex        =   {i}\n      Width           =   1215\n   End\n"));
        return $$"""
            VERSION 5.00
            Object = "{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}#2.0#0"; "MSCOMCTL.OCX"
            Begin VB.Form Form1{{" "}}
               ClientHeight    =   4800
               ClientLeft      =   60
               ClientTop       =   345
               ClientWidth     =   7200
               ScaleHeight     =   4800
               ScaleWidth      =   7200
            {{buttons}}   Begin MSComctlLib.TabStrip TabStrip1{{" "}}
                  CausesValidation=   0   'False
                  DragMode        =   1  'Automatic
                  Height          =   480
                  HelpContextID   =   1
                  Left            =   5400
                  TabIndex        =   8
                  TabStop         =   0   'False
                  Tag             =   "s"
                  ToolTipText     =   "s"
                  Top             =   4260
                  Visible         =   0   'False
                  WhatsThisHelpID =   1
                  Width           =   1200
                  _ExtentX        =   2117
                  _ExtentY        =   847
                  TabWidthStyle   =   1
                  TabStyle        =   1
                  _Version        =   393216
                  BeginProperty Tabs {1EFB6598-857C-11D1-B16A-00C0F0283628}{{" "}}
                     NumTabs         =   1
                     BeginProperty Tab1 {1EFB659A-857C-11D1-B16A-00C0F0283628}{{" "}}
                        ImageVarType    =   2
                     EndProperty
                  EndProperty
                  MousePointer    =   1
                  Enabled         =   0   'False
                  OLEDropMode     =   1
               End
            End
            Attribute VB_Name = "Form1"

            """.ReplaceLineEndings("\r\n");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_measured_block_keeps_every_line_except_the_edited_tip(bool edit)
    {
        var source = SavedForm();
        var form = Read(source)!;
        form.CanSaveFaithfully.Should().BeTrue();
        if (edit)
            form.Components.Single(c => c.BaseClass is TabStripComponentClass).SetProperty(VBProperties.ToolTipTextProperty, "edited");
        var (text, companion) = new FormSerializer().Serialize(form, "Form1.frm");
        text.Should().Be(edit ? source.Replace("ToolTipText     =   \"s\"", "ToolTipText     =   \"edited\"") : source);
        companion.Should().BeNull();
    }

    [Theory]
    [InlineData("CausesValidation=   0   'False")]
    [InlineData("DragIcon        =   \"Form1.frx\":0000")]
    [InlineData("DragMode        =   1  'Automatic")]
    [InlineData("HelpContextID   =   1")]
    [InlineData("ToolTipText     =   \"s\"")]
    [InlineData("WhatsThisHelpID =   1")]
    [InlineData("Enabled         =   0   'False")]
    [InlineData("MouseIcon       =   \"Form1.frx\":0000")]
    public void Each_setting_alone_loads_and_saves(string line)
    {
        var source = Head + "      " + line + "\n" + Tail;
        var icon = line.Contains(".frx") ? RichTextBoxPersistenceTests.MouseIconRecord() : null;
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source, new Sink(),
            icon is null ? null : FrxDeserializer.Read(icon, source))!;
        form.CanSaveFaithfully.Should().BeTrue();
        var instance = form.Components.Single(c => c.BaseClass is TabStripComponentClass);
        TabStripComponentClass.Instance.Instantiate(instance).Should().NotBeNull();
        var (text, companion) = new FormSerializer().Serialize(form, "Form1.frm");
        text.ReplaceLineEndings("\n").Split('\n').Should().ContainSingle(l => l == "      " + line);
        if (icon is null) companion.Should().BeNull();
        else companion.Should().Equal(icon);
    }

    [Fact]
    public void DragIcon_and_MouseIcon_follow_their_records_into_VB6s_order_on_Save_As()
    {
        var mouse = RichTextBoxPersistenceTests.MouseIconRecord();
        var drag = RichTextBoxPersistenceTests.MouseIconRecord();
        drag[^16] ^= 1;
        var source = SavedForm().Replace("      DragMode", "      MouseIcon       =   \"Form1.frx\":0000\r\n      DragMode")
            .Replace("      OLEDropMode", $"      DragIcon        =   \"Form1.frx\":{mouse.Length:X4}\r\n      OLEDropMode");
        var expected = SavedForm().Replace("      DragMode", "      DragIcon        =   \"Other.frx\":0000\r\n      DragMode")
            .Replace("      OLEDropMode", $"      MouseIcon       =   \"Other.frx\":{drag.Length:X4}\r\n      OLEDropMode");
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source, new Sink(),
            FrxDeserializer.Read([.. mouse, .. drag], source))!;
        form.CanSaveFaithfully.Should().BeTrue();
        var (text, companion) = new FormSerializer().Serialize(form, "Other.frm");
        text.Should().Be(expected);
        companion.Should().Equal([.. drag, .. mouse]);
    }

    [Theory]
    [InlineData("Enabled = \"x\"")]
    [InlineData("CausesValidation = 1")]
    [InlineData("DragMode = 2")]
    [InlineData("HelpContextID = \"1\"")]
    [InlineData("WhatsThisHelpID = 1.5")]
    [InlineData("ToolTipText = 7")]
    [InlineData("ToolTipText = unquoted")]
    [InlineData("DragIcon = 0")]
    [InlineData("MouseIcon = \"not a picture\"")]
    [InlineData("Unknown = 1")]
    public void A_wrong_kind_or_an_unmeasured_property_keeps_the_form_read_only(string line)
    {
        var form = Read(Head + "      " + line + "\n" + Tail)!;
        form.CanSaveFaithfully.Should().BeFalse();
        Action save = () => new FormSerializer().Serialize(form, "Form1.frm");
        save.Should().Throw<NotImplementedException>();
        // What VB6 gives every control doesn't stop a program, whatever the line says (#9011). The strip's own does.
        Action run = () => TabStripComponentClass.Instance.Instantiate(form.Components.Single(c => c.BaseClass is TabStripComponentClass));
        if (AvaloniaInterop.ExtenderMembers.IsNotOwn(line.Split(' ')[0]))
            run.Should().NotThrow();
        else
            run.Should().Throw<NotImplementedException>();
    }

    // A long text's place in the .frx has a $ before it. Without one it's a picture's.
    [Fact]
    public void A_ToolTipText_that_names_a_picture_keeps_the_form_read_only()
    {
        var source = Head + "      ToolTipText = \"Form1.frx\":0000\n" + Tail;
        var form = new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source, new Sink(),
            FrxDeserializer.Read(RichTextBoxPersistenceTests.MouseIconRecord(), source))!;
        form.CanSaveFaithfully.Should().BeFalse();
        Action save = () => new FormSerializer().Serialize(form, "Form1.frm");
        save.Should().Throw<NotImplementedException>();
    }

    [Theory]
    [InlineData("DragIcon")]
    [InlineData("MouseIcon")]
    public void A_missing_picture_keeps_the_form_read_only(string name)
    {
        var form = Read(Head + $"      {name} = \"Form1.frx\":0000\n" + Tail)!;
        form.CanSaveFaithfully.Should().BeFalse();
        form.UnfaithfulSaveCauses.Should().HaveFlag(UnfaithfulSaveCause.UnreproducibleBinaryContent);
    }

    [Fact]
    public void A_minimal_block_gets_one_empty_tab_and_always_writes_ImageVarType()
    {
        var form = Read(Head + Tail)!;
        var text = new FormSerializer().Serialize(form, "Form1.frm").frmText.ReplaceLineEndings("\n");
        text.Should().Contain("      _Version        =   393216\n      BeginProperty Tabs {1EFB6598-857C-11D1-B16A-00C0F0283628} \n         NumTabs         =   1\n         BeginProperty Tab1 {1EFB659A-857C-11D1-B16A-00C0F0283628} \n            ImageVarType    =   2\n         EndProperty\n      EndProperty\n");
    }

    [Fact]
    public void Scalar_properties_are_ordered_before_Version_and_defaults_are_omitted()
    {
        var form = Read(Head + "      _Version = 393216\n      TabStyle = 1\n      MultiSelect = -1\n      ShowTips = 0\n      Style = 1\n      MultiRow = -1\n      TabWidthStyle = 2\n      Placement = 0\n      TabFixedWidth = 0\n      HotTracking = 0\n      TabMinWidth = 1000\n" + Tail)!;
        var text = new FormSerializer().Serialize(form, "Form1.frm").frmText.ReplaceLineEndings("\n");
        // #9248 keeps the saved spelling when the number already matches.
        text.Should().Contain("      TabWidthStyle   =   2\n      MultiRow        =   -1  'True\n      Style           =   1\n      ShowTips        =   0   'False\n      MultiSelect     =   -1  'True\n      TabStyle        =   1\n      _Version = 393216\n");
        text.Should().NotContain("TabFixedWidth").And.NotContain("Placement").And.NotContain("HotTracking").And.NotContain("TabMinWidth");
    }

    [Fact]
    public void An_unmeasured_tab_field_keeps_the_designer_read_only_and_refuses_writing()
    {
        var form = Read(Head + "      BeginProperty Tabs\n         NumTabs = 1\n         BeginProperty Tab1\n            Unknown = 1\n         EndProperty\n      EndProperty\n" + Tail)!;
        form.CanSaveFaithfully.Should().BeFalse();
        Action save = () => new FormSerializer().Serialize(form, "Form1.frm");
        save.Should().Throw<NotImplementedException>();
    }

    [Fact]
    public void An_image_key_without_ImageKey_refuses_the_whole_form()
    {
        var sink = new Sink();
        var source = Head + "      BeginProperty Tabs\n         NumTabs = 1\n         BeginProperty Tab1\n            ImageVarType = 8\n            Image = \"blue\"\n         EndProperty\n      EndProperty\n" + Tail;
        new FormDeserializer().Deserialize(new ProjectDefinition(VBProjectType.EXE, "P"), source, sink).Should().BeNull();
        sink.Errors.Should().ContainSingle().Which.Should().Contain("Type mismatch");
    }

    [Fact]
    public async Task Selection_and_wrong_image_names_are_ignored_and_sizes_load_from_HIMETRIC()
    {
        var form = Read(Head + "      TabFixedWidth = 1200\n      TabFixedHeight = 400\n      TabMinWidth = 600\n      BeginProperty Tabs\n         NumTabs = 2\n         BeginProperty Tab1\n            Caption = \"One\"\n            Key = \"k\"\n            Object.Tag = \"tag\"\n            Object.ToolTipText = \"tip\"\n            Image = 1\n         EndProperty\n         BeginProperty Tab2\n            Selected = -1\n         EndProperty\n      EndProperty\n" + Tail)!;
        var strip = (HexIDE.Runtime.BuiltinControls.VBTabStrip)TabStripComponentClass.Instance.Instantiate(form.Components.Single(c => c.BaseClass is TabStripComponentClass));
        strip.Model.SelectedItem!.Index.Should().Be(1);
        strip.Model.Tabs[0].Caption.Should().Be("One");
        strip.Model.Tabs[0].Key.Should().Be("k");
        (await strip.Tabs.Wrap(strip.Model.Tabs[0]).CallAsync("Tag", []))!.Value.Value.Should().Be("tag");
        (await strip.Tabs.Wrap(strip.Model.Tabs[0]).CallAsync("ToolTipText", []))!.Value.Value.Should().Be("tip");
        strip.Values["TabFixedWidth"].Value.Should().Be(680);
        strip.Values["TabFixedHeight"].Value.Should().Be(226);
        strip.Values["TabMinWidth"].Value.Should().BeOfType<float>().Which.Should().BeApproximately(340.1575f, .0001f);
        var text = new FormSerializer().Serialize(form, "Form1.frm").frmText;
        text.Should().NotContain("Selected").And.NotContain("Image           =");
    }
}
