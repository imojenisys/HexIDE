using System;
using System.Runtime.CompilerServices;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using HexIDE.Controls.TextEditing;

namespace HexIDE.Integration.Tests.Controls;

/// <summary>A document outlives the windows that show it, and its undo list doesn't keep them (#8553).</summary>
public class UndoHoldsNoEditorTests
{
    [AvaloniaTheory]
    [InlineData("nothing")]
    [InlineData("typed")]
    [InlineData("over a selection")]
    [InlineData("in a box")]
    public void A_document_lets_go_of_an_editor_that_changed_it(string how)
    {
        var document = new TextDocument("one\ntwo\nthree");
        var editor = Change(document, how);
        for (var i = 0; i < 5 && editor.IsAlive; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        editor.IsAlive.Should().BeFalse();
        document.UndoStack.CanUndo.Should().Be(how != "nothing");
        document.UndoStack.Undo();
        document.Text.Should().Be("one\ntwo\nthree");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Change(TextDocument document, string how)
    {
        var area = new HexIDE.Controls.TextEditing.TextEditor { Document = document }.TextArea;
        if (how == "over a selection")
            area.Selection = Selection.Create(area, 1, 5);
        else if (how == "in a box")
            area.Selection = new RectangleSelection(area, new TextViewPosition(1, 2), new TextViewPosition(2, 3));
        if (how != "nothing")
            area.Selection.ReplaceSelectionWithText("x");
        return new WeakReference(area);
    }

    [AvaloniaFact]
    public void Undo_and_Redo_bring_back_the_caret_and_what_was_selected()
    {
        var editor = new HexIDE.Controls.TextEditing.TextEditor { Document = new TextDocument("one\ntwo\nthree") };
        var area = editor.TextArea;

        area.Caret.Offset = 2;
        area.Document.Insert(2, "x");
        area.Selection = Selection.Create(area, 9, 5);
        area.Caret.Offset = 5;
        area.Selection.ReplaceSelectionWithText("y");
        area.Document.Text.Should().Be("onxe\nythree");
        area.Caret.Offset = 0;
        area.ClearSelection();

        editor.Undo();
        (area.Caret.Offset, editor.SelectionStart, editor.SelectionLength).Should().Be((5, 5, 4));
        editor.Undo();
        (area.Caret.Offset, area.Selection.IsEmpty).Should().Be((2, true));
        editor.Redo();
        editor.Redo();
        area.Document.Text.Should().Be("onxe\nythree");

        area.Selection = new RectangleSelection(area, new TextViewPosition(1, 2), new TextViewPosition(2, 3));
        area.Document.Insert(0, "z");
        area.ClearSelection();
        editor.Undo();
        area.Selection.Should().BeOfType<RectangleSelection>();
        (area.Selection.StartPosition.Location, area.Selection.EndPosition.Location).Should().Be((new TextLocation(1, 2), new TextLocation(2, 3)));
    }

    /// <summary>Another document in the same editor: the first one's steps do nothing here any more, and the new one has its own.</summary>
    [AvaloniaFact]
    public void Each_document_has_one_step_for_it()
    {
        var editor = new HexIDE.Controls.TextEditing.TextEditor { Document = new TextDocument("one") };
        var first = editor.Document;
        editor.Document = new TextDocument("two");
        editor.TextArea.Caret.Offset = 1;
        first.Insert(0, "x");
        editor.Document.Insert(0, "y");
        editor.TextArea.Caret.Offset.Should().Be(2);
        first.UndoStack.Undo();
        editor.TextArea.Caret.Offset.Should().Be(2);
        editor.Undo();
        (editor.Document.Text, editor.TextArea.Caret.Offset).Should().Be(("two", 1));
    }
}
