using DrawingStudio.Core.Commands;
using DrawingStudio.Core.Models;

namespace DrawingStudio.Core.Services;

// ── 文档服务 ──────────────────────────────────────────────────────────────────

/// <summary>
/// 管理图纸文档的生命周期。
/// 单文档时只有一个激活文档；未来多文档扩展只需改此接口的实现。
/// </summary>
public interface IDocumentService
{
    /// <summary>当前激活的文档</summary>
    DrawingDocument? ActiveDocument { get; }

    /// <summary>激活文档变化时触发</summary>
    event EventHandler<DrawingDocument?> ActiveDocumentChanged;

    DrawingDocument NewDocument();
    Task<DrawingDocument?> OpenDocumentAsync(string filePath);
    Task<bool> SaveDocumentAsync(DrawingDocument document);
    Task<bool> SaveDocumentAsAsync(DrawingDocument document, string filePath);
    void CloseDocument(DrawingDocument document);
}

// ── 命令历史服务（撤销/重做）─────────────────────────────────────────────────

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
    None        = 0,
    Endpoint    = 1 << 0,
    Midpoint    = 1 << 1,
    Center      = 1 << 2,
    Perpendicular = 1 << 3,
    Grid        = 1 << 4,
}

public record SnapResult(Point2D Point, SnapMode Mode);

public interface ISnapService
{
    /// <summary>当前启用的捕捉模式（可按位组合）</summary>
    SnapMode EnabledModes { get; set; }

    /// <summary>网格间距（毫米）</summary>
    double GridSpacing { get; set; }

    bool IsGridVisible { get; set; }

    /// <summary>
    /// 在给定的图元集合中查找最近捕捉点。
    /// </summary>
    /// <param name="cursor">鼠标在图纸坐标系中的位置（毫米）</param>
    /// <param name="elements">候选图元</param>
    /// <param name="tolerance">捕捉容差（毫米）</param>
    SnapResult? FindSnap(Point2D cursor,
        IEnumerable<DrawingElement> elements, double tolerance);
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
