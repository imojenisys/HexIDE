using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9337, SP6 with real keys, native code and p-code. The program's statements must wait for the edit's events.
public class LabelEditEndsTests
{
    private static string Items(bool tree) => tree ? "Nodes" : "ListItems";

    private static OptionTabStopTests.Run Start(bool tree, string statement, string after = "", string before = "", int selected = 1)
    {
        var items = Items(tree);
        var kind = tree ? "TreeView" : "ListView";
        var add = tree ? "Add , , ," : "Add , ,";
        var listProperties = tree ? "" : "View = 3";
        var column = tree ? "" : "X1.ColumnHeaders.Add , , \"Name\", 2300";
        var run = OptionTabStopTests.Start($$"""
            VERSION 5.00
            Object = "{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}#2.0#0"; "MSCOMCTL.OCX"
            Begin VB.Form Form1
               ClientHeight = 3600
               ClientWidth = 6000
               Begin MSComctlLib.{{kind}} X1
                  Height = 1800
                  Left = 120
                  Top = 120
                  Width = 3000
                  TabIndex = 0
                  {{listProperties}}
               End
               Begin VB.CommandButton Button1
                  Height = 420
                  Left = 120
                  Top = 2100
                  Width = 1200
                  TabIndex = 1
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
                {{column}}
                X1.{{items}}.{{add}} "one"
                X1.{{items}}.{{add}} "two"
                Set X1.SelectedItem = X1.{{items}}({{selected}})
            End Sub
            Public Sub Edit()
                X1.StartLabelEdit
            End Sub
            Public Sub Change()
                {{statement}}
                Debug.Print "returned"
            End Sub
            Private Sub X1_BeforeLabelEdit(Cancel As Integer)
                Static starts As Integer
                starts = starts + 1
                Debug.Print "before " & X1.SelectedItem.Text
                {{before}}
            End Sub
            Private Sub X1_AfterLabelEdit(Cancel As Integer, NewString As String)
                Debug.Print "after " & NewString & " over " & X1.SelectedItem.Text
                {{after}}
            End Sub
            Private Sub X1_Validate(Cancel As Boolean)
                Debug.Print "validate"
            End Sub
            """);
        run.Call("Edit");
        return run;
    }

    private static Control EditedControl(OptionTabStopTests.Run run) =>
        run.Window.GetVisualDescendants().OfType<Control>().Single(control => control is VBTreeView or VBListView);

    private static TextBox? Editor(Control control) => control.GetVisualDescendants().OfType<TextBox>().SingleOrDefault();

    private static string[] Labels(Control control) => control switch
    {
        VBListView list => list.Items.Entries.Select(item => item.Caption).ToArray(),
        VBTreeView tree => Enumerable.Range(1, tree.Nodes.Count).Select(i => tree.Nodes.Item(i).Text).ToArray(),
        _ => throw new InvalidOperationException(),
    };

    private static TextBox Begin(OptionTabStopTests.Run run, Control control, bool typed, string label = "one")
    {
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("before " + label);
        var editor = Editor(control).Should().BeAssignableTo<TextBox>().Which;
        editor.Text.Should().Be(label);
        run.Printed.Clear();
        if (typed)
        {
            run.Press(PhysicalKey.B);
            run.Window.KeyTextInput("b");
            OptionTabStopTests.Pump();
            editor.Text.Should().Be("b");
        }
        return editor;
    }

