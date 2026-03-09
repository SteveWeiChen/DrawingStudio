using DrawingStudio.Core.Commands;
using DrawingStudio.Core.Models;

namespace DrawingStudio.Core.Services;

// ── 文档服务 ──────────────────────────────────────────────────────────────────

public interface IDocumentService
{
    DrawingDocument? ActiveDocument { get; }
    event EventHandler<DrawingDocument?> ActiveDocumentChanged;

    DrawingDocument NewDocument();
    Task<DrawingDocument?> OpenDocumentAsync(string filePath);
    Task<bool> SaveDocumentAsync(DrawingDocument document);
    Task<bool> SaveDocumentAsAsync(DrawingDocument document, string filePath);
    void CloseDocument(DrawingDocument document);
}

// ── 命令历史服务 ──────────────────────────────────────────────────────────────

public interface ICommandHistoryService
{
    bool CanUndo { get; }
    bool CanRedo { get; }
    string? UndoDescription { get; }
    string? RedoDescription { get; }
    event EventHandler HistoryChanged;

    void Execute(IDrawingCommand command, DrawingDocument document);
    void Undo(DrawingDocument document);
    void Redo(DrawingDocument document);
    void Clear();
}

// ── 捕捉服务 ──────────────────────────────────────────────────────────────────

public enum SnapMode
{
    None          = 0,
    Endpoint      = 1 << 0,
    Midpoint      = 1 << 1,
    Center        = 1 << 2,
    Perpendicular = 1 << 3,
    Grid          = 1 << 4,
}

public record SnapResult(Point2D Point, SnapMode Mode);

public interface ISnapService
{
    SnapMode EnabledModes { get; set; }
    double GridSpacing { get; set; }
    bool IsGridVisible { get; set; }

    /// <param name="cursor">鼠标图纸坐标</param>
    /// <param name="elements">候选图元</param>
    /// <param name="tolerance">捕捉容差（毫米）</param>
    /// <param name="fromPoint">当前线段起点，用于垂足捕捉（可为null）</param>
    SnapResult? FindSnap(Point2D cursor, IEnumerable<DrawingElement> elements,
        double tolerance, Point2D? fromPoint = null);
}

// ── 选择服务 ──────────────────────────────────────────────────────────────────

public interface ISelectionService
{
    IReadOnlyList<DrawingElement> SelectedElements { get; }
    bool HasSelection { get; }
    event EventHandler SelectionChanged;

    void Select(DrawingElement element, bool addToSelection = false);
    void SelectRange(IEnumerable<DrawingElement> elements);
    void SelectInRect(Rect2D rect, IEnumerable<DrawingElement> candidates,
        bool crossingMode = false);
    void Deselect(DrawingElement element);
    void ClearSelection();
    bool IsSelected(DrawingElement element);
}
