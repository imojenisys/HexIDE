using System;
using System.Collections.Generic;
using System.Threading;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A key that a control works on after its KeyDown goes through the window a second time (#9058). Nothing above the control may take it for a new one, even
/// where KeyDown left the form without a focus, or gave the focus to something that has a use for the key.
/// </summary>
public class HeldKeyIsSeenOnceTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    [AvaloniaTheory]
    [InlineData("Text1.Enabled = False")]
    [InlineData("Text1.Visible = False")]
    public void The_form_doesnt_take_the_key_of_its_only_control(string down)
    {
        Run($"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3000
               ClientWidth = 4000
               Begin VB.TextBox Text1
                  Height = 315
                  Left = 120
                  TabIndex = 0
                  Text = "abcdef"
                  Top = 120
                  Width = 2500
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_KeyDown(KeyCode As Integer, Shift As Integer)
            Debug.Print "form " & KeyCode
            End Sub
            Private Sub Text1_KeyDown(KeyCode As Integer, Shift As Integer)
            Debug.Print "box " & KeyCode
            {down}
            End Sub
            Private Sub Text1_Change()
            Debug.Print Text1.Text
            End Sub
            """, Key.Delete).Should().Equal("box 46", "bcdef");
    }

    [AvaloniaFact]
    public void The_tabs_dont_take_the_key_of_a_control_on_their_page()
    {
        Run("""
            VERSION 5.00
            Object = "{BDC217C8-ED16-11CD-956C-0000C04E4C0A}#1.1#0"; "TABCTL32.OCX"
            Begin VB.Form Form1
               ClientHeight = 3000
               ClientWidth = 5000
               Begin TabDlg.SSTab SSTab1
                  Height = 2500
                  Left = 120
                  TabIndex = 0
                  Top = 120
                  Width = 4000
                  _ExtentX = 7056
                  _ExtentY = 4410
                  _Version = 393216
                  Tabs = 3
                  TabCaption(0) = "One"
                  Tab(0).ControlEnabled = -1
                  Tab(0).Control(0) = "Text1"
                  Tab(0).ControlCount = 1
                  TabCaption(1) = "Two"
                  Tab(1).ControlEnabled = 0
                  Tab(1).ControlCount = 0
                  TabCaption(2) = "Three"
                  Tab(2).ControlEnabled = 0
                  Tab(2).ControlCount = 0
                  Begin VB.TextBox Text1
                     Height = 315
                     Left = 480
                     TabIndex = 1
                     Text = "abcdef"
                     Top = 600
                     Width = 2500
                  End
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
            Me.Show
            Text1.SetFocus
            End Sub
            Private Sub Text1_KeyDown(KeyCode As Integer, Shift As Integer)
            Debug.Print "box " & KeyCode
            SSTab1.SetFocus
            End Sub
            Private Sub SSTab1_Click(PreviousTab As Integer)
            Debug.Print "click"
            End Sub
            """, Key.Right).Should().Equal("box 39", "tab 0, caret 1, the tabs have the focus: True");
    }

    private static List<string> Run(string source, Key key)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new NullSink())!;
        project.AddForm(form);
        var printed = new List<string>();
        var errors = new List<Exception>();
        void Failed(VBWindowContext _, Exception error) => errors.Add(error);
        Action<string> print = printed.Add;
        VBDebugConsole.Output += print;
        VBWindowContext.Faulted += Failed;
        try
        {
            VBLoader.RunForm(form, CancellationToken.None, out var window, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
            errors.Should().BeEmpty();
            if (window.FindDescendantOfType<VBSSTab>() is { } tabs)
                printed.Add($"tab {tabs.Tab}, caret {window.FindDescendantOfType<VBTextBox>()!.CaretIndex}, the tabs have the focus: {tabs.IsFocused}");
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
        finally
        {
            VBWindowContext.Faulted -= Failed;
            VBDebugConsole.Output -= print;
        }
        return printed;
    }
}