    public static TheoryData<bool, bool, string> Ends()
    {
        var rows = new TheoryData<bool, bool, string>();
        foreach (var tree in new[] { false, true })
        foreach (var typed in new[] { false, true })
        {
            foreach (var operation in new[] { "Remove", "Clear", "Restart", "Disable" })
                rows.Add(tree, typed, operation);
            rows.Add(tree, typed, tree ? "Manual" : "Hide");
            rows.Add(tree, typed, tree ? "Add" : "Sort");
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Ends))]
    public void A_program_statement_ends_the_edit(bool tree, bool typed, string operation)
    {
        var statement = operation switch
        {
            "Remove" => $"X1.{Items(tree)}.Remove 1",
            "Clear" => $"X1.{Items(tree)}.Clear",
            "Restart" => "X1.StartLabelEdit",
            "Disable" => "X1.Enabled = False",
            "Hide" => "X1.Visible = False",
            "Sort" => "X1.Sorted = True",
            "Manual" => "X1.LabelEdit = 1",
            "Add" => "X1.Nodes.Add , , , \"three\"",
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };
        using var run = Start(tree, statement);
        var control = EditedControl(run);
        var editor = Begin(run, control, typed);
        var removed = (control as VBListView)?.SelectedItem;

        run.Call("Change");

        run.Errors.Should().BeEmpty();
        var events = new List<string>();
        var label = typed && operation != "Sort" ? "b" : "one";
        if (operation == "Disable") events.Add("validate");
        if (typed && operation != "Sort") events.Add("after b over one");
        if (operation == "Restart") events.Add("before " + label);
        events.Add("returned");
        run.Printed.Should().Equal(events);
        Labels(control).Should().Equal(operation switch
        {
            "Remove" => ["two"],
            "Clear" => [],
            "Add" => [label, "two", "three"],
            _ => [label, "two"],
        });
        if (removed is not null && operation is "Remove" or "Clear")
            removed.Caption.Should().Be("one");
        if (operation == "Restart")
        {
            var next = Editor(control).Should().BeAssignableTo<TextBox>().Which;
            next.Should().NotBeSameAs(editor);
            next.Text.Should().Be(label);
            next.IsFocused.Should().BeTrue();
        }
        else
            Editor(control).Should().BeNull();
        if (operation == "Disable") control.IsEnabled.Should().BeFalse();
        if (operation == "Hide") control.IsVisible.Should().BeFalse();
    }

    public static TheoryData<bool, bool, string> StaysOpen()
    {
        var rows = new TheoryData<bool, bool, string>();
        foreach (var tree in new[] { false, true })
        foreach (var typed in new[] { false, true })
        {
            foreach (var operation in new[] { "Text", "Refresh", "Move", "Button" })
                rows.Add(tree, typed, operation);
            if (!tree)
            {
                rows.Add(tree, typed, "Add");
                rows.Add(tree, typed, "Manual");
            }
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(StaysOpen))]
    public void Other_statements_keep_the_same_editor_and_buffer(bool tree, bool typed, string operation)
    {
        var statement = operation switch
        {
            "Text" => "X1.SelectedItem.Text = \"replacement\"",
            "Button" => "Button1.Value = True",
            "Add" => "X1.ListItems.Add , , \"three\"",
            "Manual" => "X1.LabelEdit = 1",
            "Move" => "X1.Move 300, 300",
            _ => "X1.Refresh",
        };
        using var run = Start(tree, statement);
        var control = EditedControl(run);
        var editor = Begin(run, control, typed);

        run.Call("Change");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("returned");
        Editor(control).Should().BeSameAs(editor);
        editor.Text.Should().Be(typed ? "b" : "one");
        Labels(control)[0].Should().Be(operation == "Text" ? "replacement" : "one");
    }

    // Reasoned from the editor's item identity. #9337 did not measure removal of a different item.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Removing_another_row_keeps_the_editor_on_its_item(bool tree)
    {
        using var run = Start(tree, $"X1.{Items(tree)}.Remove 1", selected: 2);
        var control = EditedControl(run);
        var editor = Begin(run, control, typed: true, label: "two");
        run.Window.UpdateLayout();
        var top = editor.TranslatePoint(default, control)!.Value.Y;

        run.Call("Change");
        run.Window.UpdateLayout();

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("returned");
        Editor(control).Should().BeSameAs(editor);
        editor.Text.Should().Be("b");
        editor.TranslatePoint(default, control)!.Value.Y.Should().BeLessThan(top);
        run.Press(PhysicalKey.Enter);
        run.Printed.Should().Equal("returned", "after b over two");
        Labels(control).Should().Equal("b");
    }

    [AvaloniaTheory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void Restart_honours_cancellation_of_either_event(bool tree, bool cancelBefore)
    {
        using var run = Start(tree, "X1.StartLabelEdit", after: cancelBefore ? "" : "Cancel = True",
            before: cancelBefore ? "If starts = 2 Then Cancel = True" : "");
        var control = EditedControl(run);
        Begin(run, control, typed: true);

        run.Call("Change");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("after b over one", cancelBefore ? "before b" : "before one", "returned");
        Labels(control)[0].Should().Be(cancelBefore ? "b" : "one");
        if (cancelBefore)
            Editor(control).Should().BeNull();
        else
            Editor(control).Should().BeAssignableTo<TextBox>().Which.Text.Should().Be("one");
    }

    [AvaloniaTheory]
    [InlineData(false, "Remove 1", "Remove 1")]
    [InlineData(true, "Remove 1", "Remove 1")]
    [InlineData(false, "Clear", "Clear")]
    [InlineData(true, "Clear", "Clear")]
    [InlineData(false, "Remove 1", "StartLabelEdit")]
    [InlineData(true, "Remove 1", "StartLabelEdit")]
    public void Ending_an_edit_tolerates_reentry_in_AfterLabelEdit(bool tree, string outer, string inner)
    {
        var collection = $"X1.{Items(tree)}";
        using var run = Start(tree, $"{collection}.{outer}",
            inner == "StartLabelEdit" ? "X1.StartLabelEdit" : $"{collection}.{inner}");
        var control = EditedControl(run);
        Begin(run, control, typed: true);

        run.Call("Change");

        run.Errors.Should().BeEmpty();
        // What VB6 raises for an edit that the handler begins on the item that's going isn't measured. It mustn't stay open.
        if (inner != "StartLabelEdit")
            run.Printed.Should().Equal("after b over one", "returned");
        run.Printed[0].Should().Be("after b over one");
        run.Printed[^1].Should().Be("returned");
        Editor(control).Should().BeNull();
        Labels(control).Should().Equal(outer == "Clear" ? [] : ["two"]);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Clear_waits_for_a_MsgBox_in_AfterLabelEdit(bool tree)
    {
        using var run = Start(tree, $"X1.{Items(tree)}.Clear", "MsgBox \"Editing\"\nDebug.Print \"answered\"");
        var control = EditedControl(run);
        Begin(run, control, typed: true);
        var boxes = new List<Window>();
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window.Content is Dialogs.MessageBox) boxes.Add(window);
        });

        run.Call("Change");

        var box = boxes.Should().ContainSingle().Which;
        try
        {
            Editor(control).Should().BeNull();
            Labels(control).Should().Equal("one", "two");
            run.Printed.Should().Equal("after b over one");
            box.Activate();
            box.UpdateLayout();
            OptionTabStopTests.Pump();
            box.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            box.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            OptionTabStopTests.Pump();
            box.IsVisible.Should().BeFalse();
        }
        finally
        {
            if (box.IsVisible) box.Close();
        }
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("after b over one", "answered", "returned");
        Labels(control).Should().BeEmpty();
    }
}
