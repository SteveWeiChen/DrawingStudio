using DrawingStudio.Core.Commands;
using DrawingStudio.Core.Models;
using DrawingStudio.Core.Services;

namespace DrawingStudio.Infrastructure.Services;

public class CommandHistoryService : ICommandHistoryService
{
    private const int MaxHistorySize = 100;

    private readonly Stack<IDrawingCommand> _undoStack = new();
    private readonly Stack<IDrawingCommand> _redoStack = new();

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public string? UndoDescription => _undoStack.TryPeek(out var cmd) ? cmd.Description : null;
    public string? RedoDescription => _redoStack.TryPeek(out var cmd) ? cmd.Description : null;

    public event EventHandler? HistoryChanged;

    public void Execute(IDrawingCommand command, DrawingDocument document)
    {
        command.Execute(document);
        _undoStack.Push(command);
        _redoStack.Clear();

        // 限制历史记录大小
        if (_undoStack.Count > MaxHistorySize)
        {
            var items = _undoStack.ToArray();
            _undoStack.Clear();
            foreach (var item in items.Take(MaxHistorySize).Reverse())
                _undoStack.Push(item);
        }

        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Undo(DrawingDocument document)
    {
        if (!CanUndo) return;
        var cmd = _undoStack.Pop();
        cmd.Undo(document);
        _redoStack.Push(cmd);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Redo(DrawingDocument document)
    {
        if (!CanRedo) return;
        var cmd = _redoStack.Pop();
        cmd.Execute(document);
        _undoStack.Push(cmd);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }
}
