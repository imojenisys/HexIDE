using System.Collections.Generic;
using HexIDE.Localization;

namespace HexIDE.VisualDesigner;

public class DesignerUndoStack(FormEditViewModel vm)
{
    private readonly LinkedList<IDesignerCommand> _undo = new();
    private readonly LinkedList<IDesignerCommand> _redo = new();

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    internal bool IsReplaying { get; private set; }
    public string? UndoDescription => CanUndo ? _undo.Last!.Value.Description : null;
    public string? RedoDescription => CanRedo ? _redo.First!.Value.Description : null;

    internal string? GetUndoDisplayName(ILocalizationService localization) =>
        _undo.Last?.Value.DisplayName.Resolve(localization);

    internal string? GetRedoDisplayName(ILocalizationService localization) =>
        _redo.First?.Value.DisplayName.Resolve(localization);

    /// <summary>
    /// The stack's contents changed. Raised by every operation below, <see cref="Clear"/> included, because
    /// its only subscriber is the Undo/Redo CanExecute plumbing and that has to follow a clear too.
    /// </summary>
    /// <remarks>
    /// <b>Not the commit signal.</b> Anything that wants "the form was changed" wants
    /// <c>FormEditViewModel.CommitLayout</c>, which the three mutating operations call and
    /// <see cref="Clear"/> does not — a clear happens when the designer is rebuilt from a freshly-reloaded
    /// model, and treating that as a commit would re-render the form and replace the text just read from
    /// disk with a reproduction of it.
    /// </remarks>
    public event System.Action? Changed;

    public void Push(IDesignerCommand command)
    {
        // Discarded mid-drag on purpose: the drag writes the model on every pointer move and EndDrag pushes
        // one command for the whole gesture. That is also what makes this the right place to announce a
        // commit — once per gesture, not once per pixel.
        if (vm.IsDragging) return;
        _undo.AddLast(command);
        _redo.Clear();
        Changed?.Invoke();
        vm.CommitLayout();
    }

    public void Undo()
    {
        if (IsReplaying || !CanUndo) return;
        var command = _undo.Last!.Value;
        Replay(command.Undo);
        _undo.RemoveLast();
        _redo.AddFirst(command);
        Changed?.Invoke();
        vm.CommitLayout();
    }

    public void Redo()
    {
        if (IsReplaying || !CanRedo) return;
        var command = _redo.First!.Value;
        Replay(command.Execute);
        _redo.RemoveFirst();
        _undo.AddLast(command);
        Changed?.Invoke();
        vm.CommitLayout();
    }

    private void Replay(System.Action<FormEditViewModel> apply)
    {
        IsReplaying = true;
        try
        {
            apply(vm);
        }
        finally
        {
            IsReplaying = false;
        }
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        Changed?.Invoke();
    }
}
