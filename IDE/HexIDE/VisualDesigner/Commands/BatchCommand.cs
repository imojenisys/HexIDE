using System.Collections.Generic;

namespace HexIDE.VisualDesigner.Commands;

internal class BatchCommand : IDesignerCommand
{
    private readonly IReadOnlyList<IDesignerCommand> _inner;

    internal BatchCommand(string description, DesignerUndoName displayName, IReadOnlyList<IDesignerCommand> inner)
    {
        Description = description;
        DisplayName = displayName;
        _inner = inner;
    }

    public string Description { get; }
    public DesignerUndoName DisplayName { get; }

    public void Execute(FormEditViewModel vm)
    {
        var i = 0;
        try
        {
            for (; i < _inner.Count; i++)
                _inner[i].Execute(vm);
        }
        catch
        {
            for (i--; i >= 0; i--)
                _inner[i].Undo(vm);
            throw;
        }
    }

    public void Undo(FormEditViewModel vm)
    {
        var i = _inner.Count - 1;
        try
        {
            for (; i >= 0; i--)
                _inner[i].Undo(vm);
        }
        catch
        {
            for (i++; i < _inner.Count; i++)
                _inner[i].Execute(vm);
            throw;
        }
    }
}
